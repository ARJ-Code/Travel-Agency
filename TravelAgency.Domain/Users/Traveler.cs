using TravelAgency.Core;

namespace TravelAgency.Domain.Users;

// A person that a tourist saved to reserve for them again. Only a copy of their data: a reserve takes
// it as an identity, so editing or deleting a traveler does not change the reserves already made.
// Without a navigation from Tourist, so no query of another user can expand them.
public class Traveler : Entity
{
    public Traveler(Guid touristId, string name, string identityDocument, string nationality)
    {
        TouristId = touristId;
        Name = name;
        IdentityDocument = identityDocument;
        Nationality = nationality;
    }

    public Guid TouristId { get; set; }

    public string Name { get; set; }

    public string IdentityDocument { get; set; }

    public string Nationality { get; set; }

    // when it was saved (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
