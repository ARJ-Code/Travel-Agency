using Microsoft.AspNetCore.Http;

namespace TravelAgency.Logic.Request;

// POST /AgencyDocument (multipart): a document for the review of an agency, before registering it
public class AgencyDocumentRequest
{
    public IFormFile? File { get; set; }

    public string Type { get; set; } = null!;
}
