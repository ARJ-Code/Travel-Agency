using TravelAgency.Core;

namespace TravelAgency.DataBase.Queries.Admin;

// A user of any kind (app, agency, tourist) as the users of the app see it in /AdminUser: never the
// password.
public class AdminUser : Entity
{
    public string Name { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Role { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    // the agency of an agency user (null for the others)
    public Guid? AgencyId { get; set; }

    public string? AgencyName { get; set; }

    // the identity of a tourist (null for the others), to edit it
    public string? IdentityName { get; set; }

    public string? IdentityDocument { get; set; }

    public string? IdentityNationalityCode { get; set; }
}
