using System.Net;
using System.Net.Http.Json;
using Travel_Agency_Core;
using Travel_Agency_Logic.Request;
using Travel_Agency_Tests.Infrastructure;

namespace Travel_Agency_Tests;

[Collection(nameof(ApiCollection))]
public class PermissionTests
{
    private readonly Scenario _scenario;

    public PermissionTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task An_employee_sees_the_tickets_they_sell()
    {
        var admin = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(admin);
        var employee = await _scenario.AgencyUser(admin, Roles.EmployeeAgency);

        var sell = await _scenario.Client(employee).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(),
            UserIdentities = [Scenario.Identity()]
        });
        var list = await _scenario.Client(employee).GetAsync("ReserveTicket");

        Assert.True(sell.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Accepted, list.StatusCode);
        var id = (await Scenario.Value(sell)).GetProperty("id").GetGuid();
        Assert.Contains((await Scenario.Value(list)).EnumerateArray(), r => r.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task An_agency_cannot_reserve_tickets_of_another_agency()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var other = await _scenario.Agency();

        var response = await _scenario.Client(other).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(),
            UserIdentities = [Scenario.Identity()]
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
