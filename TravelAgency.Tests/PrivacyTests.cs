using System.Net;
using System.Net.Http.Json;
using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// No query exposes the reserves of others, the password hashes or the users behind public data.
[Collection(nameof(ApiCollection))]
public class PrivacyTests
{
    private readonly Scenario _scenario;

    public PrivacyTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    [Theory]
    [InlineData("HotelOffer?$expand=reserves")]
    [InlineData("Package?$expand=reserves")]
    [InlineData("HotelOffer?$expand=agency($expand=users)")]
    [InlineData("HotelOffer?$expand=agency")]
    [InlineData("Package?$expand=hotelOffers($expand=agency)")]
    [InlineData("HotelOffer?$expand=agency($expand=documents)")]
    [InlineData("Reaction?$expand=tourist")]
    [InlineData("Reaction?$expand=tourist($select=name,email)")]
    [InlineData("Package?$expand=hotelOffers($expand=reserves)")]
    public async Task Public_queries_cannot_reach_private_data(string query)
    {
        var response = await _scenario.Client().GetAsync(query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // the exports (#35) follow the same rules as the lists
    [Theory]
    [InlineData("UserAgency/export?$select=name,password")]
    [InlineData("HotelOffer/export?$expand=reserves")]
    [InlineData("Package/export?$expand=hotelOffers($expand=agency)")]
    public async Task Exports_cannot_reach_private_data(string query)
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).GetAsync(query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_export_of_users_never_has_their_password()
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).GetAsync("UserAgency/export");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_offer_shows_its_reserved_places_with_a_select()
    {
        await _scenario.HotelOffer(await _scenario.Agency());

        var response = await _scenario.Client().GetAsync("HotelOffer?$top=1&$select=name,availability,reserved");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var offer = (await Scenario.Value(response)).EnumerateArray().First();
        Assert.True(offer.TryGetProperty("reserved", out _));
    }

    [Fact]
    public async Task Users_never_show_their_password()
    {
        var admin = await _scenario.Agency();
        await _scenario.AgencyUser(admin, Roles.EmployeeAgency);
        var client = _scenario.Client(admin);

        var plain = await client.GetAsync("UserAgency");
        var selected = await client.GetAsync("UserAgency?$select=name,password");
        var all = await client.GetAsync("UserAgency?$expand=agency");

        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.DoesNotContain("password", await plain.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, selected.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, all.StatusCode);
    }

    [Fact]
    public async Task The_list_of_every_user_never_shows_passwords()
    {
        var client = _scenario.Client(await _scenario.AppAdmin());

        var plain = await client.GetAsync("AdminUser?$top=10");
        var selected = await client.GetAsync("AdminUser?$select=name,password");
        var filtered = await client.GetAsync("AdminUser?$filter=password eq 'x'");

        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.DoesNotContain("password", await plain.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, selected.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, filtered.StatusCode);
    }

    [Fact]
    public async Task An_agency_sees_who_reserved_with_a_select()
    {
        var admin = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(admin);
        (await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).EnsureSuccessStatusCode();

        var withSelect = await _scenario.Client(admin).GetAsync("ReserveTourist?$expand=user($select=name,email)");
        var withoutSelect = await _scenario.Client(admin).GetAsync("ReserveTourist?$expand=user");

        Assert.Equal(HttpStatusCode.OK, withSelect.StatusCode);
        Assert.DoesNotContain("password", await withSelect.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, withoutSelect.StatusCode);
    }

    [Fact]
    public async Task The_reactions_of_an_offer_are_public_without_their_tourist()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        (await _scenario.Client(tourist).PostAsJsonAsync("Reaction",
            new ReactionRequest { OfferId = offer, ReactionState = ReactionState.Like })).EnsureSuccessStatusCode();

        var response = await _scenario.Client().GetAsync($"HotelOffer/{offer}?$expand=reactions($select=reactionState,touristId)");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
