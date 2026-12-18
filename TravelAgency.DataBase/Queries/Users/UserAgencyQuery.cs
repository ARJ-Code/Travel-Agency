using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;

namespace TravelAgency.DataBase.Queries.Users;

public class UserAgencyQuery : IQueryEntity<UserAgency>
{
    private readonly TravelAgencyContext _context;

    public UserAgencyQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IQueryable<UserAgency>>> Get(UserBasic? userBasic)
    {
        if (userBasic?.Role != Roles.AdminAgency)
            return new Forbidden<IQueryable<UserAgency>>(Messages.NotAdminOfAgency);

        var admin = await _context.UserAgencies.FindAsync(userBasic.Id);
        if (admin is null) return new NotFound<IQueryable<UserAgency>>(Messages.AgencyNotFound);

        return new ApiResponse<IQueryable<UserAgency>>(
            _context.UserAgencies.AsNoTracking().Where(x => x.AgencyId == admin.AgencyId && x.Id != admin.Id));
    }
}