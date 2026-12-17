using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Dashboards;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Dashboards;

// The dashboards of the agencies (#11) and of the app (#12): aggregations computed by PostgreSQL, a few
// queries per endpoint. The admin and the managers of an agency read the one of their agency (its
// employees do not: they only sell); the users of the app read theirs and the one of any agency.
public interface IDashboardService
{
    Task<ApiResponse<AgencySummaryResponse>> AgencySummary(DashboardRequest request, UserBasic user);
    Task<ApiResponse<SeriesResponse<SalesPoint>>> AgencySales(DashboardRequest request, UserBasic user);
    Task<ApiResponse<RankingResponse<TopPackageRow>>> TopPackages(DashboardRequest request, UserBasic user);
    Task<ApiResponse<RankingResponse<TopOfferRow>>> TopOffers(DashboardRequest request, UserBasic user);
    Task<ApiResponse<RankingResponse<EmployeeSalesRow>>> Employees(DashboardRequest request, UserBasic user);

    Task<ApiResponse<AppSummaryResponse>> AppSummary(DashboardRequest request);
    Task<ApiResponse<FeesResponse>> Fees(DashboardRequest request);
    Task<ApiResponse<RankingResponse<AgencyRankingRow>>> Agencies(DashboardRequest request);
    Task<ApiResponse<SeriesResponse<ActivityPoint>>> Activity(DashboardRequest request);
    Task<ApiResponse<PendingResponse>> Pending();
    Task<ApiResponse<CatalogUsageResponse>> Catalog(DashboardRequest request);
}

public class DashboardService : IDashboardService
{
    private readonly TravelAgencyContext _context;
    private readonly PlatformOptions _platform;
    private readonly TimeProvider _time;

    public DashboardService(TravelAgencyContext context, IOptions<PlatformOptions> platform, TimeProvider time)
    {
        _context = context;
        _platform = platform.Value;
        _time = time;
    }

    private string Currency => _platform.Currency;

    private (DateTimeOffset From, DateTimeOffset To) Period(DashboardRequest request) =>
        request.Period(_time.GetUtcNow());

    // the agency whose dashboard the user reads
    private async Task<ApiResponse<Guid>> AgencyOf(DashboardRequest request, UserBasic user)
    {
        if (user.Role is Roles.AdminAgency or Roles.ManagerAgency)
            return new ApiResponse<Guid>(await _context.UserAgencies.Where(u => u.Id == user.Id)
                .Select(u => u.AgencyId).FirstAsync());

        if (user.Role is Roles.AdminApp or Roles.EmployeeApp)
        {
            if (request.AgencyId is null) return new BadRequest<Guid>(Messages.DashboardAgencyRequired);
            return await _context.Agencies.AnyAsync(a => a.Id == request.AgencyId)
                ? new ApiResponse<Guid>(request.AgencyId.Value)
                : new NotFound<Guid>(Messages.AgencyNotFound);
        }

        return new Forbidden<Guid>(Messages.NoPermission);
    }

    private async Task<SalesSummary> Sales(Guid scope, DateTimeOffset from, DateTimeOffset to)
    {
        var money = (await DashboardQueries.Money(_context, scope, from, to, Currency).ToListAsync())
            .FirstOrDefault() ?? new MoneyRow();
        var reserves = (await DashboardQueries.Reserves(_context, scope, from, to).ToListAsync())
            .FirstOrDefault() ?? new ReserveCountRow();

        var count = reserves.CounterReserves + reserves.OnlineReserves;
        var revenue = money.CounterRevenue + money.OnlineRevenue;
        return new SalesSummary(count, reserves.CounterReserves, reserves.OnlineReserves, reserves.People,
            money.Sales, money.Refunds, revenue, money.CounterRevenue, money.OnlineRevenue, money.Commission,
            revenue - money.Commission, count == 0 ? 0 : Money.Round(revenue / count));
    }

    public async Task<ApiResponse<AgencySummaryResponse>> AgencySummary(DashboardRequest request, UserBasic user)
    {
        var agency = await AgencyOf(request, user);
        if (!agency.Ok) return agency.ConvertApiResponse<AgencySummaryResponse>();

        var (from, to) = Period(request);
        var current = await Sales(agency.Value, from, to);
        var previous = await Sales(agency.Value, from - (to - from), from);
        return new ApiResponse<AgencySummaryResponse>(new AgencySummaryResponse(from, to, Currency, current, previous));
    }

