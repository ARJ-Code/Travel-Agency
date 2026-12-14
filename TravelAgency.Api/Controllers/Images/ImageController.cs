using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Images;

[ApiController]
[Route("[controller]")]
[AllowAnonymous]
public class ImageController : TravelAgencyController
{
    private readonly IImageService _imageService;

    public ImageController(IImageService imageService)
    {
        _imageService = imageService;
    }

    public async Task<IActionResult> GetRandomImages()
    {
        return ToResponse(await _imageService.GetRandomImages());
    }

    [HttpPost]
    public async Task<IActionResult> UploadImage([FromForm] ImageRequest image)
    {
        return ToResponse(await _imageService.UploadImage(image));
    }
}