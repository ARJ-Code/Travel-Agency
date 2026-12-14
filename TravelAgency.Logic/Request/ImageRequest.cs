using Microsoft.AspNetCore.Http;
using TravelAgency.Domain.Images;

namespace TravelAgency.Logic.Request;

public class ImageRequest
{
    public IFormFile? File { get; set; }

    public static Image Image(string name, string url)
    {
        return new Image(name, url);
    }
}