using TravelAgency.Domain;

namespace TravelAgency.Logic.Request;

public class UserIdentityRequest
{
    public string Name { get; set; } = null!;

    public string IdentityDocument { get; set; } = null!;

    public string Nationality { get; set; } = null!;

    public UserIdentity UserIdentity() => new(Name, IdentityDocument, Nationality);
}