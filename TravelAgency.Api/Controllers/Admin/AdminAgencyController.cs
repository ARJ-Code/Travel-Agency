using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.DataBase.Queries.Admin;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Admin;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.App)]
public class AdminAgencyController : TravelAgencyController
{
    private readonly IAccountAdminService _accountAdminService;

    private readonly IQueryEntity<AdminAgency> _query;

    public AdminAgencyController(IAccountAdminService accountAdminService, IQueryEntity<AdminAgency> query)
    {
        _accountAdminService = accountAdminService;
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<AdminAgency> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    [HttpGet("{key}")]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<AdminAgency> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _accountAdminService.SetAgencyActive(id, request.IsActive!.Value, user));
    }
}
