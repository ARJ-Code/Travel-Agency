using TravelAgency.Domain.Payments;

namespace TravelAgency.Logic.Request;

public abstract class ReserveRequest<T1, T2> where T1 : Reserve where T2 : Payment
{
    public Guid Id { get; set; }

    public bool IsSingleOffer { get; set; }
    // the people that travel
    public ICollection<UserIdentityRequest> UserIdentities { get; set; } = [];

    // who pays (a tourist can leave it out: then it is them)
    public UserIdentityRequest? UserIdentity { get; set; }

    // the date of the trip, only for a package without dates
    public DateTimeOffset? TravelDate { get; set; }
    public abstract T2 Payment(Guid userIdentityId, decimal price, string currency);

    public abstract T1 Reserve(Guid packageId, Guid paymentId, Guid userId, int quantity);
}

public class ReserveTouristRequest : ReserveRequest<ReserveTourist, PaymentOnline>
{
    // saved travelers (/Traveler) that also travel, besides UserIdentities
    public ICollection<Guid> TravelerIds { get; set; } = [];

    // pay with a saved payment method (/Tourist/me/payment-methods): it is charged at once
    public Guid? PaymentMethodId { get; set; }

    // save the method of this payment for the next reserves
    public bool SavePaymentMethod { get; set; }

    public override PaymentOnline Payment(Guid userIdentity, decimal price, string currency)
    {
        return new PaymentOnline(userIdentity, price, currency);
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