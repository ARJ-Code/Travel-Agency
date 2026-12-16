using TravelAgency.Core;

namespace TravelAgency.Domain.Payments;

// A payment of a tourist with Stripe: pending until Stripe confirms it. The API never sees the card.
public class PaymentOnline : Payment
{
    public PaymentOnline(Guid userIdentityId, decimal price, string currency) :
        base(userIdentityId, price, currency)
    {
        Provider = PaymentProviders.Stripe;
        Status = PaymentStatus.Pending;
    }

    // the tourist asked to save the method of this payment for the next reserves
    public bool SavePaymentMethod { get; set; }

    public ICollection<ReserveTourist> ReserveTourists { get; set; } = null!;
}
