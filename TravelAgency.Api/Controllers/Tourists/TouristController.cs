using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Tourists;

[ApiController]
[Route("[controller]")]
[Authorize(Roles = Roles.Tourist)]
public class TouristController : TravelAgencyController
{
    private readonly ITouristService _touristService;

    public TouristController(ITouristService touristService)
    {
        _touristService = touristService;
    }

    [HttpGet("me")]
    public async Task<IActionResult> Get()
    {
        var user = CurrentUser!;
        return ToResponse(await _touristService.GetProfile(user));
    }

    [HttpPut("me")]
    public async Task<IActionResult> Update([FromBody] TouristProfileRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _touristService.UpdateProfile(request, user));
    }
}
