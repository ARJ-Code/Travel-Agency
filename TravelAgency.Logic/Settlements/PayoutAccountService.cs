using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Settlements;

public interface IPayoutAccountService
{
    // the account of the agency of the user (null: none yet)
    Task<ApiResponse<PayoutAccountResponse>> GetOwn(UserBasic user);

    Task<ApiResponse<PayoutAccountResponse>> SetOwn(PayoutAccountRequest request, UserBasic user);

    // the users of the app, to make the transfers
    Task<ApiResponse<PayoutAccountResponse>> Get(Guid agencyId);

    // the admin of the app accepts an account whose holder is not the legal name of the agency
    Task<ApiResponse<PayoutAccountResponse>> Verify(Guid agencyId, UserBasic user);
}

// Where the platform pays an agency. Changing it would send the money elsewhere, so only the admin of the
// agency changes it, with their password, and an account of another holder waits for the app.
public class PayoutAccountService : IPayoutAccountService
{
    private readonly TravelAgencyContext _context;
    private readonly IAuditLog _audit;
    private readonly ILogger<PayoutAccountService> _logger;

    public PayoutAccountService(TravelAgencyContext context, IAuditLog audit, ILogger<PayoutAccountService> logger)
    {
        _context = context;
        _audit = audit;
        _logger = logger;
    }

    public async Task<ApiResponse<PayoutAccountResponse>> GetOwn(UserBasic user)
    {
        var agencyId = await _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => (Guid?)u.AgencyId).FirstOrDefaultAsync();
        if (agencyId is null) return new NotFound<PayoutAccountResponse>(Messages.AgencyNotFound);
        return await Get(agencyId.Value);
    }

    public async Task<ApiResponse<PayoutAccountResponse>> Get(Guid agencyId)
    {
        var account = await _context.AgencyPayoutAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.AgencyId == agencyId);
        return new ApiResponse<PayoutAccountResponse>(account is null ? null : Response(account));
    }

    public async Task<ApiResponse<PayoutAccountResponse>> SetOwn(PayoutAccountRequest request, UserBasic user)
    {
        if (user.Role != Roles.AdminAgency) return new Forbidden<PayoutAccountResponse>(Messages.NotAdminOfAgency);

        var admin = await _context.UserAgencies.Include(u => u.Agency).FirstOrDefaultAsync(u => u.Id == user.Id);
        if (admin is null) return new NotFound<PayoutAccountResponse>(Messages.AgencyNotFound);
        if (!SecurityService.CheckPassword(admin.Password, request.Password))
            return new BadRequest<PayoutAccountResponse>(Messages.IncorrectPassword);

        var account = await _context.AgencyPayoutAccounts.FirstOrDefaultAsync(a => a.AgencyId == admin.AgencyId);
        var before = account is null ? null : new { account.Holder, account.Bank, Account = Masked(account.AccountNumber) };
        if (account is null)
        {
            account = new AgencyPayoutAccount(admin.AgencyId, "", "", "", "");
            _context.AgencyPayoutAccounts.Add(account);
        }

        account.Holder = request.Holder.Trim();
        account.Bank = request.Bank.Trim();
        account.AccountNumber = request.AccountNumber.Replace(" ", "");
        account.Currency = request.Currency;
        account.UpdatedAt = DateTimeOffset.UtcNow;
        account.Verified = Normalize(account.Holder) == Normalize(admin.Agency.LegalName);
        account.VerifiedById = null;

        _audit.Record(user, AuditActions.PayoutAccountChanged, nameof(AgencyPayoutAccount), admin.AgencyId,
            admin.AgencyId, before, new { account.Holder, account.Bank, Account = Masked(account.AccountNumber), account.Verified });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Agency {AgencyId} changed its payout account (verified: {Verified})", admin.AgencyId,
            account.Verified);
        return new ApiResponse<PayoutAccountResponse>(Response(account));
    }

    public async Task<ApiResponse<PayoutAccountResponse>> Verify(Guid agencyId, UserBasic user)
    {
        if (user.Role != Roles.AdminApp) return new Forbidden<PayoutAccountResponse>(Messages.NotAdminOfApp);

        var account = await _context.AgencyPayoutAccounts.FirstOrDefaultAsync(a => a.AgencyId == agencyId);
        if (account is null) return new NotFound<PayoutAccountResponse>(Messages.MissingPayoutAccount);

        account.Verified = true;
        account.VerifiedById = user.Id;
        _audit.Record(user, AuditActions.PayoutAccountVerified, nameof(AgencyPayoutAccount), agencyId, agencyId, null,
            new { account.Holder, Account = Masked(account.AccountNumber) });
        await _context.SaveChangesAsync();
        return new ApiResponse<PayoutAccountResponse>(Response(account));
    }

    internal static PayoutAccountResponse Response(AgencyPayoutAccount a) =>
        new(a.Holder, a.Bank, a.AccountNumber, a.Currency, a.Verified, a.UpdatedAt);

    // the audit log keeps only the last digits
    private static string Masked(string account) => account.Length <= 4 ? "****" : $"****{account[^4..]}";

    // without accents, case or extra spaces
    private static string Normalize(string name)
    {
        var decomposed = name.Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var letters = decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Join(' ', new string(letters.ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
