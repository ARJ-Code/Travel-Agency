using System.Net;
using System.Net.Http.Json;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The registration fee of agencies: public, changed only by the admin of the app, with its history; an
// agency keeps the fee of the moment it registered.
[Collection(nameof(ApiCollection))]
public class AgencyFeeTests
{
    private readonly Scenario _scenario;

    public AgencyFeeTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private async Task<HttpResponseMessage> SetFee(Session? session, decimal amount, string currency = "USD") =>
        await _scenario.Client(session).PutAsJsonAsync("Settings/agency-fee",
            new AgencyFeeRequest { Amount = amount, Currency = currency });

    [Fact]
    public async Task Anyone_reads_the_current_fee()
    {
        var response = await _scenario.Client().GetAsync("Settings/agency-fee");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.True(value.GetProperty("amount").GetDecimal() >= 0);
        Assert.Equal(3, value.GetProperty("currency").GetString()!.Length);
    }

    [Fact]
    public async Task The_admin_of_the_app_changes_the_fee_and_agencies_keep_theirs()
    {
        var admin = await _scenario.AppAdmin();
        Assert.Equal(HttpStatusCode.OK, (await SetFee(admin, 150.50m, "EUR")).StatusCode);
        var before = await _scenario.PendingAgency();

        var response = await SetFee(admin, 99m);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var current = await Scenario.Value(await _scenario.Client().GetAsync("Settings/agency-fee"));
        Assert.Equal(99m, current.GetProperty("amount").GetDecimal());
        Assert.Equal("USD", current.GetProperty("currency").GetString());
        var agency = await Scenario.Value(await _scenario.Client(admin).GetAsync($"AdminAgency/{before}"));
        Assert.Equal(150.50m, agency.GetProperty("registrationFee").GetDecimal());
        Assert.Equal("EUR", agency.GetProperty("currency").GetString());
        var history = await Scenario.Value(await _scenario.Client(admin)
            .GetAsync("Settings/agency-fee/history?$orderby=from desc&$top=2"));
        Assert.Equal(99m, history[0].GetProperty("amount").GetDecimal());
        Assert.Equal(150.50m, history[1].GetProperty("amount").GetDecimal());
        var audit = await Scenario.Value(await _scenario.Client(admin)
            .GetAsync("AdminAudit?$filter=action eq 'AgencyFeeChanged'&$orderby=createdAt desc&$top=1"));
        Assert.Contains("99", audit[0].GetProperty("data").GetString());
    }

    [Fact]
    public async Task Only_the_admin_of_the_app_changes_the_fee()
    {
        var employee = await _scenario.AppEmployee();

        Assert.Equal(HttpStatusCode.Forbidden, (await SetFee(employee, 10)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetFee(await _scenario.Agency(), 10)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SetFee(null, 10)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(employee).GetAsync("Settings/agency-fee/history")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(await _scenario.Tourist()).GetAsync("Settings/agency-fee/history")).StatusCode);
    }

    [Theory]
    [InlineData(-1, "USD")]
    [InlineData(10.123, "USD")]
    [InlineData(10, "usd")]
    [InlineData(10, "DOLLAR")]
    public async Task The_fee_is_validated(decimal amount, string currency)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SetFee(await _scenario.AppAdmin(), amount, currency)).StatusCode);
    }
}
