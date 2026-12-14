using TravelAgency.Core.Enums;
using TravelAgency.Domain.Reactions;

namespace TravelAgency.Logic.Request;

// The tourist of a reaction is always the user of the token, never a field of the request.
public class ReactionRequest
{
    public ReactionState ReactionState { get; set; }
    public Guid OfferId { get; set; }

    public Reaction Reaction(Guid touristId) => new(ReactionState, touristId, OfferId);
}
