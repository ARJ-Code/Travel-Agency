using System.Net;
using System.Net.Http.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Tourists save the payment method of a reserve in Stripe and pay the next ones with it; only its label
// is kept, and only its owner sees and uses it.
[Collection(nameof(ApiCollection))]
public class PaymentMethodTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public PaymentMethodTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private Task<HttpResponseMessage> Reserve(Session tourist, Guid offer, Guid? methodId = null, bool save = false) =>
        _scenario.Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentities = [Scenario.Identity()], PaymentMethodId = methodId,
            SavePaymentMethod = save
        });

    // a tourist with a method saved from a paid reserve
    private async Task<(Session Tourist, Guid MethodId, string ProviderId)> TouristWithMethod(string label = "Visa ···· 4242")
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var created = await Reserve(tourist, offer, save: true);
        var id = (await Scenario.Value(created)).GetProperty("id").GetGuid();
        var providerId = $"pm_{Guid.NewGuid():N}";
        _scenario.Payments.AddPaymentMethod(new GatewayPaymentMethod(providerId, "card", label, null));
        _scenario.Payments.Succeed(_scenario.Payments.IdFor(id), providerId);
        (await _scenario.Client(tourist).PostAsync($"ReserveTourist/{id}/confirm", null)).EnsureSuccessStatusCode();

        var methods = await Scenario.Value(await _scenario.Client(tourist).GetAsync("Tourist/me/payment-methods"));
        return (tourist, methods[0].GetProperty("id").GetGuid(), providerId);
    }

    [Fact]
    public async Task A_tourist_saves_the_method_of_a_paid_reserve()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();

        var created = await Reserve(tourist, offer, save: true);

        var request = _scenario.Payments.CreatedRequests[
            _scenario.Payments.IdFor((await Scenario.Value(created)).GetProperty("id").GetGuid())];
        Assert.True(request.SavePaymentMethod);
        Assert.StartsWith("cus_fake_", request.CustomerId);

        var (owner, _, _) = await TouristWithMethod("Mastercard ···· 4444");
        var methods = await Scenario.Value(await _scenario.Client(owner).GetAsync("Tourist/me/payment-methods"));
        Assert.Equal(1, methods.GetArrayLength());
        Assert.Equal("Mastercard ···· 4444", methods[0].GetProperty("label").GetString());
        Assert.Equal("card", methods[0].GetProperty("type").GetString());
        Assert.True(methods[0].GetProperty("isDefault").GetBoolean());
        Assert.DoesNotContain("pm_", methods.GetRawText());
    }

    [Fact]
    public async Task Without_asking_nothing_is_saved()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();

        await _scenario.PayReserve(tourist, await Reserve(tourist, offer));

        var methods = await Scenario.Value(await _scenario.Client(tourist).GetAsync("Tourist/me/payment-methods"));
        Assert.Equal(0, methods.GetArrayLength());
    }

    [Fact]
    public async Task A_saved_method_pays_the_next_reserve_at_once()
    {
        var (tourist, methodId, providerId) = await TouristWithMethod();
        var offer = await _scenario.HotelOffer(await _scenario.Agency());

        var response = await Reserve(tourist, offer, methodId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(ReserveStatus.Confirmed, value.GetProperty("status").GetString());
        var request = _scenario.Payments.CreatedRequests[_scenario.Payments.IdFor(value.GetProperty("id").GetGuid())];
        Assert.Equal(providerId, request.PaymentMethodId);
    }

    [Fact]
    public async Task A_declined_saved_method_creates_no_reserve()
    {
        var (tourist, methodId, _) = await TouristWithMethod();
        await _factory.WithContext(async c =>
        {
            var method = await c.SavedPaymentMethods.FindAsync(methodId);
            method!.ProviderMethodId = FakePaymentGateway.DeclinedMethod;
            await c.SaveChangesAsync();
        });
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);

        var response = await Reserve(tourist, offer, methodId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("declined", (await Scenario.Value(response)).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.Created, (await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).StatusCode);
    }

    [Fact]
    public async Task Another_tourist_cannot_see_use_or_delete_a_method()
    {
        var (_, methodId, _) = await TouristWithMethod();
        var other = await _scenario.Tourist();
        var offer = await _scenario.HotelOffer(await _scenario.Agency());

        Assert.Equal(0, (await Scenario.Value(await _scenario.Client(other).GetAsync("Tourist/me/payment-methods"))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await Reserve(other, offer, methodId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client(other).DeleteAsync($"Tourist/me/payment-methods/{methodId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client(other).PostAsync($"Tourist/me/payment-methods/{methodId}/default", null)).StatusCode);
    }

    [Fact]
    public async Task Agencies_cannot_read_payment_methods()
    {
        var response = await _scenario.Client(await _scenario.Agency()).GetAsync("Tourist/me/payment-methods");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_tourist_deletes_a_method_in_Stripe_too_and_changes_the_default()
    {
        var (tourist, first, providerId) = await TouristWithMethod();
        // a second method, saved from another reserve
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var created = await Reserve(tourist, offer, save: true);
        var reserveId = (await Scenario.Value(created)).GetProperty("id").GetGuid();
        var secondProvider = $"pm_{Guid.NewGuid():N}";
        _scenario.Payments.Succeed(_scenario.Payments.IdFor(reserveId), secondProvider);
        (await _scenario.Client(tourist).PostAsync($"ReserveTourist/{reserveId}/confirm", null)).EnsureSuccessStatusCode();
        var methods = await Scenario.Value(await _scenario.Client(tourist).GetAsync("Tourist/me/payment-methods"));
        Assert.Equal(2, methods.GetArrayLength());
        var second = methods.EnumerateArray().Single(m => m.GetProperty("id").GetGuid() != first).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await _scenario.Client(tourist).PostAsync($"Tourist/me/payment-methods/{second}/default", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _scenario.Client(tourist).DeleteAsync($"Tourist/me/payment-methods/{second}")).StatusCode);

        Assert.Contains(secondProvider, _scenario.Payments.Detached);
        methods = await Scenario.Value(await _scenario.Client(tourist).GetAsync("Tourist/me/payment-methods"));
        Assert.Equal(1, methods.GetArrayLength());
        Assert.Equal(first, methods[0].GetProperty("id").GetGuid());
        Assert.True(methods[0].GetProperty("isDefault").GetBoolean());
        Assert.DoesNotContain(providerId, _scenario.Payments.Detached);
    }
}
