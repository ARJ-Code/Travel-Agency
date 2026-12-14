namespace TravelAgency.Domain.Payments;

public class PaymentTicket : Payment
{
    
    public PaymentTicket(Guid userIdentityId, decimal price, string currency) : base(userIdentityId, price, currency)
    {
    }

    public ICollection<ReserveTicket> ReserveTickets { get; set; } = null!;
}