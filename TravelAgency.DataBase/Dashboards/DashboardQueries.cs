using Microsoft.EntityFrameworkCore;

namespace TravelAgency.DataBase.Dashboards;

// The rows of the aggregations of the dashboards (#11, #12), computed by PostgreSQL. Money comes from the
// balance of the agencies (LedgerEntries: every sale and every refund, in the moment it happened) and the
// reserves from the confirmed ones created in the period. A scope of Guid.Empty is the whole platform.
public sealed class MoneyRow
{
    public DateTime? Period { get; set; }
    public decimal Sales { get; set; }
    public decimal Refunds { get; set; }
    public decimal CounterRevenue { get; set; }
    public decimal OnlineRevenue { get; set; }
    public decimal Commission { get; set; }
}

public sealed class ReserveCountRow
{
    public DateTime? Period { get; set; }
    public int CounterReserves { get; set; }
    public int OnlineReserves { get; set; }
    public int People { get; set; }
}

public sealed class CountRow
{
    public DateTime? Period { get; set; }
    public int Count { get; set; }
}

public sealed class TopPackageRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsSingleOffer { get; set; }
    public bool IsActive { get; set; }
    public int Reserves { get; set; }
    public int People { get; set; }
    public decimal Revenue { get; set; }
    public int? AvailablePlaces { get; set; }
}

public sealed class TopOfferRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTimeOffset? StartDate { get; set; }
    public int Reserves { get; set; }
    public int People { get; set; }
    public decimal Revenue { get; set; }
    public int AvailablePlaces { get; set; }
}

public sealed class EmployeeSalesRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
    public int Tickets { get; set; }
    public int People { get; set; }
    public decimal Revenue { get; set; }
}

public sealed class AgencyRankingRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string State { get; set; } = "";
    public int Reserves { get; set; }
    public int People { get; set; }
    public decimal Revenue { get; set; }
    public decimal Commission { get; set; }
}

public static class DashboardQueries
{
    // money in the period, as one row or by period (interval: day, week or month in the time zone)
    public static IQueryable<MoneyRow> Money(TravelAgencyContext db, Guid scope, DateTimeOffset from,
        DateTimeOffset to, string currency, string? interval = null, string timeZone = "UTC") =>
        db.Database.SqlQuery<MoneyRow>($"""
            SELECT CASE WHEN {interval}::text IS NULL THEN NULL
                    ELSE date_trunc({interval}::text, l."CreatedAt" AT TIME ZONE {timeZone}) END AS "Period",
                coalesce(sum(l."Amount") FILTER (WHERE l."Type" <> 'Refund'), 0) AS "Sales",
                coalesce(sum(l."Amount") FILTER (WHERE l."Type" = 'Refund'), 0) AS "Refunds",
                coalesce(sum(CASE WHEN l."Type" = 'Refund' THEN -l."Amount" ELSE l."Amount" END)
                    FILTER (WHERE coalesce(l."SaleType", l."Type") = 'CounterSale'), 0) AS "CounterRevenue",
                coalesce(sum(CASE WHEN l."Type" = 'Refund' THEN -l."Amount" ELSE l."Amount" END)
                    FILTER (WHERE coalesce(l."SaleType", l."Type") = 'OnlineSale'), 0) AS "OnlineRevenue",
                coalesce(sum(l."Commission"), 0) AS "Commission"
            FROM "LedgerEntries" l
            WHERE l."CreatedAt" >= {from} AND l."CreatedAt" < {to} AND l."Currency" = {currency}
                AND ({scope} = '00000000-0000-0000-0000-000000000000'::uuid OR l."AgencyId" = {scope})
            GROUP BY 1
            """);

    // the confirmed reserves created in the period (of the offers of the agency of the scope)
    public static IQueryable<ReserveCountRow> Reserves(TravelAgencyContext db, Guid scope, DateTimeOffset from,
        DateTimeOffset to, string? interval = null, string timeZone = "UTC") =>
        db.Database.SqlQuery<ReserveCountRow>($"""
            SELECT CASE WHEN {interval}::text IS NULL THEN NULL
                    ELSE date_trunc({interval}::text, r."CreatedAt" AT TIME ZONE {timeZone}) END AS "Period",
                (count(*) FILTER (WHERE r."Discriminator" = 'ReserveTicket'))::int AS "CounterReserves",
                (count(*) FILTER (WHERE r."Discriminator" = 'ReserveTourist'))::int AS "OnlineReserves",
                coalesce(sum(r."Quantity"), 0)::int AS "People"
            FROM "Reserves" r
            WHERE r."Status" = 'Confirmed' AND r."CreatedAt" >= {from} AND r."CreatedAt" < {to}
                AND ({scope} = '00000000-0000-0000-0000-000000000000'::uuid OR EXISTS (
                    SELECT 1 FROM "OfferReserve" x JOIN "Offers" o ON o."Id" = x."OffersId"
                    WHERE x."ReservesId" = r."Id" AND o."AgencyId" = {scope}))
            GROUP BY 1
            """);

