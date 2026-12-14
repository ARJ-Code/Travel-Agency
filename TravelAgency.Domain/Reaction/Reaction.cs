using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Users;

namespace TravelAgency.Domain.Reactions;

public class Reaction : Entity
{
    public Reaction(ReactionState reactionState, Guid touristId, Guid offerId)
    {
        ReactionState = reactionState;
        TouristId = touristId;
        OfferId = offerId;
    }

    public ReactionState ReactionState { get; set; }

    public Guid TouristId { get; set; }
    public Tourist Tourist { get; set; } = null!;

    public Guid OfferId { get; set; }
    public Offer Offer { get; set; } = null!;
}