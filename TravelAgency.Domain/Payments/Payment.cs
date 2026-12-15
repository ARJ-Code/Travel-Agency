using TravelAgency.Core;

namespace TravelAgency.Domain.Payments;

public class Payment : Entity
{
    public Payment(Guid userIdentityId, decimal price, string currency)
    {
        UserIdentityId = userIdentityId;
        Price = price;
        Currency = currency;
    }

    public decimal Price { get; set; }

    // ISO 4217 code of the price
    public string Currency { get; set; }

    // when it was created (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Guid UserIdentityId { get; set; }
    public UserIdentity UserIdentity { get; set; } = null!;
}