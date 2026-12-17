using Microsoft.AspNetCore.Mvc;

namespace TravelAgency.Logic.Request;

// the filters of GET /search, bound from the query string
public class SearchRequest
{
    public static readonly string[] Types = ["hotel", "flight", "excursion", "package"];
    public static readonly string[] Sorts = ["price", "startDate", "popularity"];

    public string? City { get; set; }
    public string? Country { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string? Type { get; set; }
    public string? Q { get; set; }
    public string Sort { get; set; } = "price";
    public int People { get; set; } = 1;

    [FromQuery(Name = "$skip")] public int Skip { get; set; }
    [FromQuery(Name = "$top")] public int Top { get; set; } = 50;
    [FromQuery(Name = "$count")] public bool Count { get; set; }
}
