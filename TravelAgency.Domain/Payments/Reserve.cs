using TravelAgency.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;

namespace TravelAgency.Domain.Payments;

public class Reserve : Entity
{
    public Reserve(Guid packageId, int quantity)
    {
        PackageId = packageId;
        Offers = new List<Offer>();
        Quantity = quantity;
    }

    public int Quantity { get; set; }

    // when it was created (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Guid UserId { get; set; }

    public Guid PaymentId { get; set; }

    public Guid PackageId { get; set; }

    public Package Package { get; set; } = null!;

    public ICollection<UserIdentity> UserIdentities { get; set; } = null!;

    public ICollection<Offer> Offers { get; set; } = null!;
}