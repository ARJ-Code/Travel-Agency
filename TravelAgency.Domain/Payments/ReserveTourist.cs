using TravelAgency.Domain.Users;

namespace TravelAgency.Domain.Payments;

public class ReserveTourist : Reserve
{
    public ReserveTourist(Guid packageId, Guid userId, Guid paymentId, int quantity) : base(
        packageId, quantity)
    {
        UserId = userId;
        PaymentId = paymentId;
    }

    public Tourist User { get; set; } = null!;

    public PaymentOnline Payment { get; set; } = null!;
}