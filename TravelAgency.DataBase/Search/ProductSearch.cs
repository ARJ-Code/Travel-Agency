using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;

namespace TravelAgency.DataBase.Search;

public sealed class ProductResult
{
    public Guid Id { get; set; }
    public Guid PackageId { get; set; }
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public string Currency { get; set; } = "";
    public DateTimeOffset? StartDate { get; set; }
    public DateTimeOffset? EndDate { get; set; }
    public DateTimeOffset? SaleUntil { get; set; }
    public int AvailablePlaces { get; set; }
    public string ImageUrl { get; set; } = "";
    public Guid AgencyId { get; set; }
    public string AgencyName { get; set; } = "";
    public int Likes { get; set; }
    public int Dislikes { get; set; }
}

public static class ProductSearch
{
    // Search every bookable package once. Its single-offer FK selects the public offer identity.
    public static IQueryable<ProductResult> Query(TravelAgencyContext db, string? city, string? country, string? text)
    {
        var pattern = string.IsNullOrWhiteSpace(text) ? null :
            "%" + text.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        return db.Database.SqlQuery<ProductResult>($"""
            WITH members(package_id, offer_id) AS (
                SELECT "PackagesId", "HotelOffersId" FROM "HotelOfferPackage"
                UNION ALL SELECT "PackagesId", "FlightOffersId" FROM "FlightOfferPackage"
                UNION ALL SELECT "PackagesId", "ExcursionOffersId" FROM "ExcursionOfferPackage"
            ), destinations(offer_id, city_id) AS (
                SELECT o."Id", tp."CityId" FROM "Offers" o JOIN "Hotels" h ON h."Id" = o."HotelId"
                    JOIN "TouristPlaces" tp ON tp."Id" = h."TouristPlaceId"
                UNION ALL SELECT o."Id", f."DestinationId" FROM "Offers" o JOIN "Flights" f ON f."Id" = o."FlightId"
                UNION ALL SELECT o."Id", tp."CityId" FROM "Offers" o
                    JOIN "ExcursionTouristPlace" ep ON ep."ExcursionsId" = o."ExcursionId"
                    JOIN "TouristPlaces" tp ON tp."Id" = ep."PlacesId"
                UNION ALL SELECT o."Id", tp."CityId" FROM "Offers" o
                    JOIN "ExcursionHotel" eh ON eh."OverNightExcursionsId" = o."ExcursionId"
                    JOIN "Hotels" h ON h."Id" = eh."HotelsId"
                    JOIN "TouristPlaces" tp ON tp."Id" = h."TouristPlaceId"
            )
            SELECT coalesce(p."SingleOfferId", p."Id") AS "Id", p."Id" AS "PackageId",
                CASE WHEN p."IsSingleOffer" THEN min(CASE WHEN h."Id" IS NOT NULL THEN 'hotel'
                    WHEN f."Id" IS NOT NULL THEN 'flight' ELSE 'excursion' END) ELSE 'package' END AS "Type",
                p."Name", coalesce(s."Description", p."Description") AS "Description", p."Price", p."Currency",
                min(o."StartDate") AS "StartDate", max(o."EndDate") AS "EndDate", min(o."SaleUntil") AS "SaleUntil",
                min(o."Availability" - o."Reserved") AS "AvailablePlaces",
                (array_agg(i."Url" ORDER BY o."Id"))[1] AS "ImageUrl",
                (array_agg(a."Id" ORDER BY o."Id"))[1] AS "AgencyId", min(a."Name") AS "AgencyName",
                sum(r.likes)::int AS "Likes", sum(r.dislikes)::int AS "Dislikes"
            FROM "Packages" p JOIN members m ON m.package_id = p."Id" JOIN "Offers" o ON o."Id" = m.offer_id
            LEFT JOIN "Offers" s ON s."Id" = p."SingleOfferId"
            JOIN "Images" i ON i."Id" = o."ImageId" JOIN "Agencies" a ON a."Id" = o."AgencyId"
            LEFT JOIN "Hotels" h ON h."Id" = o."HotelId"
            LEFT JOIN "Flights" f ON f."Id" = o."FlightId"
            LEFT JOIN "Excursions" e ON e."Id" = o."ExcursionId"
            CROSS JOIN LATERAL (
                SELECT count(*) FILTER (WHERE "ReactionState" = 0) AS likes,
                    count(*) FILTER (WHERE "ReactionState" = 1) AS dislikes FROM "Reactions" WHERE "OfferId" = o."Id"
            ) r
            WHERE p."IsActive" AND (CAST({pattern} AS text) IS NULL OR
                p."Id" IN (SELECT pkg."Id" FROM "Packages" pkg WHERE pkg."SingleOfferId" IS NULL
                    AND (pkg."Name" || ' ' || pkg."Description") ILIKE {pattern}) OR
                p."SingleOfferId" IN (SELECT off."Id" FROM "Offers" off
                    WHERE (off."Name" || ' ' || off."Description") ILIKE {pattern}))
            GROUP BY p."Id", s."Description"
            HAVING bool_and(o."IsActive" AND a."IsActive" AND a."Status" = {AgencyStatus.Approved}
                AND (coalesce(a."RegistrationFee", 0) = 0 OR a."FeePaidAt" IS NOT NULL)
                AND NOT EXISTS (SELECT 1 FROM "Settlements" st WHERE st."AgencyId" = a."Id"
                    AND st."Status" = {SettlementStatus.ChargePending} AND st."DueAt" < now())
                AND coalesce(h."IsActive", f."IsActive", e."IsActive", false)
                AND coalesce(o."StartDate", o."SaleUntil", 'infinity'::timestamptz) >= now())
            AND ((CAST({city} AS text) IS NULL AND CAST({country} AS text) IS NULL) OR bool_or(EXISTS (
                SELECT 1 FROM destinations d JOIN "Cities" c ON c."Id" = d.city_id WHERE d.offer_id = o."Id"
                AND (CAST({city} AS text) IS NULL OR lower(c."Name") = lower({city}))
                AND (CAST({country} AS text) IS NULL OR c."CountryCode" = upper({country})))))
            """);
    }
}
