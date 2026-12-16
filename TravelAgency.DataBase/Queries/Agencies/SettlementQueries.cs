using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.DataBase.Queries.Agencies;

// The settlements and the movements of the balance (#16): the admin and the managers of an agency read
// the ones of their agency, the users of the app every one
public abstract class AgencyMoneyQuery<T> : IQueryEntity<T> where T : TravelAgency.Core.Entity
{
    protected readonly TravelAgencyContext Context;

    protected AgencyMoneyQuery(TravelAgencyContext context)
    {
        Context = context;
    }

    protected abstract IQueryable<T> OfAgency(IQueryable<T> source, Guid agencyId);

    public async Task<ApiResponse<IQueryable<T>>> Get(UserBasic? user)
    {
        var all = Context.Set<T>().AsNoTracking();
        if (user?.Role is Roles.AdminApp or Roles.EmployeeApp) return new ApiResponse<IQueryable<T>>(all);

        if (user?.Role is Roles.AdminAgency or Roles.ManagerAgency)
        {
            var agencyId = await Context.UserAgencies.Where(u => u.Id == user.Id).Select(u => u.AgencyId).FirstAsync();
            return new ApiResponse<IQueryable<T>>(OfAgency(all, agencyId));
        }

        return new Forbidden<IQueryable<T>>(Messages.NoPermission);
    }
}

public class SettlementQuery(TravelAgencyContext context) : AgencyMoneyQuery<Settlement>(context)
{
    protected override IQueryable<Settlement> OfAgency(IQueryable<Settlement> source, Guid agencyId) =>
        source.Where(s => s.AgencyId == agencyId);
}

public class LedgerEntryQuery(TravelAgencyContext context) : AgencyMoneyQuery<LedgerEntry>(context)
{
    protected override IQueryable<LedgerEntry> OfAgency(IQueryable<LedgerEntry> source, Guid agencyId) =>
        source.Where(e => e.AgencyId == agencyId);
}

public class CommissionRateQuery : IQueryEntity<CommissionRate>
{
    private readonly TravelAgencyContext _context;

    public CommissionRateQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    public Task<ApiResponse<IQueryable<CommissionRate>>> Get(UserBasic? user) =>
        Task.FromResult(user?.Role is Roles.AdminApp or Roles.EmployeeApp
            ? new ApiResponse<IQueryable<CommissionRate>>(_context.CommissionRates.AsNoTracking())
            : new Forbidden<IQueryable<CommissionRate>>(Messages.NotAdminOfApp));
}