    // the agencies and the tourists registered, by period
    public static IQueryable<CountRow> NewAgencies(TravelAgencyContext db, DateTimeOffset from, DateTimeOffset to,
        string interval, string timeZone) =>
        db.Database.SqlQuery<CountRow>($"""
            SELECT date_trunc({interval}::text, a."CreatedAt" AT TIME ZONE {timeZone}) AS "Period", count(*)::int AS "Count"
            FROM "Agencies" a WHERE a."CreatedAt" >= {from} AND a."CreatedAt" < {to}
            GROUP BY 1
            """);

    public static IQueryable<CountRow> NewTourists(TravelAgencyContext db, DateTimeOffset from, DateTimeOffset to,
        string interval, string timeZone) =>
        db.Database.SqlQuery<CountRow>($"""
            SELECT date_trunc({interval}::text, u."CreatedAt" AT TIME ZONE {timeZone}) AS "Period", count(*)::int AS "Count"
            FROM "Users" u WHERE u."Role" = 'Tourist' AND u."CreatedAt" >= {from} AND u."CreatedAt" < {to}
            GROUP BY 1
            """);

    // the packages of the agency most sold in the period, with the places left (of its fullest offer)
    public static Task<List<TopPackageRow>> TopPackages(TravelAgencyContext db, Guid agencyId, DateTimeOffset from,
        DateTimeOffset to, bool byReserves, int top) =>
        db.Database.SqlQuery<TopPackageRow>($"""
            WITH sold AS (
                SELECT r."PackageId", r."Quantity", r."Price" FROM "Reserves" r
                WHERE r."Status" = 'Confirmed' AND r."CreatedAt" >= {from} AND r."CreatedAt" < {to}
                    AND EXISTS (SELECT 1 FROM "OfferReserve" x JOIN "Offers" o ON o."Id" = x."OffersId"
                        WHERE x."ReservesId" = r."Id" AND o."AgencyId" = {agencyId})
            ), members(package_id, offer_id) AS (
                SELECT "PackagesId", "HotelOffersId" FROM "HotelOfferPackage"
                UNION ALL SELECT "PackagesId", "FlightOffersId" FROM "FlightOfferPackage"
                UNION ALL SELECT "PackagesId", "ExcursionOffersId" FROM "ExcursionOfferPackage"
            )
            SELECT p."Id", p."Name", p."IsSingleOffer", p."IsActive", count(*)::int AS "Reserves",
                sum(s."Quantity")::int AS "People", sum(s."Price") AS "Revenue",
                (SELECT min(o."Availability" - o."Reserved") FROM members m JOIN "Offers" o ON o."Id" = m.offer_id
                    WHERE m.package_id = p."Id") AS "AvailablePlaces"
            FROM sold s JOIN "Packages" p ON p."Id" = s."PackageId"
            GROUP BY p."Id"
            ORDER BY CASE WHEN {byReserves} THEN count(*) ELSE 0 END DESC, sum(s."Price") DESC, count(*) DESC, p."Id"
            LIMIT {top}
            """).ToListAsync();

