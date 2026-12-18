using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Services;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class ExcursionService : IExcursionService
{
    private readonly TravelAgencyContext _context;

    public ExcursionService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateExcursion(ExcursionRequest request, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await _context.Excursions.AnyAsync(a => a.Name == request.Name))
            return new Conflict<IdResponse>(Messages.ExcursionExists);

        if (request.Places.Count == 0 || request.Activities.Count == 0)
            return new BadRequest<IdResponse>(Messages.ExcursionNeedsActivityAndPlace);

        var response = await CreateExcursion(request);
        if (!response.Ok) return response.ConvertApiResponse<IdResponse>();

        var entity = response.Value!;
        _context.Excursions.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> UpdateExcursion(Guid id, ExcursionRequest request, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var excursion = await _context.Excursions.Include(x => x.Activities).Include(x => x.Places)
            .Include(x => x.Hotels)
            .Where(x => x.Id == id).FirstOrDefaultAsync();
        if (excursion is null) return new NotFound(Messages.ExcursionNotFound);

        if (await _context.Excursions.AnyAsync(a => a.Name == request.Name && a.Id != id))
            return new Conflict(Messages.ExcursionExists);

        if (request.Places.Count == 0 || request.Activities.Count == 0)
            return new BadRequest(Messages.ExcursionNeedsActivityAndPlace);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var response = await CreateExcursion(request, excursion);
        if (!response.Ok) return response.ConvertApiResponse();

        var newExcursion = response.Value!;

        _context.Update(newExcursion);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteExcursion(Guid id, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var excursion = await _context.Excursions.FindAsync(id);
        if (excursion is null) return new NotFound(Messages.ExcursionNotFound);

        _context.Excursions.Remove(excursion);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse<Excursion>> CreateExcursion(ExcursionRequest request,
        Excursion? excursion = null)
    {
        excursion = request.Excursion(excursion);
        excursion.Activities.Clear();
        excursion.Places.Clear();
        excursion.Hotels.Clear();

        foreach (var item in request.Places)
        {
            var place = await _context.TouristPlaces.FindAsync(item);
            if (place is null)
                return new BadRequest<Excursion>(Messages.TouristPlaceNotFound);

            excursion.Places.Add(place);
        }

        foreach (var item in request.Activities)
        {
            var activity = await _context.TouristActivities.FindAsync(item);
            if (activity is null)
                return new BadRequest<Excursion>(Messages.TouristActivityNotFound);

            excursion.Activities.Add(activity);
        }

        foreach (var item in request.Hotels)
        {
            var hotel = await _context.Hotels.FindAsync(item);
            if (hotel is null)
                return new BadRequest<Excursion>(Messages.HotelNotFound);

            excursion.Hotels.Add(hotel);
        }

        return new ApiResponse<Excursion>(excursion);
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        return await _context.ExcursionOffers.AnyAsync(o => o.ExcursionId == id)
            ? new BadRequest(Messages.ExcursionHasOffer)
            : new ApiResponse();
    }
}