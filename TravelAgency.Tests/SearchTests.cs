using System.Net;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class SearchTests(ApiFactory factory)
{
    [Fact]
    public async Task Public_search_filters_the_same_destination_and_reports_available_capacity()
    {
        var scenario = new Scenario(factory);
        var agency = await scenario.Agency();
        var offer = await scenario.HotelOffer(agency, availability: 5, price: 75);
        var data = await factory.WithContext(db => db.HotelOffers.Where(o => o.Id == offer)
            .Select(o => new { o.Name, City = o.Hotel.TouristPlace.City.Name }).SingleAsync());
        var client = scenario.Client();
        var url = $"search?q={data.Name}&city={data.City}&country=cu&type=hotel&minPrice=75&maxPrice=75" +
                  "&people=5&sort=popularity&$count=true";
        var response = await client.GetAsync(url);
        var result = Assert.Single((await Scenario.Value(response)).EnumerateArray());
        Assert.Equal("1", response.Headers.GetValues("X-Total-Count").Single());
        Assert.Equal(offer, result.GetProperty("id").GetGuid());
        Assert.Equal(5, result.GetProperty("availablePlaces").GetInt32());
        foreach (var filter in new[] { "country=XX", "city=missing", "type=flight", "minPrice=76", "maxPrice=74",
                     "people=6", "from=2099-01-01", "to=2000-01-01", "$skip=1" })
            Assert.Empty((await Scenario.Value(await client.GetAsync($"search?q={data.Name}&{filter}"))).EnumerateArray());

        (await scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();
        Assert.Empty((await Scenario.Value(await client.GetAsync(url))).EnumerateArray());
    }

    [Fact]
    public async Task Open_offers_match_travel_dates_and_packages_require_every_member_to_be_sellable()
    {
        var scenario = new Scenario(factory);
        var agency = await scenario.Agency();
        var open = await scenario.OpenHotelOffer(agency);
        var fixedOffer = await scenario.HotelOffer(agency);
        var bundle = await scenario.Package(agency, 0, open, fixedOffer);
        var openName = await factory.WithContext(db => db.Offers.Where(x => x.Id == open).Select(x => x.Name).SingleAsync());
        var bundleName = await factory.WithContext(db => db.Packages.Where(x => x.Id == bundle).Select(x => x.Name).SingleAsync());
        var client = scenario.Client();
        Assert.Single((await Scenario.Value(await client.GetAsync(
            $"search?q={openName}&from=2099-01-01&to=2099-01-02&sort=startDate"))).EnumerateArray());
        var url = $"search?q={bundleName}&type=package";
        Assert.Single((await Scenario.Value(await client.GetAsync(url))).EnumerateArray());
        (await scenario.SetActive(agency, "HotelOffer", fixedOffer, false)).EnsureSuccessStatusCode();
        Assert.Empty((await Scenario.Value(await client.GetAsync(url))).EnumerateArray());
    }

    [Theory]
    [InlineData("people=0")]
    [InlineData("$top=101")]
    [InlineData("minPrice=5&maxPrice=1")]
    [InlineData("type=train")]
    [InlineData("sort=name")]
    [InlineData("from=2030-02-01&to=2030-01-01")]
    public async Task Invalid_filters_return_bad_request(string query)
    {
        var response = await new Scenario(factory).Client().GetAsync("search?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(string.IsNullOrEmpty((await Scenario.Value(response)).GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task Invalid_filters_are_explained_in_the_language_of_the_request()
    {
        var response = await new Scenario(factory).Client().GetAsync("search?type=train&culture=es");
        var detail = (await Scenario.Value(response)).GetProperty("detail").GetString();
        Assert.Contains("hotel, flight, excursion, package", detail);
        Assert.StartsWith("Debe ser", detail);
    }
}