    public async Task<ApiResponse<SeriesResponse<SalesPoint>>> AgencySales(DashboardRequest request, UserBasic user)
    {
        var agency = await AgencyOf(request, user);
        if (!agency.Ok) return agency.ConvertApiResponse<SeriesResponse<SalesPoint>>();

        var (from, to) = Period(request);
        var zone = _platform.TimeZone;
        var money = await DashboardQueries.Money(_context, agency.Value, from, to, Currency, request.Interval, zone)
            .ToDictionaryAsync(r => r.Period!.Value);
        var reserves = await DashboardQueries.Reserves(_context, agency.Value, from, to, request.Interval, zone)
            .ToDictionaryAsync(r => r.Period!.Value);

        var points = Buckets(from, to, request.Interval).Select(b =>
        {
            var m = money.GetValueOrDefault(b.Local) ?? new MoneyRow();
            var r = reserves.GetValueOrDefault(b.Local) ?? new ReserveCountRow();
            return new SalesPoint(b.Start, r.CounterReserves + r.OnlineReserves, r.CounterReserves, r.OnlineReserves,
                r.People, m.CounterRevenue + m.OnlineRevenue, m.CounterRevenue, m.OnlineRevenue, m.Commission);
        }).ToList();
        return new ApiResponse<SeriesResponse<SalesPoint>>(
            new SeriesResponse<SalesPoint>(from, to, request.Interval, zone, Currency, points));
    }

    public async Task<ApiResponse<RankingResponse<TopPackageRow>>> TopPackages(DashboardRequest request, UserBasic user)
    {
        var agency = await AgencyOf(request, user);
        if (!agency.Ok) return agency.ConvertApiResponse<RankingResponse<TopPackageRow>>();

        var (from, to) = Period(request);
        var items = await DashboardQueries.TopPackages(_context, agency.Value, from, to, request.OrderBy == "reserves",
            request.Top);
        return new ApiResponse<RankingResponse<TopPackageRow>>(new RankingResponse<TopPackageRow>(from, to, Currency, items));
    }

    public async Task<ApiResponse<RankingResponse<TopOfferRow>>> TopOffers(DashboardRequest request, UserBasic user)
    {
        var agency = await AgencyOf(request, user);
        if (!agency.Ok) return agency.ConvertApiResponse<RankingResponse<TopOfferRow>>();

        var (from, to) = Period(request);
        var items = await DashboardQueries.TopOffers(_context, agency.Value, from, to, request.OrderBy == "reserves",
            request.Top);
        return new ApiResponse<RankingResponse<TopOfferRow>>(new RankingResponse<TopOfferRow>(from, to, Currency, items));
    }

    public async Task<ApiResponse<RankingResponse<EmployeeSalesRow>>> Employees(DashboardRequest request, UserBasic user)
    {
        var agency = await AgencyOf(request, user);
        if (!agency.Ok) return agency.ConvertApiResponse<RankingResponse<EmployeeSalesRow>>();

        var (from, to) = Period(request);
        var items = await DashboardQueries.Employees(_context, agency.Value, from, to);
        return new ApiResponse<RankingResponse<EmployeeSalesRow>>(new RankingResponse<EmployeeSalesRow>(from, to, Currency, items));
    }

