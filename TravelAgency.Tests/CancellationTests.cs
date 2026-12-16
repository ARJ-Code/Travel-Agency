using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Cancellations: the tourist gets what the policy stored with the reserve says, the agency gives back what
// it decides; the places return to the offers at once and the payment is refunded once.
[Collection(nameof(ApiCollection))]
public class CancellationTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public CancellationTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private async Task<int> Reserved(Guid offer) =>
        await _factory.WithContext(c => c.Offers.Where(o => o.Id == offer).Select(o => o.Reserved).FirstAsync());

    // a confirmed online reserve of an offer of 100 that starts in startsInDays
    private async Task<(Session Tourist, Session Agency, Guid Offer, Guid Reserve)> PaidReserve(double startsInDays = 10,
        Session? agency = null)
    {
        agency ??= await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, availability: 1, price: 100, startsInDays: startsInDays);
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer);
        (await _scenario.PayReserve(tourist, created)).EnsureSuccessStatusCode();
        return (tourist, agency, offer, (await Scenario.Value(created)).GetProperty("id").GetGuid());
    }

    private Task<HttpResponseMessage> Cancel(Session user, Guid reserve, decimal? amount = null, string kind = "ReserveTourist") =>
        _scenario.Client(user).PostAsJsonAsync($"{kind}/{reserve}/cancel", new CancelReserveRequest { Amount = amount });

    [Theory]
    [InlineData(10, 100)]
    [InlineData(5, 50)]
    [InlineData(1, 0)]
    public async Task The_tourist_gets_back_what_the_default_policy_says(double startsInDays, decimal refund)
    {
        var (tourist, _, offer, reserve) = await PaidReserve(startsInDays);

        var preview = await Scenario.Value(await _scenario.Client(tourist).GetAsync($"ReserveTourist/{reserve}/cancellation"));
        var response = await Cancel(tourist, reserve);

        Assert.True(preview.GetProperty("canCancel").GetBoolean());
        Assert.Equal(refund, preview.GetProperty("refundAmount").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(ReserveStatus.Cancelled, value.GetProperty("status").GetString());
        Assert.Equal(refund, value.GetProperty("refundAmount").GetDecimal());
        Assert.Equal(refund switch { 100 => PaymentStatus.Refunded, 0 => PaymentStatus.Completed, _ => PaymentStatus.PartiallyRefunded },
            value.GetProperty("paymentStatus").GetString());
        Assert.Equal(0, await Reserved(offer));
        if (refund > 0)
            Assert.Contains(_scenario.Payments.Refunds, r => r.PaymentId == _scenario.Payments.IdFor(reserve));
    }

    [Fact]
    public async Task The_policy_stored_with_the_reserve_applies_even_if_the_agency_changes_it()
    {
        var agency = await _scenario.Agency();
        var own = await _scenario.Client(agency).PutAsJsonAsync("Agency/me/cancellation-policy", new CancellationPolicyRequest
        {
            Tiers = [new CancellationTier { DaysBefore = 3, RefundPercent = 80 }]
        });
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        var (tourist, _, _, reserve) = await PaidReserve(5, agency);
        await _scenario.Client(agency).PutAsJsonAsync("Agency/me/cancellation-policy", new CancellationPolicyRequest
        {
            Tiers = [new CancellationTier { DaysBefore = 3, RefundPercent = 10 }]
        });

        var response = await Scenario.Value(await Cancel(tourist, reserve));

        Assert.Equal(80m, response.GetProperty("refundAmount").GetDecimal());
        var publicProfile = await Scenario.Value(await _scenario.Client().GetAsync($"Agency/{agency.AgencyId}"));
        Assert.Equal(10m, publicProfile.GetProperty("cancellationPolicy")[0].GetProperty("refundPercent").GetDecimal());
    }

    [Fact]
    public async Task Cancelling_twice_refunds_once()
    {
        var (tourist, _, _, reserve) = await PaidReserve();

        var first = await Cancel(tourist, reserve);
        var second = await Cancel(tourist, reserve);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Single(_scenario.Payments.Refunds, r => r.PaymentId == _scenario.Payments.IdFor(reserve));
    }

    [Fact]
    public async Task The_agency_chooses_the_refund_up_to_the_price()
    {
        var (_, agency, offer, reserve) = await PaidReserve(1);

        var tooMuch = await Cancel(agency, reserve, 150);
        var response = await Cancel(agency, reserve, 30);

        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(30m, (await Scenario.Value(response)).GetProperty("refundAmount").GetDecimal());
        Assert.Contains(_scenario.Payments.Refunds, r => r.PaymentId == _scenario.Payments.IdFor(reserve) && r.Amount == 30);
        Assert.Equal(0, await Reserved(offer));
    }

    [Fact]
    public async Task Only_the_tourist_and_the_managers_of_its_agency_cancel()
    {
        var (_, agency, _, reserve) = await PaidReserve();
        var employee = await _scenario.AgencyUser(agency, Roles.EmployeeAgency);

        Assert.Equal(HttpStatusCode.NotFound, (await Cancel(await _scenario.Tourist(), reserve)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Cancel(await _scenario.Agency(), reserve)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Cancel(employee, reserve)).StatusCode);
    }

    [Fact]
    public async Task A_pending_reserve_is_cancelled_without_refund_and_releases_its_places()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);
        var tourist = await _scenario.Tourist();
        var id = (await Scenario.Value(await _scenario.ReserveOffer(tourist, offer))).GetProperty("id").GetGuid();

        var response = await Cancel(tourist, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PaymentStatus.Cancelled, (await Scenario.Value(response)).GetProperty("paymentStatus").GetString());
        Assert.Equal(Logic.Core.GatewayPaymentStatus.Canceled, _scenario.Payments.Payment(_scenario.Payments.IdFor(id)).Status);
        Assert.Equal(0, await Reserved(offer));
    }

    [Fact]
    public async Task A_started_trip_cannot_be_cancelled()
    {
        var (tourist, agency, _, reserve) = await PaidReserve();
        await _factory.WithContext(async c =>
        {
            var r = await c.Reserves.FindAsync(reserve);
            r!.StartsAt = DateTimeOffset.UtcNow.AddHours(-1);
            await c.SaveChangesAsync();
        });

        var response = await Cancel(tourist, reserve);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(Messages.ReserveAlreadyStarted, (await Scenario.Value(response)).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Cancel(agency, reserve)).StatusCode);
    }

    [Fact]
    public async Task The_agency_cancels_a_counter_sale_recording_the_refund()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, availability: 2, price: 50);
        var created = await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity(), Scenario.Identity()]
        });
        var id = (await Scenario.Value(created)).GetProperty("id").GetGuid();
        var refunds = _scenario.Payments.Refunds.Count;

        var response = await Cancel(agency, id, kind: "ReserveTicket");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(100m, (await Scenario.Value(response)).GetProperty("refundAmount").GetDecimal());
        Assert.Equal(refunds, _scenario.Payments.Refunds.Count);
        Assert.Equal(0, await Reserved(offer));
    }

    [Fact]
    public async Task A_policy_needs_valid_steps_and_the_default_is_public()
    {
        var agency = await _scenario.Agency();

        var invalid = await _scenario.Client(agency).PutAsJsonAsync("Agency/me/cancellation-policy", new CancellationPolicyRequest
        {
            Tiers = [new CancellationTier { DaysBefore = 3, RefundPercent = 120 }, new CancellationTier { DaysBefore = 3, RefundPercent = 10 }]
        });
        var defaults = await Scenario.Value(await _scenario.Client().GetAsync("Settings/cancellation-policy"));

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(7, defaults[0].GetProperty("daysBefore").GetInt32());
        Assert.Equal(100m, defaults[0].GetProperty("refundPercent").GetDecimal());
    }
}
