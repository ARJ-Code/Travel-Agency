using TravelAgency.Core;

namespace TravelAgency.Domain.Payments;

public class Payment : Entity
{
    public Payment(Guid userIdentityId, double price)
    {
        UserIdentityId = userIdentityId;
        Price = price;
    }

    public double Price { get; set; }

    public Guid UserIdentityId { get; set; }
    public UserIdentity UserIdentity { get; set; } = null!;
}