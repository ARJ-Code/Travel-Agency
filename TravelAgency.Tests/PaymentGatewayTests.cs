using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Payments;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The integration with Stripe: the webhook (signature, repeated events) through the API, and the gateway
// against recorded responses of Stripe (no calls to Stripe).
[Collection(nameof(ApiCollection))]
public class PaymentGatewayTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public PaymentGatewayTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task A_webhook_signed_with_another_secret_is_rejected()
    {
        var payload = Scenario.PaymentIntentEvent("payment_intent.succeeded", "pi_x", "none", Guid.NewGuid());

        var response = await _scenario.StripeEvent(payload, secret: "whsec_other");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_old_signed_webhook_is_rejected()
    {
        var payload = Scenario.PaymentIntentEvent("payment_intent.succeeded", "pi_x", "none", Guid.NewGuid());

        var response = await _scenario.StripeEvent(payload, DateTimeOffset.UtcNow.AddMinutes(-10));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_webhook_without_signature_is_rejected()
    {
        var content = new StringContent("{}", Encoding.UTF8, "application/json");

        var response = await _scenario.Client().PostAsync("webhooks/stripe", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_signed_event_is_handled_once()
    {
        var eventId = $"evt_{Guid.NewGuid():N}";
        var payload = Scenario.PaymentIntentEvent("payment_intent.succeeded", "pi_x", "none", Guid.NewGuid(), eventId);

        var first = await _scenario.StripeEvent(payload);
        var second = await _scenario.StripeEvent(payload);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(1, await _factory.WithContext(c => c.ProcessedWebhookEvents.CountAsync(e => e.Id == eventId)));
    }

    [Fact]
    public async Task The_client_reads_the_publishable_key()
    {
        var response = await _scenario.Client().GetAsync("payments/config");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await Scenario.Value(response)).TryGetProperty("publishableKey", out _));
    }

    [Theory]
    [InlineData(12.34, "USD", 1234)]
    [InlineData(0.1, "EUR", 10)]
    [InlineData(500, "JPY", 500)]
    public void Amounts_go_to_Stripe_in_minor_units(decimal amount, string currency, long minor)
    {
        Assert.Equal(minor, Money.ToMinorUnits(amount, currency));
        Assert.Equal(amount, Money.FromMinorUnits(minor, currency));
    }

    // a gateway that answers with recorded responses and keeps the requests
    private static (StripeGateway, RecordingHandler) Gateway(HttpStatusCode status, string body, string key = "sk_test_x")
    {
        var handler = new RecordingHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.stripe.com/") };
        var options = Options.Create(new StripeOptions { SecretKey = key });
        return (new StripeGateway(http, options, NullLogger<StripeGateway>.Instance), handler);
    }

    private const string PaymentIntent = """
        { "id": "pi_123", "object": "payment_intent", "amount": 25050, "currency": "usd", "status": "requires_payment_method",
          "client_secret": "pi_123_secret_abc", "customer": "cus_1", "payment_method": null, "last_payment_error": null,
          "metadata": { "purpose": "reserve", "reference": "r-1" } }
        """;

    [Fact]
    public async Task The_gateway_creates_a_payment_intent_in_cents_with_its_metadata()
    {
        var (gateway, handler) = Gateway(HttpStatusCode.OK, PaymentIntent);

        var payment = await gateway.CreatePayment(new CreatePaymentRequest(250.50m, "USD", "Reserve",
            new Dictionary<string, string> { ["purpose"] = "reserve", ["reference"] = "r-1" }, "cus_1",
            SavePaymentMethod: true));

        Assert.Equal("pi_123", payment.Id);
        Assert.Equal("pi_123_secret_abc", payment.ClientSecret);
        Assert.Equal(GatewayPaymentStatus.Pending, payment.Status);
        Assert.Equal(250.50m, payment.Amount);
        Assert.Equal("USD", payment.Currency);
        Assert.Equal("reserve", payment.Metadata["purpose"]);
        Assert.Equal("Bearer sk_test_x", handler.Authorization);
        Assert.Equal("/v1/payment_intents", handler.Path);
        Assert.Contains("amount=25050", handler.Body);
        Assert.Contains("currency=usd", handler.Body);
        Assert.Contains("metadata%5Bpurpose%5D=reserve", handler.Body);
        Assert.Contains("setup_future_usage=on_session", handler.Body);
        Assert.Contains("customer=cus_1", handler.Body);
    }

    [Fact]
    public async Task The_gateway_reads_a_failed_and_a_succeeded_payment()
    {
        var failed = PaymentIntent.Replace("\"last_payment_error\": null",
            "\"last_payment_error\": { \"message\": \"Your card was declined.\" }");
        var (gateway, _) = Gateway(HttpStatusCode.OK, failed);
        var payment = await gateway.GetPayment("pi_123");
        Assert.Equal(GatewayPaymentStatus.Failed, payment.Status);
        Assert.Equal("Your card was declined.", payment.FailureMessage);

        (gateway, _) = Gateway(HttpStatusCode.OK, PaymentIntent.Replace("requires_payment_method", "succeeded")
            .Replace("\"payment_method\": null", "\"payment_method\": \"pm_1\""));
        payment = await gateway.GetPayment("pi_123");
        Assert.Equal(GatewayPaymentStatus.Succeeded, payment.Status);
        Assert.Equal("pm_1", payment.PaymentMethodId);
    }

    [Fact]
    public async Task An_error_of_Stripe_is_a_gateway_exception_with_its_message()
    {
        var (gateway, _) = Gateway(HttpStatusCode.PaymentRequired,
            """{ "error": { "type": "card_error", "message": "Your card has insufficient funds." } }""");

        var error = await Assert.ThrowsAsync<PaymentGatewayException>(() => gateway.GetPayment("pi_123"));

        Assert.Equal("Your card has insufficient funds.", error.Message);
    }

    [Fact]
    public async Task Without_a_secret_key_payments_are_not_configured()
    {
        var (gateway, handler) = Gateway(HttpStatusCode.OK, PaymentIntent, key: "");

        await Assert.ThrowsAsync<PaymentGatewayException>(() => gateway.GetPayment("pi_123"));
        Assert.Null(handler.Path);
    }

    [Fact]
    public async Task The_gateway_refunds_part_of_a_payment_and_labels_a_card()
    {
        var (gateway, handler) = Gateway(HttpStatusCode.OK, """{ "id": "re_1", "amount": 1000 }""");
        var refund = await gateway.Refund("pi_123", 10m, "USD");
        Assert.Equal(10m, refund.Amount);
        Assert.Contains("payment_intent=pi_123", handler.Body);
        Assert.Contains("amount=1000", handler.Body);

        (gateway, _) = Gateway(HttpStatusCode.OK,
            """{ "id": "pm_1", "type": "card", "customer": "cus_1", "card": { "brand": "visa", "last4": "4242" } }""");
        var method = await gateway.GetPaymentMethod("pm_1");
        Assert.Equal("Visa ···· 4242", method.Label);
        Assert.Equal("cus_1", method.CustomerId);
    }

    [Fact]
    public void A_refund_event_is_read_from_its_charge()
    {
        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_1", type = "charge.refunded",
            data = new { @object = new { id = "ch_1", @object = "charge", payment_intent = "pi_9", amount_refunded = 1550, currency = "usd" } }
        });

        var parsed = StripeWebhook.Parse(payload)!;

        Assert.Equal("pi_9", parsed.PaymentId);
        Assert.Equal(15.50m, parsed.AmountRefunded);
    }

    private class RecordingHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Path { get; private set; }
        public string? Authorization { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            Authorization = request.Headers.Authorization?.ToString();
            Body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
