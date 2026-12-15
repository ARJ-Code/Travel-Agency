using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Audit;

namespace TravelAgency.DataBase.Queries.Audit;

// The users of the app read the whole log; the admins and managers of an agency, the entries about
// their agency and what belongs to it.
public class AuditQuery : IQueryEntity<AuditEntry>
{
    private readonly TravelAgencyContext _context;

    public AuditQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IQueryable<AuditEntry>>> Get(UserBasic? userBasic)
    {
        var entries = _context.AuditEntries.AsNoTracking();

        if (userBasic?.Role is Roles.AdminApp or Roles.EmployeeApp)
            return new ApiResponse<IQueryable<AuditEntry>>(entries);

        if (userBasic?.Role is not (Roles.AdminAgency or Roles.ManagerAgency))
            return new Forbidden<IQueryable<AuditEntry>>(Messages.NoPermission);

        var agencyId = await _context.UserAgencies.Where(u => u.Id == userBasic.Id).Select(u => (Guid?)u.AgencyId)
            .FirstOrDefaultAsync();
        if (agencyId is null) return new Forbidden<IQueryable<AuditEntry>>(Messages.NoPermission);

        return new ApiResponse<IQueryable<AuditEntry>>(entries.Where(e => e.AgencyId == agencyId));
    }
}