    public async Task<ApiResponse<AppSummaryResponse>> AppSummary(DashboardRequest request)
    {
        var (from, to) = Period(request);

        var states = await _context.Agencies.AsNoTracking()
            .Select(a => !a.IsActive ? AgencyStates.Inactive
                : a.Status == AgencyStatus.Pending ? AgencyStates.Pending
                : a.Status == AgencyStatus.Rejected ? AgencyStates.Rejected
                : a.RegistrationFee > 0 && a.FeePaidAt == null ? AgencyStates.FeePending
                : AgencyStates.Active)
            .GroupBy(s => s).Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync();
        var agencies = AgencyStates.All
            .Select(s => new CountByState(s, states.FirstOrDefault(x => x.State == s)?.Count ?? 0)).ToList();

        var users = (await _context.Users.AsNoTracking().GroupBy(u => u.Role)
                .Select(g => new { Role = g.Key, Active = g.Count(u => u.IsActive), Inactive = g.Count(u => !u.IsActive) })
                .ToListAsync())
            .OrderBy(u => u.Role).Select(u => new UsersByRole(u.Role, u.Active, u.Inactive)).ToList();

        var newAgencies = await _context.Agencies.CountAsync(a => a.CreatedAt >= from && a.CreatedAt < to);
        var newTourists = await _context.Users.CountAsync(u => u.Role == Roles.Tourist && u.CreatedAt >= from && u.CreatedAt < to);
        var activeOffers = await _context.Offers.CountAsync(o => o.IsActive);
        var activePackages = await _context.Packages.CountAsync(p => p.IsActive && !p.IsSingleOffer);

        var sales = await Sales(Guid.Empty, from, to);
        var previous = await Sales(Guid.Empty, from - (to - from), from);
        var fees = await CollectedFees(from, to);

        return new ApiResponse<AppSummaryResponse>(new AppSummaryResponse(from, to, Currency, agencies, users,
            newAgencies, newTourists, activeOffers, activePackages, sales, previous,
            new PlatformRevenue(sales.Commission, fees.Amount, sales.Commission + fees.Amount)));
    }

    private async Task<(int Count, decimal Amount)> CollectedFees(DateTimeOffset from, DateTimeOffset to)
    {
        var paid = _context.AgencyFeePayments.AsNoTracking().Where(p =>
            p.Status == PaymentStatus.Completed && p.PaidAt >= from && p.PaidAt < to && p.Currency == Currency);
        return (await paid.CountAsync(), await paid.SumAsync(p => (decimal?)p.Amount) ?? 0);
    }

    public async Task<ApiResponse<FeesResponse>> Fees(DashboardRequest request)
    {
        var (from, to) = Period(request);
        var collected = await CollectedFees(from, to);
        var pending = _context.Agencies.AsNoTracking().Where(a => a.IsActive && a.Status == AgencyStatus.Approved &&
                                                                 a.RegistrationFee > 0 && a.FeePaidAt == null);
        var current = await _context.AgencyFees.AsNoTracking().OrderByDescending(f => f.From).FirstOrDefaultAsync();

        return new ApiResponse<FeesResponse>(new FeesResponse(from, to, collected.Count, collected.Amount,
            await pending.CountAsync(), await pending.SumAsync(a => a.RegistrationFee) ?? 0, current?.Amount,
            current?.Currency ?? Currency));
    }

    public async Task<ApiResponse<RankingResponse<AgencyRankingRow>>> Agencies(DashboardRequest request)
    {
        var (from, to) = Period(request);
        var items = await DashboardQueries.Agencies(_context, from, to, Currency, request.OrderBy == "reserves",
            request.Top);
        return new ApiResponse<RankingResponse<AgencyRankingRow>>(new RankingResponse<AgencyRankingRow>(from, to, Currency, items));
    }

    public async Task<ApiResponse<SeriesResponse<ActivityPoint>>> Activity(DashboardRequest request)
    {
        var (from, to) = Period(request);
        var zone = _platform.TimeZone;
        var interval = request.Interval;
        var money = await DashboardQueries.Money(_context, Guid.Empty, from, to, Currency, interval, zone)
            .ToDictionaryAsync(r => r.Period!.Value);
        var reserves = await DashboardQueries.Reserves(_context, Guid.Empty, from, to, interval, zone)
            .ToDictionaryAsync(r => r.Period!.Value);
        var agencies = await DashboardQueries.NewAgencies(_context, from, to, interval, zone)
            .ToDictionaryAsync(r => r.Period!.Value, r => r.Count);
        var tourists = await DashboardQueries.NewTourists(_context, from, to, interval, zone)
            .ToDictionaryAsync(r => r.Period!.Value, r => r.Count);

        var points = Buckets(from, to, interval).Select(b =>
        {
            var m = money.GetValueOrDefault(b.Local) ?? new MoneyRow();
            var r = reserves.GetValueOrDefault(b.Local) ?? new ReserveCountRow();
            return new ActivityPoint(b.Start, agencies.GetValueOrDefault(b.Local), tourists.GetValueOrDefault(b.Local),
                r.CounterReserves + r.OnlineReserves, r.People, m.CounterRevenue + m.OnlineRevenue, m.CounterRevenue,
                m.OnlineRevenue, m.Commission);
        }).ToList();
        return new ApiResponse<SeriesResponse<ActivityPoint>>(
            new SeriesResponse<ActivityPoint>(from, to, interval, zone, Currency, points));
    }

