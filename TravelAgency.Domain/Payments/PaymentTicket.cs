namespace TravelAgency.Domain.Payments;

// A payment collected by the agency at its counter: paid when it is created
public class PaymentTicket : Payment
{
    public PaymentTicket(Guid userIdentityId, decimal price, string currency) : base(userIdentityId, price, currency)
    {
        PaidAt = CreatedAt;
    }

    public ICollection<ReserveTicket> ReserveTickets { get; set; } = null!;
}
