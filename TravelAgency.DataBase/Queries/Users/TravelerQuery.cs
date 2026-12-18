using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase.Queries.Users;

// The travelers saved by a tourist: only theirs, and nobody else reads them
public class TravelerQuery : IQueryEntity<Traveler>
{
    private readonly TravelAgencyContext _context;

    public TravelerQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<Traveler>>> Get(UserBasic? userBasic)
    {
        if (userBasic?.Role != Roles.Tourist)
            return Task.FromResult<ApiResponse<IQueryable<Traveler>>>(
                new Forbidden<IQueryable<Traveler>>(Messages.NoPermission));

        return Task.FromResult(new ApiResponse<IQueryable<Traveler>>(
            _context.Travelers.AsNoTracking().Where(t => t.TouristId == userBasic.Id)));
    }
}
