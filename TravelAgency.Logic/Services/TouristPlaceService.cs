using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class TouristPlaceService : ITouristPlaceService
{
    private readonly TravelAgencyContext _context;

    public TouristPlaceService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateTouristPlace(TouristPlaceRequest touristPlace,
        UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await _context.TouristPlaces.AnyAsync(tp => tp.Name == touristPlace.Name))
            return new Conflict<IdResponse>(Messages.TouristPlaceExists);

        if (!await _context.Cities.AnyAsync(c => c.Id == touristPlace.CityId))
            return new NotFound<IdResponse>(Messages.CityNotFound);

        var entity = touristPlace.TouristPlace();
        _context.TouristPlaces.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> UpdateTouristPlace(Guid id, TouristPlaceRequest touristPlaceRequest, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var touristPlace = await _context.TouristPlaces.FindAsync(id);
        if (touristPlace is null) return new NotFound(Messages.TouristPlaceNotFound);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        if (await _context.TouristPlaces.AnyAsync(tp => tp.Name == touristPlaceRequest.Name && tp.Id != id))
            return new Conflict(Messages.TouristPlaceExists);

        if (!await _context.Cities.AnyAsync(c => c.Id == touristPlace.CityId))
            return new NotFound(Messages.CityNotFound);

        var newTouristPlace = touristPlaceRequest.TouristPlace(touristPlace);
        newTouristPlace.Id = id;

        _context.Update(newTouristPlace);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteTouristPlace(Guid id, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var touristPlace = await _context.TouristPlaces.FindAsync(id);
        if (touristPlace is null) return new NotFound(Messages.TouristPlaceNotFound);

        _context.TouristPlaces.Remove(touristPlace);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        if (await _context.Hotels.AnyAsync(h => h.TouristPlaceId == id))
            return new BadRequest(Messages.TouristPlaceHasHotel);
        if (await _context.Excursions.Include(e => e.Places).AnyAsync(e => e.Places.Any(p => p.Id == id)))
            return new BadRequest(Messages.TouristPlaceHasExcursion);

        return new ApiResponse();
    }
}