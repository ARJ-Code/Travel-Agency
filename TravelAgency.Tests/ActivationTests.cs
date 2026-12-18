using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Catalog, offers and packages are switched off instead of deleted: the inactive ones are hidden from
// the public and cannot be reserved, but their managers still see them.
[Collection(nameof(ApiCollection))]
public class ActivationTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public ActivationTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private Task<Guid> HotelOf(Guid offer) => _factory.WithContext(context =>
        context.HotelOffers.Where(o => o.Id == offer).Select(o => o.HotelId).SingleAsync());

    private Task<Guid> PackageOf(Guid offer) => _factory.WithContext(context =>
        context.Packages.Where(p => p.SingleOfferId == offer).Select(p => p.Id).SingleAsync());

    [Fact]
    public async Task An_inactive_offer_is_seen_only_by_its_managers()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var package = await PackageOf(offer);

        var deactivate = await _scenario.SetActive(agency, "HotelOffer", offer, false);

        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client().GetAsync($"HotelOffer/{offer}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _scenario.Client(await _scenario.Tourist()).GetAsync($"HotelOffer/{offer}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _scenario.Client(await _scenario.Agency()).GetAsync($"HotelOffer/{offer}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client().GetAsync($"Package/{package}")).StatusCode);

        var own = await _scenario.Client(agency).GetAsync($"HotelOffer/{offer}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.False((await Scenario.Value(own)).GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(agency).GetAsync($"Package/{package}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await _scenario.Client(await _scenario.AppAdmin()).GetAsync($"HotelOffer/{offer}")).StatusCode);
    }

    [Fact]
    public async Task An_offer_activated_again_is_public_and_sold()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        (await _scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();

        var activate = await _scenario.SetActive(agency, "HotelOffer", offer, true);

        Assert.Equal(HttpStatusCode.NoContent, activate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client().GetAsync($"HotelOffer/{offer}")).StatusCode);
        Assert.True((await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task An_inactive_offer_cannot_be_reserved()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        (await _scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();

        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The offer is not available", (await Scenario.Value(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_package_with_an_inactive_offer_is_hidden_and_cannot_be_reserved()
    {
        var agency = await _scenario.Agency();
        var first = await _scenario.HotelOffer(agency);
        var second = await _scenario.HotelOffer(agency);
        var package = await _scenario.Package(agency, 0, first, second);
        (await _scenario.SetActive(agency, "HotelOffer", second, false)).EnsureSuccessStatusCode();

        var read = await _scenario.Client().GetAsync($"Package/{package}");
        var reserve = await _scenario.ReservePackage(await _scenario.Tourist(), package);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reserve.StatusCode);
        Assert.Equal("The package is not available", (await Scenario.Value(reserve)).GetProperty("detail").GetString());
        // the other offer is still sold by itself
        Assert.True((await _scenario.ReserveOffer(await _scenario.Tourist(), first)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task An_inactive_package_cannot_be_reserved_until_it_is_activated()
    {
        var agency = await _scenario.Agency();
        var package = await _scenario.Package(agency, 0, await _scenario.HotelOffer(agency));
        var tourist = await _scenario.Tourist();

        (await _scenario.SetActive(agency, "Package", package, false)).EnsureSuccessStatusCode();
        var inactive = await _scenario.ReservePackage(tourist, package);
        (await _scenario.SetActive(agency, "Package", package, true)).EnsureSuccessStatusCode();
        var active = await _scenario.ReservePackage(tourist, package);

        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.True(active.IsSuccessStatusCode);
    }

    [Fact]
    public async Task An_offer_of_an_inactive_hotel_is_hidden_and_cannot_be_reserved()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var hotel = await HotelOf(offer);

        var deactivate = await _scenario.SetActive(await _scenario.AppEmployee(), "Hotel", hotel, false);

        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client().GetAsync($"Hotel/{hotel}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client().GetAsync($"HotelOffer/{offer}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await _scenario.Client(await _scenario.AppAdmin()).GetAsync($"Hotel/{hotel}")).StatusCode);
    }

    [Fact]
    public async Task The_users_of_the_app_filter_the_catalog_by_state()
    {
        var hotel = await HotelOf(await _scenario.HotelOffer(await _scenario.Agency()));
        var admin = await _scenario.AppAdmin();
        (await _scenario.SetActive(admin, "Hotel", hotel, false)).EnsureSuccessStatusCode();

        var inactive = await _scenario.Client(admin).GetAsync($"Hotel?$filter=isActive eq false and id eq {hotel}");
        var active = await _scenario.Client(admin).GetAsync($"Hotel?$filter=isActive eq true and id eq {hotel}");

        Assert.Single((await Scenario.Value(inactive)).EnumerateArray());
        Assert.Empty((await Scenario.Value(active)).EnumerateArray());
    }

    [Theory]
    [InlineData("City")]
    [InlineData("TouristPlace")]
    [InlineData("Hotel")]
    public async Task Only_the_users_of_the_app_activate_the_catalog(string resource)
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var id = await _factory.WithContext(context => context.HotelOffers.Where(o => o.Id == offer)
            .Select(o => resource == "City" ? o.Hotel.TouristPlace.CityId
                : resource == "TouristPlace" ? o.Hotel.TouristPlaceId : o.HotelId).SingleAsync());

        var agency = await _scenario.SetActive(await _scenario.Agency(), resource, id, false);
        var tourist = await _scenario.SetActive(await _scenario.Tourist(), resource, id, false);
        var anonymous = await _scenario.SetActive(null, resource, id, false);
        var employee = await _scenario.SetActive(await _scenario.AppEmployee(), resource, id, false);

        Assert.Equal(HttpStatusCode.Forbidden, agency.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, tourist.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, employee.StatusCode);
    }

    [Fact]
    public async Task Only_the_admins_and_managers_of_the_agency_activate_its_offers_and_packages()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var package = await _scenario.Package(agency, 0, offer);
        var manager = await _scenario.AgencyUser(agency, Roles.ManagerAgency);
        var employee = await _scenario.AgencyUser(agency, Roles.EmployeeAgency);
        var other = await _scenario.Agency();

        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.SetActive(other, "HotelOffer", offer, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.SetActive(other, "Package", package, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.SetActive(employee, "HotelOffer", offer, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.SetActive(await _scenario.Tourist(), "Package", package, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.SetActive(await _scenario.AppAdmin(), "HotelOffer", offer, false)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await _scenario.SetActive(manager, "HotelOffer", offer, false)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _scenario.SetActive(manager, "Package", package, false)).StatusCode);
    }

    [Fact]
    public async Task The_package_of_a_single_offer_follows_its_offer()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.SetActive(agency, "Package", await PackageOf(offer), false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_activation_needs_the_state()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(agency).PatchAsJsonAsync($"HotelOffer/{offer}/activation", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("isActive", out _));
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client().GetAsync($"HotelOffer/{offer}")).StatusCode);
    }

    [Fact]
    public async Task Deactivating_an_offer_keeps_its_reserves()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var reserve = await Scenario.Value(await _scenario.ReserveOffer(await _scenario.Tourist(), offer, people: 2));

        (await _scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();

        var list = await _scenario.Client(agency).GetAsync("ReserveTourist");
        Assert.Contains((await Scenario.Value(list)).EnumerateArray(),
            r => r.GetProperty("id").GetGuid() == reserve.GetProperty("id").GetGuid());
        Assert.Equal(2, await _factory.WithContext(context =>
            context.Offers.Where(o => o.Id == offer).Select(o => o.Reserved).SingleAsync()));
    }
}
