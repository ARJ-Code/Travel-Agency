using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Queries.Agencies;

// The history of the registration fee of agencies, for the users of the app
public class AgencyFeeQuery : IQueryEntity<AgencyFee>
{
    private readonly TravelAgencyContext _context;

    public AgencyFeeQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<AgencyFee>>> Get(UserBasic? userBasic)
    {
        if (userBasic?.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return Task.FromResult<ApiResponse<IQueryable<AgencyFee>>>(
                new Forbidden<IQueryable<AgencyFee>>(Messages.NotAdminOfApp));

        return Task.FromResult(new ApiResponse<IQueryable<AgencyFee>>(_context.AgencyFees.AsNoTracking()));
    }
}
