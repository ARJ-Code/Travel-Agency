using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The administrative actions leave an entry in the audit log (/AdminAudit): the users of the app read
// all of them, an agency the ones about itself.
[Collection(nameof(ApiCollection))]
public class AuditTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public AuditTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private async Task<JsonElement[]> Entries(Session session, Guid target)
    {
        var response = await _scenario.Client(session)
            .GetAsync($"AdminAudit?$filter=targetId eq {target}&$orderby=createdAt");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Scenario.Value(response)).EnumerateArray().ToArray();
    }

    [Fact]
    public async Task Deactivating_an_offer_records_who_did_it()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        (await _scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();

        var entry = Assert.Single(await Entries(await _scenario.AppEmployee(), offer));
        Assert.Equal("HotelOfferDeactivated", entry.GetProperty("action").GetString());
        Assert.Equal("HotelOffer", entry.GetProperty("targetType").GetString());
        Assert.Equal(agency.Id, entry.GetProperty("userId").GetGuid());
        Assert.Equal(Roles.AdminAgency, entry.GetProperty("userRole").GetString());
        Assert.Equal(agency.AgencyId, entry.GetProperty("agencyId").GetGuid());
        var data = JsonDocument.Parse(entry.GetProperty("data").GetString()!).RootElement;
        Assert.True(data.GetProperty("before").GetProperty("isActive").GetBoolean());
        Assert.False(data.GetProperty("after").GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task An_agency_sees_only_the_entries_about_itself()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var package = await _scenario.Package(agency, 0, offer);
        (await _scenario.SetActive(agency, "Package", package, false)).EnsureSuccessStatusCode();

        Assert.Single(await Entries(agency, package));
        Assert.Single(await Entries(await _scenario.AgencyUser(agency, Roles.ManagerAgency), package));
        Assert.Empty(await Entries(await _scenario.Agency(), package));
    }

    [Fact]
    public async Task The_catalog_entries_are_only_for_the_users_of_the_app()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var hotel = await _factory.WithContext(context =>
            context.HotelOffers.Where(o => o.Id == offer).Select(o => o.HotelId).SingleAsync());
        var employee = await _scenario.AppEmployee();

        (await _scenario.SetActive(employee, "Hotel", hotel, false)).EnsureSuccessStatusCode();
        (await _scenario.SetActive(employee, "Hotel", hotel, true)).EnsureSuccessStatusCode();

        var entries = await Entries(await _scenario.AppAdmin(), hotel);
        Assert.Equal(["HotelDeactivated", "HotelActivated"], entries.Select(e => e.GetProperty("action").GetString()));
        Assert.All(entries, e => Assert.Equal(Roles.EmployeeApp, e.GetProperty("userRole").GetString()));
        Assert.Empty(await Entries(agency, hotel));
    }

    [Fact]
    public async Task An_activation_that_changes_nothing_is_not_recorded()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        (await _scenario.SetActive(agency, "HotelOffer", offer, true)).EnsureSuccessStatusCode();
        (await _scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();
        (await _scenario.SetActive(agency, "HotelOffer", offer, false)).EnsureSuccessStatusCode();

        Assert.Single(await Entries(agency, offer));
    }

    [Fact]
    public async Task Tourists_and_agency_employees_cannot_read_the_log()
    {
        var agency = await _scenario.Agency();

        var tourist = await _scenario.Client(await _scenario.Tourist()).GetAsync("AdminAudit");
        var employee = await _scenario.Client(await _scenario.AgencyUser(agency, Roles.EmployeeAgency))
            .GetAsync("AdminAudit");
        var anonymous = await _scenario.Client().GetAsync("AdminAudit");

        Assert.Equal(HttpStatusCode.Forbidden, tourist.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, employee.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
