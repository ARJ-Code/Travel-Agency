namespace TravelAgency.Logic.Core;

// The state of a payment in the gateway
public enum GatewayPaymentStatus
{
    // waiting for the payer (payment method, 3D Secure...)
    Pending,
    Processing,
    Succeeded,
    Failed,
    Canceled
}

public record CreatePaymentRequest(
    decimal Amount,
    string Currency,
    string Description,
    // purpose (PaymentPurposes) and reference of the payment, sent back by the webhook
    IReadOnlyDictionary<string, string> Metadata,
    string? CustomerId = null,
    string? PaymentMethodId = null,
    bool SavePaymentMethod = false);

public record GatewayPayment(
    string Id,
    string? ClientSecret,
    GatewayPaymentStatus Status,
    decimal Amount,
    string Currency,
    IReadOnlyDictionary<string, string> Metadata,
    string? PaymentMethodId = null,
    string? CustomerId = null,
    string? FailureMessage = null);

public record GatewayRefund(string Id, decimal Amount);

// A saved payment method, as the gateway describes it (never the number of a card)
public record GatewayPaymentMethod(string Id, string Type, string Label, string? CustomerId);

// The gateway refused an operation or could not be reached
public class PaymentGatewayException(string message, Exception? inner = null) : Exception(message, inner);

// The online payments (Stripe): the client confirms each payment with the gateway (Stripe.js), so no
// card data reaches the API. Amounts in the currency (decimal), converted by the implementation.
public interface IPaymentGateway
{
    Task<GatewayPayment> CreatePayment(CreatePaymentRequest request);

    Task<GatewayPayment> GetPayment(string id);

    Task CancelPayment(string id);

    // the whole payment without an amount
    Task<GatewayRefund> Refund(string paymentId, decimal? amount, string currency);

    Task<string> CreateCustomer(string name, string email);

    Task<GatewayPaymentMethod> GetPaymentMethod(string id);

    Task DetachPaymentMethod(string id);
}
