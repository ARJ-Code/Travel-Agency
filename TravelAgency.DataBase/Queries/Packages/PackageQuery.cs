using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Packages;

namespace TravelAgency.DataBase.Queries.Packages;

// The packages that can be sold, plus the rest for who manages them: the admins and managers of their
// agency (the one of its offers) and the users of the app.
public class PackageQuery : IQueryEntity<Package>
{
    private readonly TravelAgencyContext _context;

    public PackageQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IQueryable<Package>>> Get(UserBasic? userBasic)
    {
        var packages = _context.Packages.AsNoTracking();

        if (userBasic?.Role is Roles.AdminApp or Roles.EmployeeApp)
            return new ApiResponse<IQueryable<Package>>(packages);

        if (userBasic?.Role is Roles.AdminAgency or Roles.ManagerAgency)
        {
            var agencyId = await _context.UserAgencies.Where(u => u.Id == userBasic.Id).Select(u => (Guid?)u.AgencyId)
                .FirstOrDefaultAsync();
            if (agencyId is not null)
                return new ApiResponse<IQueryable<Package>>(packages.Where(Sellable.Package.Or(p =>
                    p.HotelOffers.Any(o => o.AgencyId == agencyId) ||
                    p.ExcursionOffers.Any(o => o.AgencyId == agencyId) ||
                    p.FlightOffers.Any(o => o.AgencyId == agencyId))));
        }

        return new ApiResponse<IQueryable<Package>>(packages.Where(Sellable.Package));
    }
}
