using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Queries.Agencies;

// The documents of the review of the agencies: the users of the app read every one (of an agency), the
// users of an agency the ones of their agency; nobody else.
public class AgencyDocumentQuery : IQueryEntity<AgencyDocument>
{
    private readonly TravelAgencyContext _context;

    public AgencyDocumentQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IQueryable<AgencyDocument>>> Get(UserBasic? userBasic)
    {
        var documents = _context.AgencyDocuments.AsNoTracking().Where(d => d.AgencyId != null);

        if (userBasic?.Role is Roles.AdminApp or Roles.EmployeeApp)
            return new ApiResponse<IQueryable<AgencyDocument>>(documents);

        if (userBasic?.Role is not (Roles.AdminAgency or Roles.ManagerAgency or Roles.EmployeeAgency))
            return new Forbidden<IQueryable<AgencyDocument>>(Messages.NoPermission);

        var agencyId = await _context.UserAgencies.Where(u => u.Id == userBasic.Id).Select(u => (Guid?)u.AgencyId)
            .FirstOrDefaultAsync();
        if (agencyId is null) return new Forbidden<IQueryable<AgencyDocument>>(Messages.NoPermission);

        return new ApiResponse<IQueryable<AgencyDocument>>(documents.Where(d => d.AgencyId == agencyId));
    }
}
