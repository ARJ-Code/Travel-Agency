using TravelAgency.Core;

namespace TravelAgency.Domain.Users;

// A payment method a tourist saved in Stripe for the next reserves: only its id in Stripe and the label
// Stripe gives it (Visa ···· 4242), never the number of a card
public class SavedPaymentMethod : Entity
{
    public SavedPaymentMethod(Guid? touristId, string providerMethodId, string type, string label)
    {
        TouristId = touristId;
        ProviderMethodId = providerMethodId;
        Type = type;
        Label = label;
    }

    // its owner: a tourist, or an agency (for its fee and its settlements, #8 and #16)
    public Guid? TouristId { get; set; }

    public Guid? AgencyId { get; set; }

    // pm_... in Stripe, attached to the customer of the tourist
    public string ProviderMethodId { get; set; }

    // card, link, paypal...
    public string Type { get; set; }

    public string Label { get; set; }

    public bool IsDefault { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
