using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Api.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Search;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers;

// the public search of what can be booked; the filters are validated by SearchRequestValidator
[ApiController]
[Route("search")]
public class SearchController(TravelAgencyContext db) : ControllerBase
{
    public const string CacheTag = "product-search";

    [HttpGet]
    [OutputCache(Duration = 5, Tags = [CacheTag], VaryByQueryKeys = ["*"])]
    public async Task<ActionResult<List<ProductResult>>> Get([FromQuery] SearchRequest request,
        CancellationToken cancellation = default)
    {
        var query = ProductSearch.Query(db, NullIfEmpty(request.City), NullIfEmpty(request.Country), request.Q)
            .Where(p => p.AvailablePlaces >= request.People);
        if (request.Type != null) query = query.Where(p => p.Type == request.Type);
        if (request.MinPrice != null) query = query.Where(p => p.Price >= request.MinPrice);
        if (request.MaxPrice != null) query = query.Where(p => p.Price <= request.MaxPrice);
        // an offer without dates matches any travel dates while it is on sale
        var from = request.From?.ToUniversalTime();
        var to = request.To?.ToUniversalTime();
        if (from != null)
            query = query.Where(p => p.StartDate == null ? p.SaleUntil == null || p.SaleUntil >= from : p.StartDate >= from);
        if (to != null) query = query.Where(p => p.EndDate == null || p.EndDate <= to);

        if (request.Count)
            Response.Headers[TravelAgencyController.TotalCountHeader] = (await query.CountAsync(cancellation)).ToString();
        var ordered = request.Sort switch
        {
            "startDate" => query.OrderBy(p => p.StartDate == null).ThenBy(p => p.StartDate),
            "popularity" => query.OrderByDescending(p => p.Likes - p.Dislikes),
            _ => query.OrderBy(p => p.Price)
        };
        return await ordered.ThenBy(p => p.Id).Skip(request.Skip).Take(request.Top).ToListAsync(cancellation);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
