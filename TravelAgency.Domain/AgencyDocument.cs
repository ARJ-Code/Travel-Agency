using TravelAgency.Core;

namespace TravelAgency.Domain;

// A document an agency sends for its review (license, registration certificate...). It is uploaded
// before the registration, without an agency, and belongs to one when the registration (or a new
// submission) names it. Only the agency and the users of the app read it.
public class AgencyDocument : Entity
{
    public AgencyDocument(string type, string name, string url)
    {
        Type = type;
        Name = name;
        Url = url;
    }

    public Guid? AgencyId { get; set; }

    public Agency? Agency { get; set; }

    // AgencyDocumentTypes
    public string Type { get; set; }

    // the name of the file
    public string Name { get; set; }

    public string Url { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
