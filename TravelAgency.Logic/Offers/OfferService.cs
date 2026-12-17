using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.DataBase;
using TravelAgency.Domain.Offers;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Offers;

public class OfferService<T> : IOfferService<T> where T : Offer
{
    private readonly TravelAgencyContext _context;

    private readonly IPackageService _packageService;

    private readonly PlatformOptions _platform;

    private readonly IAuditLog _audit;

    private readonly ILogger<OfferService<T>> _logger;

    public OfferService(TravelAgencyContext context, IPackageService packageService,
        IOptions<PlatformOptions> platform, IAuditLog audit, ILogger<OfferService<T>> logger)
    {
        _context = context;
        _packageService = packageService;
        _platform = platform.Value;
        _audit = audit;
        _logger = logger;
    }

    public async Task<ApiResponse<IdResponse>> CreateOffer(OfferRequest<T> offer, UserBasic user)
    {
        var check = await CheckPermissions(user);
        if (!check.Ok)
            return check.ConvertApiResponse<IdResponse>();

        var agencyId = check.Value;

        if (!CheckValidity(offer))
            return new BadRequest<IdResponse>(Messages.OfferNotValid);

        var response = await BuildRequest(offer, agencyId);
        if (!response.Ok) return response.ConvertApiResponse<IdResponse>();

        // the offer and its single offer package are saved together or not at all
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var entity = response.Value!;
        entity.Currency = _platform.Currency;
        _context.Set<T>().Add(entity);
        await _context.SaveChangesAsync();

        var hotelOffers = new List<Guid>();
        var excursionOffers = new List<Guid>();
        var flightOffers = new List<Guid>();

        if (offer is HotelOfferRequest)
            hotelOffers.Add(entity.Id);
        else if (offer is ExcursionOfferRequest)
            excursionOffers.Add(entity.Id);
        else
            flightOffers.Add(entity.Id);

        var package = new PackageRequest
        {
            Description = offer.Description, Discount = 0, Name = offer.Name,
            HotelOffers = hotelOffers, ExcursionOffers = excursionOffers, FlightOffers = flightOffers
        };

        var packageResponse = await _packageService.CreatePackage(package, user, entity.Id);
        if (!packageResponse.Ok) return packageResponse;

        await transaction.CommitAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse<IdResponse>> Republish(Guid id, RepublishOfferRequest request, UserBasic user)
    {
        var source = await _context.Set<T>().Include(o => o.Facilities).SingleOrDefaultAsync(o => o.Id == id);
        if (source is null) return new NotFound<IdResponse>(Messages.OfferNotFound);
        var permissions = await CheckPermissions(user, source.AgencyId);
        if (!permissions.Ok) return permissions.ConvertApiResponse<IdResponse>();
        if (!source.HasDates()) return new BadRequest<IdResponse>(Messages.OfferNotValid);

        var copy = OfferEdition.Copy(_context, source, request.StartDate.ToUniversalTime(),
            request.EndDate.ToUniversalTime(), request.Availability ?? source.Availability, request.Price ?? source.Price);
        await _context.SaveChangesAsync();
        _logger.LogInformation("Offer {OfferId} republished as {EditionId} by user {UserId}", id, copy.Id, user.Id);
        return new ApiResponse<IdResponse>(new IdResponse { Id = copy.Id });
    }

    public async Task<ApiResponse> UpdateOffer(Guid id, OfferRequest<T> offerRequest, UserBasic user)
    {
        var offer = await _context.Set<T>().Include(x => x.Facilities).FirstOrDefaultAsync(x => x.Id == id);
        if (offer is null)
            return new NotFound(Messages.OfferNotFound);

        var check = await CheckPermissions(user, offer.AgencyId);
        if (!check.Ok)
            return check.ConvertApiResponse();

        if (!CheckValidity(offerRequest))
            return new BadRequest(Messages.OfferNotValid);

        if (!await CheckDependency(id))
            return new BadRequest(Messages.OfferInUse);
        
        var package = await _context.Packages.FirstOrDefaultAsync(x => x.SingleOfferId == offer.Id);
        if (package is null) return new BadRequest(Messages.OfferNotSingle);

        var response = await BuildRequest(offerRequest, offer.AgencyId, offer);
        if (!response.Ok) return response.ConvertApiResponse();
        
        package.Name = offerRequest.Name;
        // the offer is only in its own package (CheckDependency), which has no discount
        package.Price = Money.Round(offerRequest.Price * (100 - package.Discount) / 100);
        
        _context.Packages.Update(package);
        _context.Update(response.Value!);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteOffer(Guid id, UserBasic user)
    {
        var offer = await _context.Set<T>().FindAsync(id);

        if (offer is null)
            return new NotFound(Messages.OfferNotFound);

        var check = await CheckPermissions(user, offer.AgencyId);
        if (!check.Ok)
            return check.ConvertApiResponse();

        if (!await CheckDependency(id))
            return new BadRequest(Messages.OfferInUse);

        var package = await _context.Packages.FirstOrDefaultAsync(x => x.SingleOfferId == offer.Id);

        if (package is null) return new BadRequest(Messages.OfferNotSingle);

        _context.Set<T>().Remove(offer);
        _context.Packages.Remove(package);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    // an inactive offer is not sold (nor are the packages that have it) but keeps its reserves
    public async Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic user)
    {
        var offer = await _context.Set<T>().FindAsync(id);
        if (offer is null)
            return new NotFound(Messages.OfferNotFound);

        var check = await CheckPermissions(user, offer.AgencyId);
        if (!check.Ok)
            return check.ConvertApiResponse();

        if (offer.IsActive == isActive) return new ApiResponse();

        offer.IsActive = isActive;
        _audit.Record(user, AuditActions.Activation(typeof(T).Name, isActive), typeof(T).Name, id, offer.AgencyId,
            new { IsActive = !isActive }, new { IsActive = isActive });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Offer {OfferId} {State} by user {UserId}", id,
            isActive ? "activated" : "deactivated", user.Id);

        return new ApiResponse();
    }

    private async Task<ApiResponse<Guid>> CheckPermissions(UserBasic user, Guid? agencyId = null)
    {
        if (!(user.Role == Roles.AdminAgency || user.Role == Roles.ManagerAgency))
            return new Forbidden<Guid>(Messages.NoPermission);

        var fullUser = await _context.UserAgencies.FindAsync(user.Id);

        if (fullUser is null) return new Forbidden<Guid>(Messages.NoPermission);

        if (agencyId is not null && fullUser.AgencyId != agencyId)
            return new Forbidden<Guid>(Messages.NoPermission);

        return new ApiResponse<Guid>(fullUser.AgencyId);
    }

    private static bool CheckValidity(OfferRequest<T> offer)
    {
        var dates = offer.StartDate is null
            ? offer.EndDate is null && (offer.SaleUntil is null || Helpers.ValidDate(offer.SaleUntil.Value))
            : offer.EndDate >= offer.StartDate && offer.SaleUntil is null && Helpers.ValidDate(offer.StartDate.Value);

        return offer.Availability >= 0 && offer.Price >= 0 && dates;
    }

    // an offer cannot change while it is in a package (other than its own) or reserved
    private async Task<bool> CheckDependency(Guid id)
    {
        var inPackage = await _context.Packages.AnyAsync(p => !p.IsSingleOffer &&
            (p.HotelOffers.Any(o => o.Id == id) || p.ExcursionOffers.Any(o => o.Id == id) ||
             p.FlightOffers.Any(o => o.Id == id)));
        if (inPackage) return false;

        // a reserve holds every offer of its package
        return !await _context.Reserves.AnyAsync(r => r.Offers.Any(o => o.Id == id));
    }

    private async Task<ApiResponse<T>> BuildRequest(OfferRequest<T> request, Guid agencyId, T? entity = null)
    {
        var hotel = false;
        var excursion = false;
        var flight = false;

        entity = request.Offer(agencyId, entity);
        entity.Facilities.Clear();

        foreach (var item in request.Facilities)
        {
            var facility = await _context.Facilities.FindAsync(item);
            if (facility is null)
                return new BadRequest<T>(Messages.FacilityNotFound);

            hotel = hotel || facility.Type == FacilityType.Hotel;
            excursion = excursion || facility.Type == FacilityType.Excursion;
            flight = flight || facility.Type == FacilityType.Flight;

            entity.Facilities.Add(facility);
        }

        if (hotel && entity is not HotelOffer)
            return new BadRequest<T>(Messages.OfferNotHotel);
        if (excursion && entity is not ExcursionOffer)
            return new BadRequest<T>(Messages.OfferNotExcursion);
        if (flight && entity is not FlightOffer)
            return new BadRequest<T>(Messages.OfferNotFlight);

        return new ApiResponse<T>(entity);
    }
}