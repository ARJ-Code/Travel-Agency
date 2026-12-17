using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Api.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Search;

namespace TravelAgency.Api.Controllers;

[ApiController]
[Route("search")]
public class SearchController(TravelAgencyContext db) : ControllerBase
{
    public const string CacheTag = "product-search";

    [HttpGet]
    [OutputCache(Duration = 5, Tags = [CacheTag], VaryByQueryKeys = ["*"])]
    public async Task<ActionResult<List<ProductResult>>> Get(string? city, string? country, DateTimeOffset? from,
        DateTimeOffset? to, decimal? minPrice, decimal? maxPrice, string? type, string? q, string sort = "price",
        int people = 1, [FromQuery(Name = "$skip")] int skip = 0,
        [FromQuery(Name = "$top")] int top = TravelAgencyController.DefaultPageSize,
        [FromQuery(Name = "$count")] bool count = false, CancellationToken cancellation = default)
    {
        if (people < 1 || skip < 0 || top is < 0 or > TravelAgencyController.MaxPageSize ||
            minPrice < 0 || maxPrice < 0 || minPrice > maxPrice || from > to ||
            type is not (null or "hotel" or "excursion" or "flight" or "package") ||
            sort is not ("price" or "startDate" or "popularity"))
            return Problem(statusCode: 400);

        var query = ProductSearch.Query(db, city?.Trim(), country?.Trim(), q)
            .Where(p => p.AvailablePlaces >= people);
        if (type != null) query = query.Where(p => p.Type == type);
        if (minPrice != null) query = query.Where(p => p.Price >= minPrice);
        if (maxPrice != null) query = query.Where(p => p.Price <= maxPrice);
        from = from?.ToUniversalTime();
        to = to?.ToUniversalTime();
        if (from != null) query = query.Where(p => p.StartDate == null ? p.SaleUntil == null || p.SaleUntil >= from : p.StartDate >= from);
        if (to != null) query = query.Where(p => p.EndDate == null || p.EndDate <= to);

        if (count) Response.Headers[TravelAgencyController.TotalCountHeader] = (await query.CountAsync(cancellation)).ToString();
        var ordered = sort switch
        {
            "startDate" => query.OrderBy(p => p.StartDate == null).ThenBy(p => p.StartDate),
            "popularity" => query.OrderByDescending(p => p.Likes - p.Dislikes),
            _ => query.OrderBy(p => p.Price)
        };
        return await ordered.ThenBy(p => p.Id).Skip(skip).Take(top).ToListAsync(cancellation);
    }
}
