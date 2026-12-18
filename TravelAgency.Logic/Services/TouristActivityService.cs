using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class TouristActivityService : ITouristActivityService
{
    private readonly TravelAgencyContext _context;

    public TouristActivityService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateTouristActivity(TouristActivityRequest touristActivity,
        UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await _context.TouristActivities.AnyAsync(ta => ta.Name == touristActivity.Name))
            return new Conflict<IdResponse>(Messages.TouristActivityExists);

        var entity = touristActivity.TouristActivity();
        _context.TouristActivities.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> UpdateTouristActivity(Guid id, TouristActivityRequest touristActivityRequest,
        UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var touristActivity = await _context.TouristActivities.FindAsync(id);
        if (touristActivity is null) return new NotFound(Messages.TouristActivityNotFound);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        if (await _context.TouristActivities.AnyAsync(ta => ta.Name == touristActivityRequest.Name && id != ta.Id))
            return new Conflict(Messages.TouristActivityExists);

        var newTouristActivity = touristActivityRequest.TouristActivity(touristActivity);
        newTouristActivity.Id = id;

        _context.Update(newTouristActivity);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteTouristActivity(Guid id, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var touristActivity = await _context.TouristActivities.FindAsync(id);
        if (touristActivity is null) return new NotFound(Messages.TouristActivityNotFound);

        _context.TouristActivities.Remove(touristActivity);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        return await _context.Excursions.Include(e => e.Activities).AnyAsync(e => e.Activities.Any(a => a.Id == id))
            ? new BadRequest(Messages.TouristActivityHasExcursion)
            : new ApiResponse();
    }
}