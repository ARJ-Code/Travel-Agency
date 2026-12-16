using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Payments;

// IPaymentGateway over the REST API of Stripe (PaymentIntents, Refunds, Customers, PaymentMethods):
// form-encoded requests and JSON responses, with the secret key as a bearer token.
public class StripeGateway : IPaymentGateway
{
    private readonly HttpClient _http;
    private readonly StripeOptions _options;
    private readonly ILogger<StripeGateway> _logger;

    public StripeGateway(HttpClient http, IOptions<StripeOptions> options, ILogger<StripeGateway> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
        _http.BaseAddress ??= new Uri(_options.ApiBase);
    }

    public async Task<GatewayPayment> CreatePayment(CreatePaymentRequest request)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("amount", Money.ToMinorUnits(request.Amount, request.Currency).ToString()),
            new("currency", request.Currency.ToLowerInvariant()),
            new("description", request.Description),
            new("automatic_payment_methods[enabled]", "true")
        };
        foreach (var (key, value) in request.Metadata)
            form.Add(new($"metadata[{key}]", value));
        if (request.CustomerId is not null) form.Add(new("customer", request.CustomerId));
        if (request.PaymentMethodId is not null)
        {
            // a saved method is charged now, without a redirect (3D Secure is completed by Stripe.js with the
            // client secret)
            form.Add(new("payment_method", request.PaymentMethodId));
            form.Add(new("confirm", "true"));
            form.Add(new("automatic_payment_methods[allow_redirects]", "never"));
        }
        if (request.SavePaymentMethod) form.Add(new("setup_future_usage", "on_session"));

        return ToPayment(await Send(HttpMethod.Post, "v1/payment_intents", form));
    }

    public async Task<GatewayPayment> GetPayment(string id) =>
        ToPayment(await Send(HttpMethod.Get, $"v1/payment_intents/{Uri.EscapeDataString(id)}"));

    public async Task CancelPayment(string id) =>
        await Send(HttpMethod.Post, $"v1/payment_intents/{Uri.EscapeDataString(id)}/cancel", []);

    public async Task<GatewayRefund> Refund(string paymentId, decimal? amount, string currency)
    {
        var form = new List<KeyValuePair<string, string>> { new("payment_intent", paymentId) };
        if (amount is not null) form.Add(new("amount", Money.ToMinorUnits(amount.Value, currency).ToString()));

        var json = await Send(HttpMethod.Post, "v1/refunds", form);
        return new GatewayRefund(json.GetProperty("id").GetString()!,
            Money.FromMinorUnits(json.GetProperty("amount").GetInt64(), currency));
    }

    public async Task<string> CreateCustomer(string name, string email)
    {
        var json = await Send(HttpMethod.Post, "v1/customers", [new("name", name), new("email", email)]);
        return json.GetProperty("id").GetString()!;
    }

    public async Task<GatewayPaymentMethod> GetPaymentMethod(string id) =>
        ToPaymentMethod(await Send(HttpMethod.Get, $"v1/payment_methods/{Uri.EscapeDataString(id)}"));

    public async Task DetachPaymentMethod(string id) =>
        await Send(HttpMethod.Post, $"v1/payment_methods/{Uri.EscapeDataString(id)}/detach", []);

    private async Task<JsonElement> Send(HttpMethod method, string path,
        IEnumerable<KeyValuePair<string, string>>? form = null)
    {
        if (string.IsNullOrWhiteSpace(_options.SecretKey))
            throw new PaymentGatewayException(Messages.PaymentsNotConfigured);

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.SecretKey);
        if (form is not null) request.Content = new FormUrlEncodedContent(form);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(e, "Stripe could not be reached ({Method} {Path})", method, path);
            throw new PaymentGatewayException(Messages.PaymentProviderUnavailable, e);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            var json = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body).RootElement.Clone();
            if (response.IsSuccessStatusCode) return json;

            // the message of Stripe (a declined card...) is shown to the payer
            var message = json.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var m)
                ? m.GetString()
                : null;
            _logger.LogWarning("Stripe answered {Status} to {Method} {Path}: {Message}",
                (int)response.StatusCode, method, path, message);
            throw new PaymentGatewayException(message ?? Messages.PaymentProviderUnavailable);
        }
    }

    internal static GatewayPayment ToPayment(JsonElement json)
    {
        var currency = json.GetProperty("currency").GetString()!.ToUpperInvariant();
        var status = json.GetProperty("status").GetString() switch
        {
            "succeeded" => GatewayPaymentStatus.Succeeded,
            "processing" => GatewayPaymentStatus.Processing,
            "canceled" => GatewayPaymentStatus.Canceled,
            // a failed attempt goes back to requires_payment_method with last_payment_error
            "requires_payment_method" when HasError(json) => GatewayPaymentStatus.Failed,
            _ => GatewayPaymentStatus.Pending
        };

        return new GatewayPayment(
            json.GetProperty("id").GetString()!,
            OptionalString(json, "client_secret"),
            status,
            Money.FromMinorUnits(json.GetProperty("amount").GetInt64(), currency),
            currency,
            Metadata(json),
            IdOf(json, "payment_method"),
            IdOf(json, "customer"),
            HasError(json) ? OptionalString(json.GetProperty("last_payment_error"), "message") : null);
    }

    internal static GatewayPaymentMethod ToPaymentMethod(JsonElement json)
    {
        var type = json.GetProperty("type").GetString()!;
        var label = type;
        if (type == "card" && json.TryGetProperty("card", out var card))
        {
            var brand = OptionalString(card, "brand") ?? "card";
            label = $"{char.ToUpperInvariant(brand[0])}{brand[1..]} ···· {OptionalString(card, "last4")}";
        }
        else if (json.TryGetProperty(type, out var details) && details.ValueKind == JsonValueKind.Object &&
                 OptionalString(details, "email") is { } email)
            label = $"{type} · {email}";

        return new GatewayPaymentMethod(json.GetProperty("id").GetString()!, type, label, IdOf(json, "customer"));
    }

    private static bool HasError(JsonElement json) =>
        json.TryGetProperty("last_payment_error", out var error) && error.ValueKind == JsonValueKind.Object;

    internal static IReadOnlyDictionary<string, string> Metadata(JsonElement json) =>
        json.TryGetProperty("metadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object
            ? metadata.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "")
            : new Dictionary<string, string>();

    internal static string? OptionalString(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    // a field that is an id, or an expanded object with its id
    internal static string? IdOf(JsonElement json, string name)
    {
        if (!json.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Object => OptionalString(value, "id"),
            _ => null
        };
    }
}
