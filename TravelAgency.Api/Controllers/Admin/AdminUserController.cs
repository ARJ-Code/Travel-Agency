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
public class AdminUserController : TravelAgencyController
{
    private readonly IAccountAdminService _accountAdminService;

    private readonly IQueryEntity<AdminUser> _query;

    public AdminUserController(IAccountAdminService accountAdminService, IQueryEntity<AdminUser> query)
    {
        _accountAdminService = accountAdminService;
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<AdminUser> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    public async Task<IActionResult> Export(ODataQueryOptions<AdminUser> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "users", personalData: true);

    [HttpGet("{key}")]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<AdminUser> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _accountAdminService.SetUserActive(id, request.IsActive!.Value, user));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] AdminUserRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _accountAdminService.UpdateUser(id, request, user));
    }

    [HttpPost("{id}/password")]
    public async Task<IActionResult> SetPassword(Guid id, [FromBody] AdminPasswordRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _accountAdminService.SetUserPassword(id, request, user));
    }
}
