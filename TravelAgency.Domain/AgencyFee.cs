using TravelAgency.Core;

namespace TravelAgency.Domain;

// The fee an agency pays to join the platform, from a moment on: the newest one is the current fee, and
// the older ones are its history. An agency keeps the fee of the moment it registered (Agency.RegistrationFee).
public class AgencyFee : Entity
{
    public AgencyFee(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; set; }

    // ISO 4217
    public string Currency { get; set; }

    // since when it applies (UTC)
    public DateTimeOffset From { get; set; } = DateTimeOffset.UtcNow;

    // the user of the app who set it (null for the initial one)
    public Guid? UserId { get; set; }
}
