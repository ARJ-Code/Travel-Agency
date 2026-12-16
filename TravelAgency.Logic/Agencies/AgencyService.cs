using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Core;
using TravelAgency.DataBase.Queries.Admin;
using TravelAgency.Domain;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Audit;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Agencies;

public class AgencyService : IAgencyService
{
    // the files accepted as documents of the review, and their size
    private static readonly string[] DocumentExtensions = [".pdf", ".jpg", ".jpeg", ".png"];
    private const long MaxDocumentBytes = 10 * 1024 * 1024;

    private readonly TravelAgencyContext _context;

    private readonly IDocumentStorage _storage;

    private readonly AccountStatus _accountStatus;

    private readonly IAuditLog _audit;

    private readonly IQueryEntity<AdminAgency> _adminAgencies;

    private readonly ILogger<AgencyService> _logger;

    public AgencyService(TravelAgencyContext context, IDocumentStorage storage, AccountStatus accountStatus,
        IAuditLog audit, IQueryEntity<AdminAgency> adminAgencies, ILogger<AgencyService> logger)
    {
        _context = context;
        _storage = storage;
        _accountStatus = accountStatus;
        _audit = audit;
        _adminAgencies = adminAgencies;
        _logger = logger;
    }

    // The agency is born Pending, with the fee of this moment and its documents; its admin logs in at once,
    // but the agency only sells once a user of the app approves it.
    public async Task<ApiResponse<AgencyRegistrationResponse>> Register(RegisterAgencyRequest request)
    {
        if (await _context.Agencies.AnyAsync(a => a.Name == request.NameAgency))
            return new Conflict<AgencyRegistrationResponse>(Messages.AgencyExists);

        if (await _context.Users.AnyAsync(u => u.Email == request.Email))
            return new Conflict<AgencyRegistrationResponse>(Messages.UserExists);

        if (!await LogoExists(request.LogoId))
            return new NotFound<AgencyRegistrationResponse>(Messages.ImageNotFound);

        var documents = await FreeDocuments(request.DocumentIds ?? []);
        if (documents is null) return new NotFound<AgencyRegistrationResponse>(Messages.DocumentNotFound);

        var fee = await CurrentFee();
        var agency = new Agency(request.NameAgency, request.Address)
        {
            LegalName = request.LegalName, TaxId = request.TaxId, CountryCode = request.CountryCode,
            RegistrationFee = fee?.Amount, Currency = fee?.Currency
        };
        SetContact(agency, request);
        _context.Agencies.Add(agency);

        _context.UserAgencies.Add(new UserAgency(request.Name, request.Email,
            SecurityService.EncryptPassword(request.Password), Roles.AdminAgency, agency.Id));

        foreach (var document in documents) document.AgencyId = agency.Id;

        await _context.SaveChangesAsync();

        _logger.LogInformation("Agency {AgencyId} registered, pending approval, with {DocumentCount} documents",
            agency.Id, documents.Count);

        return new ApiResponse<AgencyRegistrationResponse>(Registration(agency));
    }

    // The admin of a rejected agency, once its profile and documents are fixed, sends it to a new review.
    public async Task<ApiResponse<AgencyRegistrationResponse>> Resubmit(UserBasic user)
    {
        if (user.Role != Roles.AdminAgency)
            return new Forbidden<AgencyRegistrationResponse>(Messages.NotAdminOfAgency);

        var agency = await OwnAgency(user);
        if (agency is null) return new Forbidden<AgencyRegistrationResponse>(Messages.NotAdminOfAgency);

        if (agency.Status != AgencyStatus.Rejected)
            return new Conflict<AgencyRegistrationResponse>(agency.Status == AgencyStatus.Approved
                ? Messages.AgencyAlreadyApproved
                : Messages.AgencyPendingApproval);

        var before = new { agency.Status, agency.RejectionReason };
        agency.Status = AgencyStatus.Pending;
        agency.RejectionReason = null;
        _audit.Record(user, AuditActions.AgencyResubmitted, nameof(Agency), agency.Id, agency.Id, before,
            new { agency.Status });
        await _context.SaveChangesAsync();
        _accountStatus.ForgetAgency(agency.Id);

        _logger.LogInformation("Agency {AgencyId} resubmitted for review", agency.Id);

        return new ApiResponse<AgencyRegistrationResponse>(Registration(agency));
    }

