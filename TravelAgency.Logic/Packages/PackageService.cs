using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Packages;

public class PackageService : IPackageService
{
    private readonly TravelAgencyContext _context;

    private readonly PlatformOptions _platform;

    public PackageService(TravelAgencyContext context, IOptions<PlatformOptions> platform)
    {
        _context = context;
        _platform = platform.Value;
    }

    public async Task<ApiResponse<IdResponse>> CreatePackage(PackageRequest request, UserBasic userBasic,
        Guid? singleOfferId = null)
    {
        var responsePermissions = await CheckPermissions(userBasic);
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse<IdResponse>();

        if (await _context.Packages.AnyAsync(x => x.Name == request.Name))
            return new BadRequest<IdResponse>("The package already exists");

        var response = await CheckRequest(request, responsePermissions.Value);
        if (!response.Ok) return response.ConvertApiResponse<IdResponse>();

        var package = response.Value!;
        package.IsSingleOffer = singleOfferId is not null;
        package.SingleOfferId = singleOfferId;

        _context.Packages.Add(package);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = package.Id });
    }

    public async Task<ApiResponse> UpdatePackage(Guid id, PackageRequest request, UserBasic userBasic)
    {
        var package = await _context.Packages.Include(x => x.FlightOffers).Include(x => x.HotelOffers)
            .Include(x => x.ExcursionOffers).Where(p => p.Id == id).FirstOrDefaultAsync();
        if (package is null) return new NotFound("Package not found");

        if (package.IsSingleOffer) return new BadRequest("The package is single offer");

        var responsePermissions = await CheckPermissions(userBasic, PackageAgencyId(package));
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse();

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        if (await _context.Packages.AnyAsync(x => x.Name == request.Name && x.Id != id))
            return new BadRequest("The package already exists");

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
        if (oldPackage is null) return new NotFound("Package not found");

        var responsePermissions = await CheckPermissions(userBasic, PackageAgencyId(oldPackage));
        if (!responsePermissions.Ok) return responsePermissions.ConvertApiResponse();

        if (oldPackage.IsSingleOffer) return new BadRequest("The package is single offer");

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        _context.Packages.Remove(oldPackage);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        var reservations = await _context.Reserves.Include(x => x.Package).Where(x => x.Package.Id == id).CountAsync();
        if (reservations > 0) return new BadRequest("The package is in use");

        return new ApiResponse();
    }

    private async Task<ApiResponse<Guid>> CheckPermissions(UserBasic userBasic, Guid? id = null)
    {
        if (userBasic.Role != Roles.AdminAgency && userBasic.Role != Roles.ManagerAgency)
            return new Forbidden<Guid>("You don't have permissions");

        var agencyId = await _context.UserAgencies.Where(u => u.Id == userBasic.Id).Select(u => (Guid?)u.AgencyId)
            .FirstOrDefaultAsync();
        if (agencyId is null) return new Forbidden<Guid>("You don't have permissions");

        if (id is null) return new ApiResponse<Guid>(agencyId.Value);

        return id != agencyId
            ? new Forbidden<Guid>("You don't have permissions")
            : new ApiResponse<Guid>(agencyId.Value);
    }

    private async Task<ApiResponse<Package>> CheckRequest(PackageRequest request, Guid agencyId,
        Package? package = null)
    {
        if (request.HotelOffers.Count == 0
            && request.ExcursionOffers.Count == 0
            && request.FlightOffers.Count == 0)
            return new BadRequest<Package>("You must add at least one offer");

        if (request.Discount is > 100 or < 0)
            return new BadRequest<Package>("Discount must be between 0 and 100");

        var hotelOffers = new List<HotelOffer>();

        foreach (var item in request.HotelOffers)
        {
            var offer = await _context.HotelOffers.FindAsync(item);
            if (offer is null) return new NotFound<Package>("Hotel offer not found");
            if (offer.AgencyId != agencyId) return new Forbidden<Package>("You don't have permissions");

            if (offer.IsExpired(DateTimeOffset.UtcNow)) return new BadRequest<Package>("The offer has expired");

            hotelOffers.Add(offer);
        }

        var excursionOffers = new List<ExcursionOffer>();

        foreach (var item in request.ExcursionOffers)
        {
            var offer = await _context.ExcursionOffers.FindAsync(item);
            if (offer is null) return new NotFound<Package>("Excursion offer not found");
            if (offer.AgencyId != agencyId) return new Forbidden<Package>("You don't have permissions");

            if (offer.IsExpired(DateTimeOffset.UtcNow)) return new BadRequest<Package>("The offer has expired");

            excursionOffers.Add(offer);
        }

        var flightOffers = new List<FlightOffer>();

        foreach (var item in request.FlightOffers)
        {
            var offer = await _context.FlightOffers.FindAsync(item);
            if (offer is null) return new NotFound<Package>("Flight offer not found");
            if (offer.AgencyId != agencyId) return new Forbidden<Package>("You don't have permissions");

            if (offer.IsExpired(DateTimeOffset.UtcNow)) return new BadRequest<Package>("The offer has expired");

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