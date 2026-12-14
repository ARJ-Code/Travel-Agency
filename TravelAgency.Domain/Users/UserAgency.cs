using TravelAgency.Domain.Payments;

namespace TravelAgency.Domain.Users;

public class UserAgency : User
{
    public UserAgency(string name, string email, string password, string role, Guid agencyId) : base(name, email,
        password, role)
    {
        AgencyId = agencyId;
    }

    public Guid AgencyId { get; set; }

    public Agency Agency { get; set; } = null!;

    public ICollection<ReserveTicket> Reserves { get; set; } = null!;
}