    public async Task<ApiResponse<PendingResponse>> Pending()
    {
        var now = _time.GetUtcNow();
        var approvals = _context.Agencies.AsNoTracking().Where(a => a.Status == AgencyStatus.Pending && a.IsActive);
        var oldest = await approvals.OrderBy(a => a.CreatedAt).Take(10)
            .Select(a => new PendingAgency(a.Id, a.Name, a.LegalName, a.CreatedAt, a.Documents.Count)).ToListAsync();

        return new ApiResponse<PendingResponse>(new PendingResponse(
            await approvals.CountAsync(), oldest,
            await _context.Agencies.CountAsync(a => a.IsActive && a.Status == AgencyStatus.Approved &&
                                                    a.RegistrationFee > 0 && a.FeePaidAt == null),
            await _context.AgencyPayoutAccounts.CountAsync(p => !p.Verified),
            await _context.Agencies.CountAsync(a => a.SettlementRequestedAt != null),
            await _context.Settlements.CountAsync(s => s.Status == SettlementStatus.PayoutPending),
            await _context.Settlements.CountAsync(s => s.Status == SettlementStatus.ChargePending && s.DueAt < now)));
    }

    public async Task<ApiResponse<CatalogUsageResponse>> Catalog(DashboardRequest request)
    {
        var top = request.Top;
        var hotels = await Top(_context.Hotels.AsNoTracking().Select(h => new Usage
        {
            Id = h.Id, Name = h.Name, ActiveOffers = _context.HotelOffers.Count(o => o.HotelId == h.Id && o.IsActive)
        }), top);
        var excursions = await Top(_context.Excursions.AsNoTracking().Select(e => new Usage
        {
            Id = e.Id, Name = e.Name,
            ActiveOffers = _context.ExcursionOffers.Count(o => o.ExcursionId == e.Id && o.IsActive)
        }), top);
        var flights = await Top(_context.Flights.AsNoTracking().Select(f => new Usage
        {
            Id = f.Id, Name = f.Company + " · " + f.Origin.Name + " → " + f.Destination.Name,
            ActiveOffers = _context.FlightOffers.Count(o => o.FlightId == f.Id && o.IsActive)
        }), top);

        return new ApiResponse<CatalogUsageResponse>(new CatalogUsageResponse(hotels, excursions, flights));
    }

    private sealed class Usage
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = "";
        public int ActiveOffers { get; init; }
    }

    private static async Task<List<CatalogUsage>> Top(IQueryable<Usage> usages, int top) =>
        (await usages.Where(u => u.ActiveOffers > 0).OrderByDescending(u => u.ActiveOffers).ThenBy(u => u.Name)
            .Take(top).ToListAsync())
        .Select(u => new CatalogUsage(u.Id, u.Name, u.ActiveOffers)).ToList();

    // the periods of a series in the time zone of the platform, as PostgreSQL truncates them (weeks start
    // on Monday): Local is the key of the rows, Start the moment it begins
    private IEnumerable<(DateTime Local, DateTimeOffset Start)> Buckets(DateTimeOffset from, DateTimeOffset to,
        string interval)
    {
        var zone = _platform.TimeZoneInfo();
        var local = Truncate(TimeZoneInfo.ConvertTime(from, zone).DateTime, interval);
        var end = TimeZoneInfo.ConvertTime(to, zone).DateTime;
        while (local < end)
        {
            var offset = zone.IsInvalidTime(local) ? zone.BaseUtcOffset : zone.GetUtcOffset(local);
            yield return (local, new DateTimeOffset(local, offset));
            local = interval switch
            {
                DashboardIntervals.Week => local.AddDays(7),
                DashboardIntervals.Month => local.AddMonths(1),
                _ => local.AddDays(1)
            };
        }
    }

    private static DateTime Truncate(DateTime local, string interval) => interval switch
    {
        DashboardIntervals.Week => local.Date.AddDays(-(((int)local.DayOfWeek + 6) % 7)),
        DashboardIntervals.Month => new DateTime(local.Year, local.Month, 1),
        _ => local.Date
    };
}
