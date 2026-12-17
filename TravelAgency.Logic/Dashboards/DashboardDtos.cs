namespace TravelAgency.Logic.Dashboards;

// The sales of a period: reserves are the confirmed ones created in it; money is what the balance of the
// agencies moved in it (sales minus refunds by channel, and the commission of the platform)
public record SalesSummary(
    int Reserves,
    int CounterReserves,
    int OnlineReserves,
    int People,
    decimal Sales,
    decimal Refunds,
    decimal Revenue,
    decimal CounterRevenue,
    decimal OnlineRevenue,
    decimal Commission,
    decimal NetRevenue,
    decimal AverageTicket);

// GET /dashboard/agency/summary
public record AgencySummaryResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    string Currency,
    SalesSummary Current,
    SalesSummary Previous);

// a period of a series: its start in the time zone of the platform
public record SalesPoint(
    DateTimeOffset Period,
    int Reserves,
    int CounterReserves,
    int OnlineReserves,
    int People,
    decimal Revenue,
    decimal CounterRevenue,
    decimal OnlineRevenue,
    decimal Commission);

public record ActivityPoint(
    DateTimeOffset Period,
    int NewAgencies,
    int NewTourists,
    int Reserves,
    int People,
    decimal Revenue,
    decimal CounterRevenue,
    decimal OnlineRevenue,
    decimal Commission);

public record SeriesResponse<T>(DateTimeOffset From, DateTimeOffset To, string Interval, string TimeZone,
    string Currency, List<T> Points);

public record RankingResponse<T>(DateTimeOffset From, DateTimeOffset To, string Currency, List<T> Items);

public record CountByState(string State, int Count);

public record UsersByRole(string Role, int Active, int Inactive);

public record PlatformRevenue(decimal Commission, decimal Fees, decimal Total);

// GET /dashboard/app/summary
public record AppSummaryResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    string Currency,
    List<CountByState> Agencies,
    List<UsersByRole> Users,
    int NewAgencies,
    int NewTourists,
    int ActiveOffers,
    int ActivePackages,
    SalesSummary Sales,
    SalesSummary PreviousSales,
    PlatformRevenue PlatformRevenue);

// GET /dashboard/app/fees
public record FeesResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    int Collected,
    decimal CollectedAmount,
    int Pending,
    decimal PendingAmount,
    decimal? CurrentFee,
    string Currency);

public record PendingAgency(Guid Id, string Name, string LegalName, DateTimeOffset CreatedAt, int DocumentCount);

// GET /dashboard/app/pending: what needs an action of the app
public record PendingResponse(
    int Approvals,
    List<PendingAgency> OldestApprovals,
    int FeePending,
    int PayoutAccountsToVerify,
    int SettlementRequests,
    int PayoutsPending,
    int ChargesOverdue);

public record CatalogUsage(Guid Id, string Name, int ActiveOffers);

// GET /dashboard/app/catalog: the services in the most active offers
public record CatalogUsageResponse(List<CatalogUsage> Hotels, List<CatalogUsage> Excursions, List<CatalogUsage> Flights);
