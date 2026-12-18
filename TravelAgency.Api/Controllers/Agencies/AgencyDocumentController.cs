using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.RateLimiting;
using TravelAgency.Api.Core;
using TravelAgency.Api.Infrastructure;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Agencies;

// The documents of the review of the agencies: uploaded before registering (anonymous, without an
// agency), read only by the agency and the users of the app (filter with $filter=agencyId eq ...)
[ApiController]
[Route("[controller]")]
public class AgencyDocumentController : TravelAgencyController
{
    private readonly IAgencyService _agencyService;

    private readonly IQueryEntity<AgencyDocument> _query;

    public AgencyDocumentController(IAgencyService agencyService, IQueryEntity<AgencyDocument> query)
    {
        _agencyService = agencyService;
        _query = query;
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Get(ODataQueryOptions<AgencyDocument> options)
    {
        var user = CurrentUser!;
        return OdataResponse(await _query.Get(user), options);
    }

    [HttpPost]
    [AllowUnapprovedAgency]
    [AllowAnonymous]
    [EnableRateLimiting(ProgramServices.AuthRateLimit)]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] AgencyDocumentRequest request)
    {
        return ToCreated(await _agencyService.UploadDocument(request));
    }
}
