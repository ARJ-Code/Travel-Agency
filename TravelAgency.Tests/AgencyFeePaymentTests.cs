using System.Net;
using System.Net.Http.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// An approved agency pays its registration fee with Stripe before it can sell; the fee is the one of the
// moment it registered, and an agency without a fee works as soon as it is approved.
[Collection(nameof(ApiCollection))]
public class AgencyFeePaymentTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public AgencyFeePaymentTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private async Task SetFee(decimal amount, string currency = "USD") =>
        (await _scenario.Client(await _scenario.AppAdmin()).PutAsJsonAsync("Settings/agency-fee",
            new AgencyFeeRequest { Amount = amount, Currency = currency })).EnsureSuccessStatusCode();

    // an agency registered with this fee, approved but not paid yet
    private async Task<Session> ApprovedAgency(decimal fee, string currency = "USD")
    {
        await SetFee(fee, currency);
        var request = Scenario.AgencyRequest();
        var agencyId = await _scenario.PendingAgency(request);
        (await _scenario.Client(await _scenario.AppAdmin()).PostAsync($"AdminAgency/{agencyId}/approve", null))
            .EnsureSuccessStatusCode();
        return await _scenario.Login(request.Email, request.Password) with { AgencyId = agencyId };
    }

    private Task<HttpResponseMessage> CreateOffer(Session agency) =>
        _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new
        {
            name = Scenario.Unique("offer"), description = "offer", availability = 5, price = 10,
            startDate = Scenario.InDays(10), endDate = Scenario.InDays(12), hotelId = Guid.Empty, facilities = Array.Empty<Guid>(),
            imageId = Guid.Empty
        });

    [Fact]
    public async Task An_approved_agency_cannot_sell_until_it_pays_its_fee()
    {
        var agency = await ApprovedAgency(80m, "EUR");

        var profile = await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me"));
        Assert.True(profile.GetProperty("feePending").GetBoolean());
        var blocked = await CreateOffer(agency);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal(Messages.AgencyFeePending, (await Scenario.Value(blocked)).GetProperty("detail").GetString());

        var payment = await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null);
        Assert.Equal(HttpStatusCode.OK, payment.StatusCode);
        var value = await Scenario.Value(payment);
        Assert.Equal(80m, value.GetProperty("amount").GetDecimal());
        Assert.Equal("EUR", value.GetProperty("currency").GetString());
        Assert.False(string.IsNullOrEmpty(value.GetProperty("clientSecret").GetString()));

        var unpaid = await _scenario.Client(agency).PostAsync("Agency/me/fee/confirm", null);
        Assert.Equal(HttpStatusCode.BadRequest, unpaid.StatusCode);

        _scenario.Payments.Succeed(_scenario.Payments.IdFor(await _scenario.FeePaymentId(agency.AgencyId!.Value)));
        var confirmed = await _scenario.Client(agency).PostAsync("Agency/me/fee/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.False((await Scenario.Value(confirmed)).GetProperty("feePending").GetBoolean());

        // it works at once
        var offer = await CreateOffer(agency);
        Assert.NotEqual(HttpStatusCode.Forbidden, offer.StatusCode);
        var again = await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task The_login_tells_the_agency_its_fee_is_pending()
    {
        await SetFee(60m);
        var request = Scenario.AgencyRequest();
        var agencyId = await _scenario.PendingAgency(request);
        await _scenario.Client(await _scenario.AppAdmin()).PostAsync($"AdminAgency/{agencyId}/approve", null);

        var login = await Scenario.Value(await _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = request.Email, Password = request.Password }));

        Assert.Equal(AgencyStatus.Approved, login.GetProperty("agencyStatus").GetString());
        Assert.True(login.GetProperty("feePending").GetBoolean());
        Assert.Equal(60m, login.GetProperty("registrationFee").GetDecimal());
    }

    [Fact]
    public async Task The_fee_charged_is_the_one_of_the_registration()
    {
        var agency = await ApprovedAgency(120m);
        await SetFee(5m);

        var payment = await Scenario.Value(await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null));

        Assert.Equal(120m, payment.GetProperty("amount").GetDecimal());
        var request = _scenario.Payments.CreatedRequests[_scenario.Payments.IdFor(await _scenario.FeePaymentId(agency.AgencyId!.Value))];
        Assert.Equal(120m, request.Amount);
        Assert.Equal(PaymentPurposes.AgencyFee, request.Metadata["purpose"]);
    }

    [Fact]
    public async Task Asking_again_reuses_the_pending_payment()
    {
        var agency = await ApprovedAgency(30m);

        var first = await Scenario.Value(await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null));
        var second = await Scenario.Value(await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null));

        Assert.Equal(first.GetProperty("clientSecret").GetString(), second.GetProperty("clientSecret").GetString());
    }

    [Fact]
    public async Task The_webhook_activates_an_agency_whose_confirmation_was_lost()
    {
        var agency = await ApprovedAgency(40m);
        await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null);
        var feePaymentId = await _scenario.FeePaymentId(agency.AgencyId!.Value);
        var paymentId = _scenario.Payments.IdFor(feePaymentId);
        _scenario.Payments.Succeed(paymentId);

        var response = await _scenario.StripeEvent(
            Scenario.PaymentIntentEvent("payment_intent.succeeded", paymentId, PaymentPurposes.AgencyFee, feePaymentId));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var profile = await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me"));
        Assert.False(profile.GetProperty("feePending").GetBoolean());
        Assert.NotEqual(HttpStatusCode.Forbidden, (await CreateOffer(agency)).StatusCode);
    }

    [Fact]
    public async Task An_agency_without_a_fee_works_once_approved()
    {
        var agency = await ApprovedAgency(0m);

        var profile = await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me"));

        Assert.False(profile.GetProperty("feePending").GetBoolean());
        Assert.NotEqual(HttpStatusCode.Forbidden, (await CreateOffer(agency)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _scenario.Client(agency).PostAsync("Agency/me/fee/payment", null)).StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_of_the_agency_pays_and_a_pending_agency_cannot()
    {
        var manager = await _scenario.AgencyUser(await _scenario.Agency(), Roles.ManagerAgency);
        var pending = await _scenario.RegisteredAgency();

        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(manager).PostAsync("Agency/me/fee/payment", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _scenario.Client(pending).PostAsync("Agency/me/fee/payment", null)).StatusCode);
    }
}
