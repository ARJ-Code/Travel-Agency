using TravelAgency.Core;

namespace TravelAgency.Logic.Request;

// POST .../cancel by the agency: how much to give back (everything not refunded yet without it); the
// tourist always gets what the policy of the reserve says
public class CancelReserveRequest
{
    public decimal? Amount { get; set; }
}

// PUT /Agency/me/cancellation-policy: the steps of the policy, or none to use the one of the platform
public class CancellationPolicyRequest
{
    public List<CancellationTier> Tiers { get; set; } = [];
}
