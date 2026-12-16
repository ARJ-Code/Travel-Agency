using TravelAgency.Core;
using TravelAgency.Domain.Payments;
using TravelAgency.Domain.Reactions;

namespace TravelAgency.Domain.Users;

public class Tourist : User
{
    public Tourist(string name, string email, string password, Guid userIdentityId) : base(name,
        email, password, Roles.Tourist)
    {
        UserIdentityId = userIdentityId;
    }

    public Guid UserIdentityId { get; set; }

    public UserIdentity UserIdentity { get; set; } = null!;

    // the customer of the tourist in Stripe, for their saved payment methods (#40)
    public string? StripeCustomerId { get; set; }

    public ICollection<ReserveTourist> Reserves { get; set; } = null!;

    public ICollection<Reaction> Reactions { get; set; } = null!;
}