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

    // the date of the trip chosen by the tourist, for a package without dates (null otherwise)
    public DateTimeOffset? TravelDate { get; set; }

    // when it was created (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // ReserveStatus: only confirmed and pending reserves hold places
    public string Status { get; set; } = ReserveStatus.Confirmed;

    // until when a reserve pending payment holds its places (UTC)
    public DateTimeOffset? ExpiresAt { get; set; }

    public Guid UserId { get; set; }

    public Guid PaymentId { get; set; }

    public Guid PackageId { get; set; }

    public Package Package { get; set; } = null!;

    public ICollection<UserIdentity> UserIdentities { get; set; } = null!;

    public ICollection<Offer> Offers { get; set; } = null!;
}