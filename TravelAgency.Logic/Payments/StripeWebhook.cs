using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TravelAgency.Logic.Payments;

// An event of Stripe about a payment, already verified
public record PaymentEvent(
    // evt_...
    string Id,
    // payment_intent.succeeded, payment_intent.payment_failed, payment_intent.canceled, charge.refunded...
    string Type,
    // the PaymentIntent (pi_...) of the event
    string? PaymentId,
    // PaymentPurposes and the id of what it pays, from the metadata of the PaymentIntent
    string? Purpose,
    string? Reference,
    // charge.refunded: everything refunded until now
    decimal AmountRefunded,
    string? Currency,
    string? PaymentMethodId);

// Verifies the signature of a webhook of Stripe (header Stripe-Signature: t=timestamp,v1=hmac...) and reads
// its event. The signature is the HMAC-SHA256 of "{t}.{payload}" with the secret of the webhook.
public static class StripeWebhook
{
    public const string SignatureHeader = "Stripe-Signature";

    public static bool VerifySignature(string payload, string? header, string secret, int toleranceSeconds,
        DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(header) || string.IsNullOrEmpty(secret)) return false;

        long? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in header.Split(','))
        {
            var pair = part.Split('=', 2);
            if (pair.Length != 2) continue;
            if (pair[0].Trim() == "t" && long.TryParse(pair[1], out var t)) timestamp = t;
            else if (pair[0].Trim() == "v1") signatures.Add(pair[1].Trim());
        }

        if (timestamp is null || signatures.Count == 0) return false;
        if (Math.Abs(now.ToUnixTimeSeconds() - timestamp.Value) > toleranceSeconds) return false;

        var expected = Sign(payload, timestamp.Value, secret);
        return signatures.Any(s => CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(s), Encoding.ASCII.GetBytes(expected)));
    }

    public static string Sign(string payload, long timestamp, string secret)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return Convert.ToHexStringLower(hash);
    }

    // null if the payload is not an event of Stripe
    public static PaymentEvent? Parse(string payload)
    {
        try
        {
            var root = JsonDocument.Parse(payload).RootElement;
            var id = root.GetProperty("id").GetString()!;
            var type = root.GetProperty("type").GetString()!;
            var data = root.GetProperty("data").GetProperty("object");
            var objectType = StripeGateway.OptionalString(data, "object");

            var paymentId = objectType == "payment_intent"
                ? StripeGateway.OptionalString(data, "id")
                : StripeGateway.IdOf(data, "payment_intent");
            var metadata = StripeGateway.Metadata(data);
            var currency = StripeGateway.OptionalString(data, "currency")?.ToUpperInvariant();
            var refunded = data.TryGetProperty("amount_refunded", out var r) && r.ValueKind == JsonValueKind.Number &&
                           currency is not null
                ? TravelAgency.Core.Money.FromMinorUnits(r.GetInt64(), currency)
                : 0;

            return new PaymentEvent(id, type, paymentId,
                metadata.GetValueOrDefault("purpose"), metadata.GetValueOrDefault("reference"),
                refunded, currency, StripeGateway.IdOf(data, "payment_method"));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }
}
