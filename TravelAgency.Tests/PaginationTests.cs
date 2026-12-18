using System.Net;
using System.Text.Json;
using TravelAgency.Api.Core;
using TravelAgency.Domain;
using TravelAgency.Domain.Images;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class PaginationTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public PaginationTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    // count cities with a name prefix of their own, so the other tests do not change the numbers
    private async Task<string> Cities(int count)
    {
        var prefix = Scenario.Unique("page");
        await _factory.WithContext(async context =>
        {
            var image = new Image(Scenario.Unique("image"), $"https://images.tests.com/{Guid.NewGuid():N}");
            context.Add(image);
            await context.SaveChangesAsync();

            for (var i = 0; i < count; i++)
                context.Add(new City($"{prefix}-{i:D3}", "CU", image.Id));
            await context.SaveChangesAsync();
        });
        return prefix;
    }

    private async Task<(HttpResponseMessage Response, JsonElement[] Items)> Get(string query)
    {
        var response = await _scenario.Client().GetAsync($"City?{query}");
        var items = response.IsSuccessStatusCode
            ? (await Scenario.Value(response)).EnumerateArray().ToArray()
            : [];
        return (response, items);
    }

    [Fact]
    public async Task Without_top_a_list_is_the_first_page()
    {
        var prefix = await Cities(TravelAgencyController.DefaultPageSize + 5);

        var (_, items) = await Get($"$filter=startswith(name, '{prefix}')");

        Assert.Equal(TravelAgencyController.DefaultPageSize, items.Length);
    }

    [Fact]
    public async Task Top_and_skip_walk_the_pages_without_repeating()
    {
        var prefix = await Cities(25);

        var pages = new List<string>();
        for (var skip = 0; skip < 25; skip += 10)
        {
            var (_, items) = await Get($"$filter=startswith(name, '{prefix}')&$top=10&$skip={skip}");
            pages.AddRange(items.Select(i => i.GetProperty("id").GetString()!));
        }

        Assert.Equal(25, pages.Count);
        Assert.Equal(25, pages.Distinct().Count());
    }

    [Fact]
    public async Task Count_gives_the_total_of_the_filter_in_a_header()
    {
        var prefix = await Cities(12);

        var (response, items) = await Get($"$filter=startswith(name, '{prefix}')&$top=5&$count=true");

        Assert.Equal(5, items.Length);
        Assert.Equal("12", response.Headers.GetValues(TravelAgencyController.TotalCountHeader).Single());
    }

    [Fact]
    public async Task A_top_over_the_maximum_is_a_bad_request()
    {
        var (response, _) = await Get($"$top={TravelAgencyController.MaxPageSize + 1}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_client_can_read_the_total()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "City?$count=true&$top=1");
        request.Headers.Add("Origin", "http://localhost:3000");

        var response = await _scenario.Client().SendAsync(request);

        Assert.Contains(TravelAgencyController.TotalCountHeader,
            response.Headers.GetValues("Access-Control-Expose-Headers").Single());
    }

    [Fact]
    public async Task Expand_nests_up_to_the_maximum_depth()
    {
        // the maximum (4 levels; the client uses up to 3) and one more
        var nested = await _scenario.Client().GetAsync(
            "Package?$top=1&$expand=hotelOffers($expand=hotel($expand=touristPlace($expand=city)))");
        var tooDeep = await _scenario.Client().GetAsync(
            "Package?$top=1&$expand=hotelOffers($expand=hotel($expand=touristPlace($expand=city($expand=image))))");

        Assert.Equal(HttpStatusCode.OK, nested.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooDeep.StatusCode);
    }

    // the packages of the ticket sale of the client: the offers of the agency still on sale, of every kind
    [Fact]
    public async Task A_filter_of_the_offers_on_sale_of_every_kind_is_accepted()
    {
        var onSale = (string o) =>
            $"{o}/all(x: x/agencyId eq {Guid.NewGuid()} and (x/startDate ge 2027-01-01T00:00:00Z or " +
            "(x/startDate eq null and (x/saleUntil eq null or x/saleUntil ge 2027-01-01T00:00:00Z))))";
        var available = (string o) => $"{o}/all(x: x/availability sub x/reserved gt 0)";
        var kinds = new[] { "hotelOffers", "flightOffers", "excursionOffers" };
        var filter = $"contains(name,'x') and {string.Join(" and ", kinds.Select(available))} and " +
                     string.Join(" and ", kinds.Select(onSale));

        var response = await _scenario.Client().GetAsync($"Package?$top=10&$filter={Uri.EscapeDataString(filter)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_filter_over_the_node_limit_is_rejected()
    {
        var filter = string.Join(" or ", Enumerable.Range(0, 200).Select(i => $"name eq 'n{i}'"));

        var response = await _scenario.Client().GetAsync($"Package?$filter={Uri.EscapeDataString(filter)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
