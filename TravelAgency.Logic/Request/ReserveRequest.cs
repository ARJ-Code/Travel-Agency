using TravelAgency.Domain.Payments;

namespace TravelAgency.Logic.Request;

public abstract class ReserveRequest<T1, T2> where T1 : Reserve where T2 : Payment
{
    public Guid Id { get; set; }

    public bool IsSingleOffer { get; set; }
    public ICollection<UserIdentityRequest> UserIdentities { get; set; } = null!;

    public UserIdentityRequest UserIdentity { get; set; } = null!;

    // the date of the trip, only for a package without dates
    public DateTimeOffset? TravelDate { get; set; }
    public abstract T2 Payment(Guid userIdentityId, decimal price, string currency);

    public abstract T1 Reserve(Guid packageId, Guid paymentId, Guid userId, int quantity);
}

public class ReserveTouristRequest : ReserveRequest<ReserveTourist, PaymentOnline>
{
    public string CreditCard { get; set; } = null!;

    public override PaymentOnline Payment(Guid userIdentity, decimal price, string currency)
    {
        return new PaymentOnline(userIdentity, price, currency, CreditCard);
    }

    public override ReserveTourist Reserve(Guid packageId, Guid paymentId, Guid userId, int quantity)
    {
        return new ReserveTourist(packageId, userId, paymentId, quantity);
    }
}

public class ReserveTicketRequest : ReserveRequest<ReserveTicket, PaymentTicket>
{
    public override PaymentTicket Payment(Guid userIdentityId, decimal price, string currency)
    {
        return new PaymentTicket(userIdentityId, price, currency);
    }

    public override ReserveTicket Reserve(Guid packageId, Guid paymentId, Guid userId, int quantity)
    {
        return new ReserveTicket(packageId, userId, paymentId, quantity);
    }
}