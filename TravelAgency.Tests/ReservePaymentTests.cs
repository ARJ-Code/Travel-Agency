using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Online reserves paid with Stripe: pending while the tourist pays (holding the places), confirmed when
// Stripe says they are paid, expired when they are not paid in time. No card numbers anywhere.
[Collection(nameof(ApiCollection))]
public class ReservePaymentTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public ReservePaymentTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private static async Task<Guid> Id(HttpResponseMessage response) =>
        (await Scenario.Value(response)).GetProperty("id").GetGuid();

    private async Task<int> Reserved(Guid offer) =>
        await _factory.WithContext(c => c.Offers.Where(o => o.Id == offer).Select(o => o.Reserved).FirstAsync());

    private Task<int> ExpireAll(int minutes = 16) => _factory.WithContext(async _ =>
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReserveTouristService>()
            .ExpireDue(DateTimeOffset.UtcNow.AddMinutes(minutes));
    });

    [Fact]
    public async Task An_online_reserve_waits_for_its_payment_holding_its_places()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 2, price: 120);
        var tourist = await _scenario.Tourist();

        var response = await _scenario.ReserveOffer(tourist, offer, people: 2);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(ReserveStatus.PendingPayment, value.GetProperty("status").GetString());
        Assert.Equal(PaymentStatus.Pending, value.GetProperty("paymentStatus").GetString());
        Assert.Equal(240m, value.GetProperty("amount").GetDecimal());
        Assert.Equal("USD", value.GetProperty("currency").GetString());
        Assert.EndsWith("_secret_fake", value.GetProperty("clientSecret").GetString());
        Assert.True(value.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Equal(2, await Reserved(offer));
        var request = _scenario.Payments.CreatedRequests[_scenario.Payments.IdFor(await Id(response))];
        Assert.Equal(240m, request.Amount);
        Assert.Equal(PaymentPurposes.Reserve, request.Metadata["purpose"]);
        // the places are held: nobody else can take them while the tourist pays
        Assert.Equal(HttpStatusCode.BadRequest, (await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).StatusCode);
    }

    [Fact]
    public async Task A_paid_reserve_is_confirmed_once()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer);

        var confirmed = await _scenario.PayReserve(tourist, created);
        var again = await _scenario.Client(tourist).PostAsync($"ReserveTourist/{await Id(created)}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal(ReserveStatus.Confirmed, (await Scenario.Value(confirmed)).GetProperty("status").GetString());
        Assert.Equal(PaymentStatus.Completed, (await Scenario.Value(confirmed)).GetProperty("paymentStatus").GetString());
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(ReserveStatus.Confirmed, (await Scenario.Value(again)).GetProperty("status").GetString());
        var reserve = await Scenario.Value(await _scenario.Client(tourist)
            .GetAsync($"ReserveTourist/{await Id(created)}?$expand=payment"));
        Assert.Equal(ReserveStatus.Confirmed, reserve.GetProperty("status").GetString());
        Assert.Equal(PaymentStatus.Completed, reserve.GetProperty("payment").GetProperty("status").GetString());
        Assert.Equal(PaymentProviders.Stripe, reserve.GetProperty("payment").GetProperty("provider").GetString());
        Assert.True(reserve.GetProperty("payment").TryGetProperty("paidAt", out var paidAt) && paidAt.ValueKind != System.Text.Json.JsonValueKind.Null);
        Assert.False(reserve.GetProperty("payment").TryGetProperty("creditCard", out _));
    }

    [Fact]
    public async Task A_reserve_is_not_confirmed_until_it_is_paid()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer);
        var id = await Id(created);

        var unpaid = await _scenario.Client(tourist).PostAsync($"ReserveTourist/{id}/confirm", null);
        _scenario.Payments.Fail(_scenario.Payments.IdFor(id));
        var declined = await _scenario.Client(tourist).PostAsync($"ReserveTourist/{id}/confirm", null);

        Assert.Equal(HttpStatusCode.BadRequest, unpaid.StatusCode);
        Assert.Equal(Messages.PaymentNotCompleted, (await Scenario.Value(unpaid)).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, declined.StatusCode);
        Assert.Contains("declined", (await Scenario.Value(declined)).GetProperty("detail").GetString());
        var status = await _factory.WithContext(c => c.ReserveTourists.Where(r => r.Id == id).Select(r => r.Status).FirstAsync());
        Assert.Equal(ReserveStatus.PendingPayment, status);
    }

    [Fact]
    public async Task A_tourist_resumes_the_payment_of_a_pending_reserve()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer);
        var id = await Id(created);

        var payment = await _scenario.Client(tourist).GetAsync($"ReserveTourist/{id}/payment");
        var other = await _scenario.Client(await _scenario.Tourist()).GetAsync($"ReserveTourist/{id}/payment");

        Assert.Equal(HttpStatusCode.OK, payment.StatusCode);
        Assert.Equal((await Scenario.Value(created)).GetProperty("clientSecret").GetString(),
            (await Scenario.Value(payment)).GetProperty("clientSecret").GetString());
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        await _scenario.PayReserve(tourist, created);
        Assert.Equal(HttpStatusCode.Conflict, (await _scenario.Client(tourist).GetAsync($"ReserveTourist/{id}/payment")).StatusCode);
    }

    [Fact]
    public async Task Another_tourist_cannot_confirm_a_reserve()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var created = await _scenario.ReserveOffer(await _scenario.Tourist(), offer);

        var response = await _scenario.Client(await _scenario.Tourist())
            .PostAsync($"ReserveTourist/{await Id(created)}/confirm", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_webhook_confirms_a_paid_reserve_the_client_never_confirmed()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var id = await Id(await _scenario.ReserveOffer(tourist, offer));
        var paymentId = _scenario.Payments.IdFor(id);
        _scenario.Payments.Succeed(paymentId);

        var response = await _scenario.StripeEvent(
            Scenario.PaymentIntentEvent("payment_intent.succeeded", paymentId, PaymentPurposes.Reserve, id));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var status = await _factory.WithContext(c => c.ReserveTourists.Where(r => r.Id == id).Select(r => r.Status).FirstAsync());
        Assert.Equal(ReserveStatus.Confirmed, status);
        var confirm = await _scenario.Client(tourist).PostAsync($"ReserveTourist/{id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
    }

    [Fact]
    public async Task An_unpaid_reserve_expires_and_releases_its_places()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);
        var tourist = await _scenario.Tourist();
        var id = await Id(await _scenario.ReserveOffer(tourist, offer));

        // not yet: its time has not run out
        await ExpireAll(minutes: 0);
        Assert.Equal(1, await Reserved(offer));

        await ExpireAll();

        var status = await _factory.WithContext(c => c.ReserveTourists.Where(r => r.Id == id).Select(r => r.Status).FirstAsync());
        Assert.Equal(ReserveStatus.Expired, status);
        Assert.Equal(0, await Reserved(offer));
        Assert.Equal(Logic.Core.GatewayPaymentStatus.Canceled, _scenario.Payments.Payment(_scenario.Payments.IdFor(id)).Status);
        var confirm = await _scenario.Client(tourist).PostAsync($"ReserveTourist/{id}/confirm", null);
        Assert.Equal(Messages.ReserveExpired, (await Scenario.Value(confirm)).GetProperty("detail").GetString());
        // the places are free again
        Assert.Equal(HttpStatusCode.Created, (await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).StatusCode);
    }

    [Fact]
    public async Task A_reserve_paid_before_its_expiry_is_confirmed_instead()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);
        var id = await Id(await _scenario.ReserveOffer(await _scenario.Tourist(), offer));
        _scenario.Payments.Succeed(_scenario.Payments.IdFor(id));

        await ExpireAll();

        var status = await _factory.WithContext(c => c.ReserveTourists.Where(r => r.Id == id).Select(r => r.Status).FirstAsync());
        Assert.Equal(ReserveStatus.Confirmed, status);
        Assert.Equal(1, await Reserved(offer));
    }

    [Fact]
    public async Task Without_Stripe_no_reserve_is_created_and_no_place_is_held()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);
        _scenario.Payments.Unavailable = true;
        try
        {
            var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        finally
        {
            _scenario.Payments.Unavailable = false;
        }

        Assert.Equal(0, await Reserved(offer));
    }

    [Fact]
    public async Task A_counter_sale_is_confirmed_and_paid_at_once()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity()]
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(ReserveStatus.Confirmed, value.GetProperty("status").GetString());
        Assert.Equal(PaymentStatus.Completed, value.GetProperty("paymentStatus").GetString());
        var reserve = await Scenario.Value(await _scenario.Client(agency)
            .GetAsync($"ReserveTicket/{value.GetProperty("id").GetGuid()}?$expand=payment"));
        Assert.Equal(PaymentProviders.Counter, reserve.GetProperty("payment").GetProperty("provider").GetString());
    }
}
