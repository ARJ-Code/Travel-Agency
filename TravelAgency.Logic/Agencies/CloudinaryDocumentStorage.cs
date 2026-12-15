using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Agencies;

// The documents as raw files of the "authenticated" type: Cloudinary serves them only with the signed URL
// it returns, which is not guessable and only the queries of the agency and the app give out.
public class CloudinaryDocumentStorage : IDocumentStorage
{
    private readonly IConfiguration _configuration;

    private readonly ILogger<CloudinaryDocumentStorage> _logger;

    public CloudinaryDocumentStorage(IConfiguration configuration, ILogger<CloudinaryDocumentStorage> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> Upload(IFormFile file)
    {
        try
        {
            var cloudinary = new Cloudinary(new Account(_configuration["Cloudinary:Cloud"],
                _configuration["Cloudinary:ApiKey"], _configuration["Cloudinary:ApiSecret"]));

            await using var stream = file.OpenReadStream();
            var result = await cloudinary.UploadAsync(new RawUploadParams
            {
                File = new FileDescription(file.FileName, stream), Type = "authenticated",
                Folder = "agency-documents", UseFilename = false, UniqueFilename = true
            });

            if (result.Error is null && result.SecureUrl is not null) return result.SecureUrl.ToString();

            _logger.LogError("Document upload failed: {Error}", result.Error?.Message);
            return null;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Document upload failed");
            return null;
        }
    }
}
