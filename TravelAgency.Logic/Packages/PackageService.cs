using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Offers;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Packages;

public class PackageService : IPackageService
{
    private readonly TravelAgencyContext _context;

    private readonly PlatformOptions _platform;

    private readonly IAuditLog _audit;

    private readonly ILogger<PackageService> _logger;

    public PackageService(TravelAgencyContext context, IOptions<PlatformOptions> platform, IAuditLog audit,
        ILogger<PackageService> logger)
    {
        _context = context;
        _platform = platform.Value;
        _audit = audit;
        _logger = logger;
    }

    public async Task<ApiResponse<IdResponse>> CreatePackage(PackageRequest request, UserBasic userBasic,
        Guid? singleOfferId = null)
    {
        var responsePermissions = await CheckPermissions(userBasic);
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse<IdResponse>();

        var response = await CheckRequest(request, responsePermissions.Value);
        if (!response.Ok) return response.ConvertApiResponse<IdResponse>();

        var package = response.Value!;
        package.IsSingleOffer = singleOfferId is not null;
        package.SingleOfferId = singleOfferId;

        _context.Packages.Add(package);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = package.Id });
    }

    public async Task<ApiResponse<IdResponse>> Republish(Guid id, RepublishPackageRequest request, UserBasic user)
    {
        var source = await _context.Packages
            .Include(p => p.HotelOffers).ThenInclude(o => o.Facilities)
            .Include(p => p.FlightOffers).ThenInclude(o => o.Facilities)
            .Include(p => p.ExcursionOffers).ThenInclude(o => o.Facilities)
            .AsSplitQuery().SingleOrDefaultAsync(p => p.Id == id);
        if (source is null) return new NotFound<IdResponse>(Messages.PackageNotFound);
        var permissions = await CheckPermissions(user, PackageAgencyId(source));
        if (!permissions.Ok) return permissions.ConvertApiResponse<IdResponse>();
        if (source.IsSingleOffer) return new BadRequest<IdResponse>(Messages.PackageOfSingleOffer);

        var offers = source.HotelOffers.Cast<Offer>().Concat(source.FlightOffers).Concat(source.ExcursionOffers).ToList();
        if (offers.Any(o => o.AgencyId != permissions.Value)) return new Forbidden<IdResponse>(Messages.NoPermission);
        if (offers.Count == 0 || offers.Any(o => o.StartDate is null || o.EndDate is null) ||
            request.Availabilities?.Keys.Except(offers.Select(o => o.Id)).Any() == true)
            return new BadRequest<IdResponse>(Messages.OfferNotValid);

        var offset = request.StartDate.ToUniversalTime() - offers.Min(o => o.StartDate!.Value);
        if (offset > DateTimeOffset.MaxValue - offers.Max(o => o.EndDate!.Value))
            return new BadRequest<IdResponse>(Messages.OfferNotValid);
        var copies = offers.Select(o => OfferEdition.Copy(_context, o, o.StartDate!.Value + offset,
            o.EndDate!.Value + offset, request.Availabilities?.GetValueOrDefault(o.Id, o.Availability) ?? o.Availability,
            o.Price)).ToList();
        var edition = OfferEdition.Package(source.Name, source.Description, source.Discount, source.Currency, copies);
        _context.Packages.Add(edition);
        await _context.SaveChangesAsync();
        _logger.LogInformation("Package {PackageId} republished as {EditionId} by user {UserId}", id, edition.Id, user.Id);
        return new ApiResponse<IdResponse>(new IdResponse { Id = edition.Id });
    }

    public async Task<ApiResponse> UpdatePackage(Guid id, PackageRequest request, UserBasic userBasic)
    {
        var package = await _context.Packages.Include(x => x.FlightOffers).Include(x => x.HotelOffers)
            .Include(x => x.ExcursionOffers).Where(p => p.Id == id).FirstOrDefaultAsync();
        if (package is null) return new NotFound(Messages.PackageNotFound);

        if (package.IsSingleOffer) return new BadRequest(Messages.PackageOfSingleOffer);

        var responsePermissions = await CheckPermissions(userBasic, PackageAgencyId(package));
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse();

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var response = await CheckRequest(request, responsePermissions.Value, package);
        if (!response.Ok) return response.ConvertApiResponse();

        var newPackage = response.Value!;

        _context.Packages.Update(newPackage);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> RemovePackage(Guid id, UserBasic userBasic)
    {
        var oldPackage = await _context.Packages.Include(x => x.FlightOffers).Include(x => x.HotelOffers)
            .Include(x => x.ExcursionOffers).Where(p => p.Id == id).FirstOrDefaultAsync();
        if (oldPackage is null) return new NotFound(Messages.PackageNotFound);

        var responsePermissions = await CheckPermissions(userBasic, PackageAgencyId(oldPackage));
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse();

        if (oldPackage.IsSingleOffer) return new BadRequest(Messages.PackageOfSingleOffer);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        _context.Packages.Remove(oldPackage);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    // the package of a single offer follows its offer: it is activated with the offer, not by itself
    public async Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic userBasic)
    {
        var package = await _context.Packages.Include(x => x.FlightOffers).Include(x => x.HotelOffers)
            .Include(x => x.ExcursionOffers).Where(p => p.Id == id).FirstOrDefaultAsync();
        if (package is null) return new NotFound(Messages.PackageNotFound);

        var responsePermissions = await CheckPermissions(userBasic, PackageAgencyId(package));
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse();

        if (package.IsSingleOffer) return new BadRequest(Messages.PackageOfSingleOffer);

        if (package.IsActive == isActive) return new ApiResponse();

        package.IsActive = isActive;
        _audit.Record(userBasic, AuditActions.Activation(nameof(Package), isActive), nameof(Package), id,
            responsePermissions.Value, new { IsActive = !isActive }, new { IsActive = isActive });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Package {PackageId} {State} by user {UserId}", id,
            isActive ? "activated" : "deactivated", userBasic.Id);

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        var reservations = await _context.Reserves.Include(x => x.Package).Where(x => x.Package.Id == id).CountAsync();
        if (reservations > 0) return new BadRequest(Messages.PackageInUse);

        return new ApiResponse();
    }

    private async Task<ApiResponse<Guid>> CheckPermissions(UserBasic userBasic, Guid? id = null)
    {
        if (userBasic.Role != Roles.AdminAgency && userBasic.Role != Roles.ManagerAgency)
            return new Forbidden<Guid>(Messages.NoPermission);

        var agencyId = await _context.UserAgencies.Where(u => u.Id == userBasic.Id).Select(u => (Guid?)u.AgencyId)
            .FirstOrDefaultAsync();
        if (agencyId is null) return new Forbidden<Guid>(Messages.NoPermission);

        if (id is null) return new ApiResponse<Guid>(agencyId.Value);

        return id != agencyId
            ? new Forbidden<Guid>(Messages.NoPermission)
            : new ApiResponse<Guid>(agencyId.Value);
    }

    private async Task<ApiResponse<Package>> CheckRequest(PackageRequest request, Guid agencyId,
        Package? package = null)
    {
        if (request.HotelOffers.Count == 0
            && request.ExcursionOffers.Count == 0
            && request.FlightOffers.Count == 0)
            return new BadRequest<Package>(Messages.PackageNeedsOffer);

        if (request.Discount is > 100 or < 0)
            return new BadRequest<Package>(Messages.DiscountRange);

        var hotelOffers = new List<HotelOffer>();

        foreach (var item in request.HotelOffers)
        {
            var offer = await _context.HotelOffers.FindAsync(item);
            if (offer is null) return new NotFound<Package>(Messages.HotelOfferNotFound);
            if (offer.AgencyId != agencyId) return new Forbidden<Package>(Messages.NoPermission);

            if (offer.IsExpired(DateTimeOffset.UtcNow)) return new BadRequest<Package>(Messages.OfferExpired);

            hotelOffers.Add(offer);
        }

        var excursionOffers = new List<ExcursionOffer>();

        foreach (var item in request.ExcursionOffers)
        {
            var offer = await _context.ExcursionOffers.FindAsync(item);
            if (offer is null) return new NotFound<Package>(Messages.ExcursionOfferNotFound);
            if (offer.AgencyId != agencyId) return new Forbidden<Package>(Messages.NoPermission);

            if (offer.IsExpired(DateTimeOffset.UtcNow)) return new BadRequest<Package>(Messages.OfferExpired);

            excursionOffers.Add(offer);
        }

        var flightOffers = new List<FlightOffer>();

        foreach (var item in request.FlightOffers)
        {
            var offer = await _context.FlightOffers.FindAsync(item);
            if (offer is null) return new NotFound<Package>(Messages.FlightOfferNotFound);
            if (offer.AgencyId != agencyId) return new Forbidden<Package>(Messages.NoPermission);

            if (offer.IsExpired(DateTimeOffset.UtcNow)) return new BadRequest<Package>(Messages.OfferExpired);

            flightOffers.Add(offer);
        }

        package = request.Package(package);
        package.HotelOffers = hotelOffers;
        package.ExcursionOffers = excursionOffers;
        package.FlightOffers = flightOffers;
        package.Price = package.CalculatePrice();
        package.Currency = _platform.Currency;

        return new ApiResponse<Package>(package);
    }

    public static Guid PackageAgencyId(Package package)
    {
        return package.HotelOffers.FirstOrDefault()?.AgencyId ?? package.ExcursionOffers.FirstOrDefault()?.AgencyId ??
            package.FlightOffers.FirstOrDefault()?.AgencyId ?? Guid.Empty;
    }
}