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

    public ICollection<ReserveTourist> ReserveTourists { get; set; } = null!;
}
