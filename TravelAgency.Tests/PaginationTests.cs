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

    // count cities of a country of their own, so the other tests do not change the numbers
    private async Task<string> Cities(int count)
    {
        var country = Scenario.Unique("country");
        await _factory.WithContext(async context =>
        {
            var image = new Image(Scenario.Unique("image"), $"https://images.tests.com/{Guid.NewGuid():N}");
            context.Add(image);
            await context.SaveChangesAsync();

            for (var i = 0; i < count; i++)
                context.Add(new City(Scenario.Unique("city"), country, image.Id));
            await context.SaveChangesAsync();
        });
        return country;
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
        var country = await Cities(TravelAgencyController.DefaultPageSize + 5);

        var (_, items) = await Get($"$filter=country eq '{country}'");

        Assert.Equal(TravelAgencyController.DefaultPageSize, items.Length);
    }

    [Fact]
    public async Task Top_and_skip_walk_the_pages_without_repeating()
    {
        var country = await Cities(25);

        var pages = new List<string>();
        for (var skip = 0; skip < 25; skip += 10)
        {
            var (_, items) = await Get($"$filter=country eq '{country}'&$top=10&$skip={skip}");
            pages.AddRange(items.Select(i => i.GetProperty("id").GetString()!));
        }

        Assert.Equal(25, pages.Count);
        Assert.Equal(25, pages.Distinct().Count());
    }

    [Fact]
    public async Task Count_gives_the_total_of_the_filter_in_a_header()
    {
        var country = await Cities(12);

        var (response, items) = await Get($"$filter=country eq '{country}'&$top=5&$count=true");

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
}