    // the offers of the agency most sold in the period, alone or in packages: the revenue of a reserve is
    // split among its offers by their prices
    public static Task<List<TopOfferRow>> TopOffers(TravelAgencyContext db, Guid agencyId, DateTimeOffset from,
        DateTimeOffset to, bool byReserves, int top) =>
        db.Database.SqlQuery<TopOfferRow>($"""
            WITH sold AS (
                SELECT x."OffersId" AS offer_id, r."Quantity", r."Price", o."Price" AS offer_price,
                    sum(o."Price") OVER (PARTITION BY r."Id") AS total
                FROM "Reserves" r JOIN "OfferReserve" x ON x."ReservesId" = r."Id" JOIN "Offers" o ON o."Id" = x."OffersId"
                WHERE r."Status" = 'Confirmed' AND r."CreatedAt" >= {from} AND r."CreatedAt" < {to}
                    AND o."AgencyId" = {agencyId}
            )
            SELECT o."Id", o."Name", CASE o."Type" WHEN 0 THEN 'hotel' WHEN 1 THEN 'excursion' ELSE 'flight' END AS "Type",
                o."IsActive", o."StartDate", count(*)::int AS "Reserves", sum(s."Quantity")::int AS "People",
                round(sum(CASE WHEN s.total > 0 THEN s."Price" * s.offer_price / s.total ELSE 0 END), 2) AS "Revenue",
                o."Availability" - o."Reserved" AS "AvailablePlaces"
            FROM sold s JOIN "Offers" o ON o."Id" = s.offer_id
            GROUP BY o."Id"
            ORDER BY CASE WHEN {byReserves} THEN count(*) ELSE 0 END DESC, 8 DESC, count(*) DESC, o."Id"
            LIMIT {top}
            """).ToListAsync();

    // every user of the agency with what they sold at the counter in the period
    public static Task<List<EmployeeSalesRow>> Employees(TravelAgencyContext db, Guid agencyId, DateTimeOffset from,
        DateTimeOffset to) =>
        db.Database.SqlQuery<EmployeeSalesRow>($"""
            SELECT u."Id", u."Name", u."Email", u."Role", u."IsActive", count(r."Id")::int AS "Tickets",
                coalesce(sum(r."Quantity"), 0)::int AS "People", coalesce(sum(r."Price"), 0) AS "Revenue"
            FROM "Users" u
            LEFT JOIN "Reserves" r ON r."UserId" = u."Id" AND r."Discriminator" = 'ReserveTicket'
                AND r."Status" = 'Confirmed' AND r."CreatedAt" >= {from} AND r."CreatedAt" < {to}
            WHERE u."Discriminator" = 'UserAgency' AND u."AgencyId" = {agencyId}
            GROUP BY u."Id"
            ORDER BY 8 DESC, 6 DESC, u."Name", u."Id"
            """).ToListAsync();

    // the agencies that sold the most in the period, with their state
    public static Task<List<AgencyRankingRow>> Agencies(TravelAgencyContext db, DateTimeOffset from, DateTimeOffset to,
        string currency, bool byReserves, int top) =>
        db.Database.SqlQuery<AgencyRankingRow>($"""
            WITH money AS (
                SELECT l."AgencyId" AS agency_id,
                    sum(CASE WHEN l."Type" = 'Refund' THEN -l."Amount" ELSE l."Amount" END) AS revenue,
                    sum(l."Commission") AS commission
                FROM "LedgerEntries" l
                WHERE l."CreatedAt" >= {from} AND l."CreatedAt" < {to} AND l."Currency" = {currency}
                GROUP BY l."AgencyId"
            ), sold AS (
                SELECT agency_id, count(*)::int AS reserves, sum(quantity)::int AS people FROM (
                    SELECT DISTINCT r."Id", r."Quantity" AS quantity, o."AgencyId" AS agency_id
                    FROM "Reserves" r JOIN "OfferReserve" x ON x."ReservesId" = r."Id" JOIN "Offers" o ON o."Id" = x."OffersId"
                    WHERE r."Status" = 'Confirmed' AND r."CreatedAt" >= {from} AND r."CreatedAt" < {to}
                ) d GROUP BY agency_id
            )
            SELECT a."Id", a."Name", CASE WHEN NOT a."IsActive" THEN 'Inactive' WHEN a."Status" = 'Pending' THEN 'Pending'
                    WHEN a."Status" = 'Rejected' THEN 'Rejected'
                    WHEN a."RegistrationFee" > 0 AND a."FeePaidAt" IS NULL THEN 'FeePending' ELSE 'Active' END AS "State",
                coalesce(s.reserves, 0) AS "Reserves", coalesce(s.people, 0) AS "People",
                coalesce(m.revenue, 0) AS "Revenue", coalesce(m.commission, 0) AS "Commission"
            FROM "Agencies" a LEFT JOIN money m ON m.agency_id = a."Id" LEFT JOIN sold s ON s.agency_id = a."Id"
            WHERE m.agency_id IS NOT NULL OR s.agency_id IS NOT NULL
            ORDER BY CASE WHEN {byReserves} THEN coalesce(s.reserves, 0) ELSE 0 END DESC, 6 DESC, 4 DESC, a."Name", a."Id"
            LIMIT {top}
            """).ToListAsync();
}
