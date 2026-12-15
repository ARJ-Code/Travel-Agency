using Microsoft.AspNetCore.Http;

namespace TravelAgency.Logic.Core;

// Where the documents of the agencies are kept (Cloudinary, CloudinaryDocumentStorage). Replaced in the
// tests, which do not reach Cloudinary.
public interface IDocumentStorage
{
    // the URL of the stored file, or null if it could not be stored
    Task<string?> Upload(IFormFile file);
}
