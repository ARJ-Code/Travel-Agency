using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class CityService : ICityService
{
    private readonly TravelAgencyContext _context;

    public CityService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateCity(CityRequest cityRequest, UserBasic userBasic)
    {
        if (!Helpers.CheckPermissions(userBasic))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await _context.Cities.AnyAsync(c => c.Name == cityRequest.Name && c.CountryCode == cityRequest.CountryCode))
            return new Conflict<IdResponse>(Messages.CityExists);

        var city = cityRequest.City();
        _context.Cities.Add(city);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = city.Id });
    }

    public async Task<ApiResponse> UpdateCity(Guid id, CityRequest cityRequest, UserBasic userBasic)
    {
        if (!Helpers.CheckPermissions(userBasic))
            return new Forbidden(Messages.NoPermission);

        var city = await _context.Cities.FindAsync(id);
        if (city is null) return new NotFound(Messages.CityNotFound);

        if (await _context.Cities.AnyAsync(c =>
                c.Id != id && c.Name == cityRequest.Name && c.CountryCode == cityRequest.CountryCode))
            return new Conflict(Messages.CityExists);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        city = cityRequest.City(city);

        _context.Cities.Update(city);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteCity(Guid id, UserBasic userBasic)
    {
        if (!Helpers.CheckPermissions(userBasic))
            return new Forbidden(Messages.NoPermission);

        var city = await _context.Cities.FindAsync(id);
        if (city is null) return new NotFound(Messages.CityNotFound);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        _context.Cities.Remove(city);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        if (await _context.TouristPlaces.AnyAsync(tp => tp.CityId == id))
            return new BadRequest(Messages.CityInUse);

        if (await _context.Flights.AnyAsync(f => f.OriginId == id || f.DestinationId == id))
            return new BadRequest(Messages.CityInUse);

        return new ApiResponse();
    }
}