    // The admin and the managers of an agency not approved yet add documents to its review.
    public async Task<ApiResponse> AttachDocuments(AgencyDocumentsRequest request, UserBasic user)
    {
        if (user.Role is not (Roles.AdminAgency or Roles.ManagerAgency))
            return new Forbidden(Messages.NoPermission);

        var agency = await OwnAgency(user);
        if (agency is null) return new Forbidden(Messages.NoPermission);

        if (agency.Status == AgencyStatus.Approved) return new Conflict(Messages.AgencyAlreadyApproved);

        var documents = await FreeDocuments(request.DocumentIds);
        if (documents is null) return new NotFound(Messages.DocumentNotFound);

        foreach (var document in documents) document.AgencyId = agency.Id;
        await _context.SaveChangesAsync();

        _logger.LogInformation("Agency {AgencyId} added {DocumentCount} documents to its review", agency.Id,
            documents.Count);

        return new ApiResponse();
    }

    // A document for the review, before the registration names it: it belongs to no agency yet.
    public async Task<ApiResponse<AgencyDocumentResponse>> UploadDocument(AgencyDocumentRequest request)
    {
        var file = request.File;
        if (file is null) return new BadRequest<AgencyDocumentResponse>(Messages.NoFileToUpload);

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!DocumentExtensions.Contains(extension) || file.Length is 0 or > MaxDocumentBytes)
            return new BadRequest<AgencyDocumentResponse>(Messages.DocumentNotValid);

        var url = await _storage.Upload(file);
        if (url is null)
            return new ApiResponse<AgencyDocumentResponse>(System.Net.HttpStatusCode.InternalServerError,
                Messages.DocumentUploadFailed);

        var name = Path.GetFileName(file.FileName);
        var document = new AgencyDocument(request.Type, name.Length > 255 ? name[^255..] : name, url);
        _context.AgencyDocuments.Add(document);
        await _context.SaveChangesAsync();

