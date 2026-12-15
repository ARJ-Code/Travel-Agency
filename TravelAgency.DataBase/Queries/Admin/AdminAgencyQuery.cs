using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;

namespace TravelAgency.DataBase.Queries.Admin;

// Every agency of the platform, for the users of the app
public class AdminAgencyQuery : IQueryEntity<AdminAgency>
{
    private readonly TravelAgencyContext _context;

    public AdminAgencyQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<AdminAgency>>> Get(UserBasic? userBasic)
    {
        if (userBasic?.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return Task.FromResult<ApiResponse<IQueryable<AdminAgency>>>(
                new Forbidden<IQueryable<AdminAgency>>(Messages.NotAdminOfApp));

        return Task.FromResult(new ApiResponse<IQueryable<AdminAgency>>(_context.Agencies.AsNoTracking()
            .Select(a => new AdminAgency
            {
                Id = a.Id, Name = a.Name, FaxNumber = a.FaxNumber, Address = a.Address, IsActive = a.IsActive,
                CreatedAt = a.CreatedAt, UserCount = a.Users.Count,
                OfferCount = _context.Offers.Count(o => o.AgencyId == a.Id)
            })));
    }
}
