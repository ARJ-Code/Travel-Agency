using TravelAgency.Core;
using TravelAgency.Domain.Payments;

namespace TravelAgency.Domain;

public class UserIdentity : Entity

{
    public UserIdentity(string name, string identityDocument, string nationalityCode)
    {
        Name = name;
        IdentityDocument = identityDocument;
        NationalityCode = nationalityCode;
    }

    public string Name { get; set; }
    public string IdentityDocument { get; set; }

    // the country (ISO 3166-1 alpha-2) that issued the document
    public string NationalityCode { get; set; }

    public Country Nationality { get; set; } = null!;

    public ICollection<Reserve> Reserves { get; set; } = null!;
}