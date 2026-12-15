using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Agencies;

// The profile of the agency of the current user (/Agency/me) and the public profile of any approved
// agency (/Agency/{id}; its offers are the OData lists filtered by agencyId)
[ApiController]
[Route("[controller]")]
public class AgencyController : TravelAgencyController
{
    private readonly IAgencyService _agencyService;

    public AgencyController(IAgencyService agencyService)
    {
        _agencyService = agencyService;
    }

    [HttpGet("me")]
    [Authorize(Policy = Policies.Agency)]
    public async Task<IActionResult> GetOwn()
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.GetOwn(user));
    }

    [HttpPut("me")]
    [Authorize(Policy = Policies.AgencyManager)]
    public async Task<IActionResult> UpdateOwn([FromBody] AgencyContactRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.UpdateOwn(request, user));
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublic(Guid id)
    {
        return ToResponse(await _agencyService.GetPublic(id));
    }
}