        return new ApiResponse<AgencyDocumentResponse>(
            new AgencyDocumentResponse(document.Id, document.Name, document.Type));
    }

    public async Task<ApiResponse<AgencyProfileResponse>> GetOwn(UserBasic user)
    {
        var agency = await OwnAgency(user);
        if (agency is null) return new Forbidden<AgencyProfileResponse>(Messages.NoPermission);

        return new ApiResponse<AgencyProfileResponse>(Profile(agency));
    }

    // The admin and the managers of the agency edit its contact data and public profile; what the app
    // reviewed (names, tax id, country, documents) and the states are not in the request.
    public async Task<ApiResponse<AgencyProfileResponse>> SetCancellationPolicy(CancellationPolicyRequest request,
        UserBasic user)
    {
        if (user.Role is not (Roles.AdminAgency or Roles.ManagerAgency))
            return new Forbidden<AgencyProfileResponse>(Messages.NoPermission);

        var agency = await OwnAgency(user);
        if (agency is null) return new Forbidden<AgencyProfileResponse>(Messages.NoPermission);

        var before = new { agency.CancellationPolicy };
        agency.CancellationPolicy = request.Tiers.Count == 0
            ? null
            : request.Tiers.OrderByDescending(t => t.DaysBefore).ToList();
        _audit.Record(user, AuditActions.Edited(nameof(Agency)), nameof(Agency), agency.Id, agency.Id, before,
            new { agency.CancellationPolicy });
        await _context.SaveChangesAsync();
        await _context.Entry(agency).Reference(a => a.Logo).LoadAsync();

        _logger.LogInformation("Agency {AgencyId} changed its cancellation policy", agency.Id);
        return new ApiResponse<AgencyProfileResponse>(Profile(agency));
    }

    public async Task<ApiResponse<AgencyProfileResponse>> UpdateOwn(AgencyContactRequest request, UserBasic user)
    {
        if (user.Role is not (Roles.AdminAgency or Roles.ManagerAgency))
            return new Forbidden<AgencyProfileResponse>(Messages.NoPermission);

        var agency = await OwnAgency(user);
        if (agency is null) return new Forbidden<AgencyProfileResponse>(Messages.NoPermission);

        if (!await LogoExists(request.LogoId))
            return new NotFound<AgencyProfileResponse>(Messages.ImageNotFound);

        var before = Contact(agency);
        SetContact(agency, request);
        var after = Contact(agency);

        _audit.Record(user, AuditActions.Edited(nameof(Agency)), nameof(Agency), agency.Id, agency.Id,
            AuditLog.Changes(before, after), AuditLog.Changes(after, before));
        await _context.SaveChangesAsync();
        await _context.Entry(agency).Reference(a => a.Logo).LoadAsync();

        _logger.LogInformation("Agency {AgencyId} edited by its user {UserId}", agency.Id, user.Id);

        return new ApiResponse<AgencyProfileResponse>(Profile(agency));
    }

    // only approved, active agencies have a public profile
    public async Task<ApiResponse<PublicAgencyResponse>> GetPublic(Guid id)
    {
        var agency = await _context.Agencies.AsNoTracking()
            .Where(a => a.Id == id && a.IsActive && a.Status == AgencyStatus.Approved)
            .Select(a => new PublicAgencyResponse(a.Id, a.Name, a.Description, a.Logo != null ? a.Logo.Url : null,
                a.Address, a.CountryCode, a.Phone, a.ContactEmail, a.Website, a.CancellationPolicy))
            .FirstOrDefaultAsync();

        return agency is null
            ? new NotFound<PublicAgencyResponse>(Messages.AgencyNotFound)
            : new ApiResponse<PublicAgencyResponse>(agency);
    }

    public Task<ApiResponse> Approve(Guid id, UserBasic user) => Review(id, AgencyStatus.Approved, null, user);

    public Task<ApiResponse> Reject(Guid id, AgencyRejectRequest request, UserBasic user) =>
        Review(id, AgencyStatus.Rejected, request.Reason, user);

    // the users of the app review only pending agencies
    private async Task<ApiResponse> Review(Guid id, string status, string? reason, UserBasic user)
    {
        if (user.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return new Forbidden(Messages.NotAdminOfApp);

        var agency = await _context.Agencies.FindAsync(id);
        if (agency is null) return new NotFound(Messages.AgencyNotFound);

        if (agency.Status != AgencyStatus.Pending) return new Conflict(Messages.AgencyNotPending);

        agency.Status = status;
        agency.RejectionReason = reason;
        agency.ReviewedById = user.Id;
        agency.ReviewedAt = DateTimeOffset.UtcNow;
        // without a fee to pay, an approved agency works at once (#8)
        if (status == AgencyStatus.Approved && !(agency.RegistrationFee > 0)) agency.FeePaidAt = agency.ReviewedAt;

        _audit.Record(user, status == AgencyStatus.Approved ? AuditActions.AgencyApproved : AuditActions.AgencyRejected,
            nameof(Agency), id, id, new { Status = AgencyStatus.Pending },
            new { Status = status, RejectionReason = reason });
        await _context.SaveChangesAsync();
        _accountStatus.ForgetAgency(id);

        _logger.LogInformation("Agency {AgencyId} {Status} by user {UserId}", id, status, user.Id);

        return new ApiResponse();
    }

    // The admin of the app edits every field of the profile, the reviewed ones included. The states keep
    // their own endpoints.
    public async Task<ApiResponse<AdminAgency>> Update(Guid id, AdminAgencyRequest request, UserBasic user)
    {
        if (user.Role != Roles.AdminApp) return new Forbidden<AdminAgency>(Messages.NotAdminOfApp);

        var agency = await _context.Agencies.FindAsync(id);
        if (agency is null) return new NotFound<AdminAgency>(Messages.AgencyNotFound);

        if (request.Name != agency.Name && await _context.Agencies.AnyAsync(a => a.Name == request.Name))
            return new Conflict<AdminAgency>(Messages.AgencyExists);

        if (!await LogoExists(request.LogoId)) return new NotFound<AdminAgency>(Messages.ImageNotFound);

        var before = Data(agency);
        agency.Name = request.Name;
        agency.LegalName = request.LegalName;
        agency.TaxId = request.TaxId;
        agency.CountryCode = request.CountryCode;
        SetContact(agency, request);
        var after = Data(agency);

        _audit.Record(user, AuditActions.Edited(nameof(Agency)), nameof(Agency), id, id,
            AuditLog.Changes(before, after), AuditLog.Changes(after, before));
        await _context.SaveChangesAsync();

        _logger.LogInformation("Agency {AgencyId} edited by user {UserId}", id, user.Id);

        var agencies = await _adminAgencies.Get(user);
        return new ApiResponse<AdminAgency>(await agencies.Value!.FirstAsync(a => a.Id == id));
    }

    // the data of an edit, for the audit log (anonymous types compare by value)
    private static object Contact(Agency a) => new
    {
        a.Address, a.Phone, a.ContactEmail, a.Website, a.Description, a.FaxNumber, a.LogoId
    };

    private static object Data(Agency a) => new
    {
        a.Name, a.LegalName, a.TaxId, a.CountryCode, a.Address, a.Phone, a.ContactEmail, a.Website, a.Description,
        a.FaxNumber, a.LogoId
    };

    private static void SetContact(Agency agency, AgencyContactRequest request)
    {
        agency.Address = request.Address;
        agency.Phone = request.Phone;
        agency.ContactEmail = request.ContactEmail;
        agency.Website = string.IsNullOrWhiteSpace(request.Website) ? null : request.Website;
        agency.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description;
        agency.FaxNumber = request.FaxNumber;
        agency.LogoId = request.LogoId;
    }

    private async Task<bool> LogoExists(Guid? id) => id is null || await _context.Images.AnyAsync(i => i.Id == id);

    // the documents of the ids, if all of them exist and belong to no agency yet; null otherwise
    private async Task<List<AgencyDocument>?> FreeDocuments(IReadOnlyCollection<Guid> ids)
    {
        var distinct = ids.Distinct().ToList();
        var documents = await _context.AgencyDocuments.Where(d => distinct.Contains(d.Id) && d.AgencyId == null)
            .ToListAsync();
        return documents.Count == distinct.Count ? documents : null;
    }

    private Task<AgencyFee?> CurrentFee() =>
        _context.AgencyFees.AsNoTracking().OrderByDescending(f => f.From).FirstOrDefaultAsync();

    private async Task<Agency?> OwnAgency(UserBasic user)
    {
        var agencyId = await _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => (Guid?)u.AgencyId)
            .FirstOrDefaultAsync();
        return agencyId is null
            ? null
            : await _context.Agencies.Include(a => a.Logo).FirstOrDefaultAsync(a => a.Id == agencyId);
    }

    private static AgencyRegistrationResponse Registration(Agency agency) =>
        new(agency.Id, agency.Name, agency.Status, agency.RegistrationFee, agency.Currency);

    private static AgencyProfileResponse Profile(Agency a) => new()
    {
        Id = a.Id, Name = a.Name, LegalName = a.LegalName, TaxId = a.TaxId, CountryCode = a.CountryCode,
        Address = a.Address, Phone = a.Phone, ContactEmail = a.ContactEmail, Website = a.Website,
        Description = a.Description, FaxNumber = a.FaxNumber, LogoId = a.LogoId, LogoUrl = a.Logo?.Url,
        Status = a.Status, RejectionReason = a.RejectionReason, IsActive = a.IsActive, RegistrationFee = a.RegistrationFee, Currency = a.Currency,
        FeePending = a.FeePending(), FeePaidAt = a.FeePaidAt, CancellationPolicy = a.CancellationPolicy,
        CreatedAt = a.CreatedAt
    };
}
