using System.Net;
using System.Net.Http.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Documents;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Receipts in PDF and tickets with a signed QR (#18): only the tourist and the agency of a reserve download
// them, and only the agency of a reserve checks its ticket.
[Collection(nameof(ApiCollection))]
public class DocumentTests
{
    private readonly Scenario _scenario;

    public DocumentTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private async Task<(Session Tourist, Session Agency, Guid Reserve)> PaidReserve(double startsInDays = 10)
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, startsInDays: startsInDays);
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer, people: 2);
        (await _scenario.PayReserve(tourist, created)).EnsureSuccessStatusCode();
        return (tourist, agency, (await Scenario.Value(created)).GetProperty("id").GetGuid());
    }

    private static async Task AssertPdf(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private async Task<string> Token(Session user, Guid reserve) =>
        (await Scenario.Value(await _scenario.Client(user).GetAsync($"ReserveTourist/{reserve}/ticket/token")))
        .GetProperty("token").GetString()!;

    private Task<HttpResponseMessage> Check(Session agency, string token, bool checkIn = false) =>
        _scenario.Client(agency).PostAsJsonAsync("tickets/check", new TicketCheckRequest { Token = token, CheckIn = checkIn });

    [Fact]
    public async Task The_tourist_and_the_agency_download_the_receipt_and_the_ticket()
    {
        var (tourist, agency, reserve) = await PaidReserve();

        await AssertPdf(await _scenario.Client(tourist).GetAsync($"ReserveTourist/{reserve}/receipt"));
        await AssertPdf(await _scenario.Client(tourist).GetAsync($"ReserveTourist/{reserve}/ticket"));
        await AssertPdf(await _scenario.Client(agency).GetAsync($"ReserveTourist/{reserve}/receipt"));
        // and in Spanish
        await AssertPdf(await _scenario.Client(tourist).GetAsync($"ReserveTourist/{reserve}/receipt?culture=es"));
    }

    [Fact]
    public async Task Nobody_else_downloads_them()
    {
        var (_, _, reserve) = await PaidReserve();

        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client(await _scenario.Tourist()).GetAsync($"ReserveTourist/{reserve}/receipt")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client(await _scenario.Agency()).GetAsync($"ReserveTourist/{reserve}/ticket")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client().GetAsync($"ReserveTourist/{reserve}/receipt")).StatusCode);
    }

    [Fact]
    public async Task A_pending_reserve_has_no_ticket()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var id = (await Scenario.Value(await _scenario.ReserveOffer(tourist, offer))).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.BadRequest, (await _scenario.Client(tourist).GetAsync($"ReserveTourist/{id}/ticket")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _scenario.Client(tourist).GetAsync($"ReserveTourist/{id}/receipt")).StatusCode);
    }

    [Fact]
    public async Task The_agency_checks_a_ticket_and_marks_it_used_once()
    {
        var (tourist, agency, reserve) = await PaidReserve();
        var token = await Token(tourist, reserve);
        var employee = await _scenario.AgencyUser(agency, Roles.EmployeeAgency);

        var check = await Scenario.Value(await Check(employee, token));
        var entered = await Scenario.Value(await Check(employee, token, checkIn: true));
        var again = await Scenario.Value(await Check(employee, token, checkIn: true));

        Assert.True(check.GetProperty("valid").GetBoolean());
        Assert.Equal(2, check.GetProperty("people").GetArrayLength());
        Assert.Equal(reserve, check.GetProperty("reserveId").GetGuid());
        Assert.True(entered.GetProperty("valid").GetBoolean());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, entered.GetProperty("checkedInAt").ValueKind);
        Assert.False(again.GetProperty("valid").GetBoolean());
        Assert.Equal(Messages.TicketAlreadyUsed, again.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task A_forged_or_changed_ticket_is_rejected()
    {
        var (tourist, agency, reserve) = await PaidReserve();
        var token = await Token(tourist, reserve);
        var other = (await PaidReserve()).Reserve;
        var changed = token.Replace(reserve.ToString("N"), other.ToString("N"));

        Assert.Equal(HttpStatusCode.BadRequest, (await Check(agency, changed)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Check(agency, "t1.not-a-ticket.x")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Check(agency, reserve.ToString())).StatusCode);
        // a valid ticket of another agency is not theirs
        Assert.Equal(HttpStatusCode.NotFound, (await Check(await _scenario.Agency(), token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Check(tourist, token)).StatusCode);
    }

    [Fact]
    public async Task A_cancelled_reserve_has_an_invalid_ticket()
    {
        var (tourist, agency, reserve) = await PaidReserve();
        var token = await Token(tourist, reserve);

        (await _scenario.Client(tourist).PostAsJsonAsync($"ReserveTourist/{reserve}/cancel", new CancelReserveRequest())).EnsureSuccessStatusCode();
        var check = await Scenario.Value(await Check(agency, token));

        Assert.False(check.GetProperty("valid").GetBoolean());
        Assert.Equal(Messages.TicketCancelled, check.GetProperty("reason").GetString());
        // its receipt shows the refund
        await AssertPdf(await _scenario.Client(tourist).GetAsync($"ReserveTourist/{reserve}/receipt"));
    }

    [Fact]
    public async Task An_agency_downloads_the_receipts_of_its_fee_and_its_settlements()
    {
        // an agency that paid a fee
        (await _scenario.Client(await _scenario.AppAdmin()).PutAsJsonAsync("Settings/agency-fee",
            new AgencyFeeRequest { Amount = 20, Currency = "USD" })).EnsureSuccessStatusCode();
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        (await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity()]
        })).EnsureSuccessStatusCode();
        var settled = await Scenario.Value(await _scenario.Client(await _scenario.AppEmployee())
            .PostAsync($"AdminAgency/{agency.AgencyId}/settlements", null));
        var id = settled[0].GetProperty("id").GetGuid();

        await AssertPdf(await _scenario.Client(agency).GetAsync($"Settlement/{id}/receipt"));
        await AssertPdf(await _scenario.Client(await _scenario.AppEmployee()).GetAsync($"Settlement/{id}/receipt"));
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client(await _scenario.Agency()).GetAsync($"Settlement/{id}/receipt")).StatusCode);
        await AssertPdf(await _scenario.Client(agency).GetAsync("Agency/me/fee/receipt"));
    }
}
