namespace TravelAgency.Domain.Payments;

public class PaymentOnline : Payment
{
    public PaymentOnline(Guid userIdentityId, decimal price, string currency, string creditCard) :
        base(userIdentityId, price, currency)
    {
        CreditCard = creditCard;
    }

    public string CreditCard { get; set; }

    public ICollection<ReserveTourist> ReserveTourists { get; set; } = null!;
}