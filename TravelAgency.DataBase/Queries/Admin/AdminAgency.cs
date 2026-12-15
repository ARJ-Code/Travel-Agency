using TravelAgency.Core;

namespace TravelAgency.DataBase.Queries.Admin;

// An agency as the users of the app see it in /AdminAgency
public class AdminAgency : Entity
{
    public string Name { get; set; } = null!;

    public long FaxNumber { get; set; }

    public string Address { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public int UserCount { get; set; }

    public int OfferCount { get; set; }
}
