using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class FacilityService : IFacilityService
{
    private readonly TravelAgencyContext _context;

    public FacilityService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateFacility(FacilityRequest request, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await _context.Facilities.AnyAsync(a => a.Name == request.Name))
            return new Conflict<IdResponse>(Messages.FacilityExists);

        var entity = request.Facility();
        _context.Facilities.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> UpdateFacility(Guid id, FacilityRequest request, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var facility = await _context.Facilities.Include(x => x.Offers).Where(x => x.Id == id).FirstOrDefaultAsync();
        if (facility is null) return new NotFound(Messages.FacilityNotFound);

        if (facility.Offers.Any())
            return new BadRequest(Messages.FacilityInUse);

        if (await _context.Facilities.AnyAsync(a => a.Name == request.Name && a.Id != id))
            return new Conflict(Messages.FacilityExists);

        var newFacility = request.Facility(facility);

        _context.Update(newFacility);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteFacility(Guid id, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var facility = await _context.Facilities.Include(x => x.Offers).Where(x => x.Id == id).FirstOrDefaultAsync();
        if (facility is null) return new NotFound(Messages.FacilityNotFound);

        if (facility.Offers.Any())
            return new BadRequest(Messages.FacilityInUse);

        _context.Facilities.Remove(facility);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }
}