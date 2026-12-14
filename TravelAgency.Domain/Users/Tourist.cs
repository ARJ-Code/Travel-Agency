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

    public ICollection<ReserveTourist> Reserves { get; set; } = null!;

    public ICollection<Reaction> Reactions { get; set; } = null!;
}