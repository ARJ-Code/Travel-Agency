using TravelAgency.Core;

namespace TravelAgency.Domain.Payments;

public class Payment : Entity
{
    public Payment(Guid userIdentityId, decimal price, string currency)
    {
        UserIdentityId = userIdentityId;
        Price = price;
        Currency = currency;
    }

    public decimal Price { get; set; }

    // ISO 4217 code of the price
    public string Currency { get; set; }

    // when it was created (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // PaymentProviders: Stripe (online) or Counter (collected by the agency)
    public string Provider { get; set; } = PaymentProviders.Counter;

    // the id of the payment in the provider (a Stripe PaymentIntent), null at the counter
    public string? ProviderPaymentId { get; set; }

    // PaymentStatus
    public string Status { get; set; } = PaymentStatus.Completed;

    // how much was given back (#15)
    public decimal RefundedAmount { get; set; }

    // when it was paid (UTC), null while pending
    public DateTimeOffset? PaidAt { get; set; }

    public Guid UserIdentityId { get; set; }
    public UserIdentity UserIdentity { get; set; } = null!;
}
