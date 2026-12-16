using TravelAgency.Core;

namespace TravelAgency.Domain;

// The payment of the registration fee of an agency with Stripe (#8): pending until Stripe confirms it
public class AgencyFeePayment : Entity
{
    public AgencyFeePayment(Guid agencyId, decimal amount, string currency, string providerPaymentId)
    {
        AgencyId = agencyId;
        Amount = amount;
        Currency = currency;
        ProviderPaymentId = providerPaymentId;
    }

    public Guid AgencyId { get; set; }

    public Agency Agency { get; set; } = null!;

    public decimal Amount { get; set; }

    public string Currency { get; set; }

    // the PaymentIntent of Stripe
    public string ProviderPaymentId { get; set; }

    // PaymentStatus: Pending, Completed, Failed or Cancelled
    public string Status { get; set; } = PaymentStatus.Pending;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? PaidAt { get; set; }

    // save the method of this payment for the next charges of the agency
    public bool SavePaymentMethod { get; set; }
}
