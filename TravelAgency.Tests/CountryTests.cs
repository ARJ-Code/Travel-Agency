using System.Net;
using System.Net.Http.Json;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The countries of ISO 3166-1 are a fixed catalog: cities and agencies have a country and people a
// nationality by its code, and any other text is rejected.
[Collection(nameof(ApiCollection))]
public class CountryTests
{
    private readonly Scenario _scenario;

    public CountryTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task Every_country_is_read_in_one_page_with_its_names()
    {
        var response = await _scenario.Client().GetAsync("Country?$orderby=nameEs");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var countries = (await Scenario.Value(response)).EnumerateArray().ToArray();
        Assert.Equal(249, countries.Length);
        var mexico = countries.Single(c => c.GetProperty("code").GetString() == "MX");
        Assert.Equal("Mexico", mexico.GetProperty("nameEn").GetString());
        Assert.Equal("México", mexico.GetProperty("nameEs").GetString());
        Assert.Equal("MXN", mexico.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task The_client_reads_every_country_with_top()
    {
        var response = await _scenario.Client().GetAsync("Country?$select=code&$top=300");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(249, (await Scenario.Value(response)).GetArrayLength());
    }

    [Fact]
    public async Task A_country_is_read_by_its_code()
    {
        var found = await _scenario.Client().GetAsync("Country/cu");
        var unknown = await _scenario.Client().GetAsync("Country/XX");

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Equal("CUB", (await Scenario.Value(found)).GetProperty("code3").GetString());
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Theory]
    [InlineData("Cuba")]
    [InlineData("cu")]
    [InlineData("XX")]
    [InlineData("")]
    public async Task A_nationality_that_is_not_a_country_code_is_rejected(string nationality)
    {
        var identity = Scenario.Identity();
        identity.NationalityCode = nationality;

        var response = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = $"{Scenario.Unique("tourist")}@tests.com", Password = "password", Name = "Tourist",
            UserIdentity = identity
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Scenario.Value(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("userIdentity.nationalityCode", out _));
    }

    [Fact]
    public async Task An_agency_registers_with_a_country_of_the_catalog()
    {
        var unknown = Scenario.AgencyRequest();
        unknown.CountryCode = "Spain";

        var rejected = await _scenario.Client().PostAsJsonAsync("auth/register/agency", unknown);
        var admin = await _scenario.RegisteredAgency();
        var profile = await Scenario.Value(await _scenario.Client(admin).GetAsync("Agency/me"));

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("CU", profile.GetProperty("countryCode").GetString());
    }

    [Fact]
    public async Task A_city_has_a_country_that_can_be_expanded()
    {
        var client = _scenario.Client(await _scenario.AppAdmin());
        var image = await _scenario.Image();
        var name = Scenario.Unique("city");

        var unknown = await client.PostAsJsonAsync("City",
            new CityRequest { Name = name, CountryCode = "Mexico", ImageId = image });
        var created = await client.PostAsJsonAsync("City",
            new CityRequest { Name = name, CountryCode = "MX", ImageId = image });
        var repeated = await client.PostAsJsonAsync("City",
            new CityRequest { Name = name, CountryCode = "MX", ImageId = image });
        var otherCountry = await client.PostAsJsonAsync("City",
            new CityRequest { Name = name, CountryCode = "ES", ImageId = image });

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherCountry.StatusCode);
        var id = (await Scenario.Value(created)).GetProperty("id").GetGuid();
        var city = await Scenario.Value(await _scenario.Client().GetAsync($"City/{id}?$expand=country"));
        Assert.Equal("MX", city.GetProperty("countryCode").GetString());
        Assert.Equal("México", city.GetProperty("country").GetProperty("nameEs").GetString());
    }
}
