using TravelAgency.Domain;

namespace TravelAgency.Logic.Request;

public class UserIdentityRequest
{
    public string Name { get; set; } = null!;

    public string IdentityDocument { get; set; } = null!;

    // ISO 3166-1 alpha-2 code of the country that issued the document
    public string NationalityCode { get; set; } = null!;

    public UserIdentity UserIdentity() => new(Name, IdentityDocument, NationalityCode);
}