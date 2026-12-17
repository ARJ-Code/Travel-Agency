using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Auth;

[ApiController]
[Route("[controller]")]
[Authorize(Roles = Roles.AdminAgency)]
public class UserAgencyController : TravelAgencyController
{
    private readonly IAuthenticationService _authService;

    private readonly IAgencyUserService _agencyUsers;

    private readonly IQueryEntity<UserAgency> _query;

    public UserAgencyController(IAuthenticationService authService, IAgencyUserService agencyUsers,
        IQueryEntity<UserAgency> query)
    {
        _authService = authService;
        _agencyUsers = agencyUsers;
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<UserAgency> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    public async Task<IActionResult> Export(ODataQueryOptions<UserAgency> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "agency-users", personalData: true);

    [HttpGet("{key}")]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<UserAgency> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPost]
    public async Task<IActionResult> RegisterUser([FromBody] RegisterUserAgencyRequest request)
    {
        var user = CurrentUser!;
        return ToCreated(await _authService.RegisterUserAgency(request, user));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(Guid id)
    {
        var user = CurrentUser!;
        return ToResponse(await _authService.RemoveUserAgency(id, user));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyUsers.SetActive(id, request.IsActive!.Value, user));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UserAgencyRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyUsers.Update(id, request, user));
    }

    [HttpPost("{id}/password")]
    public async Task<IActionResult> SetPassword(Guid id, [FromBody] AdminPasswordRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyUsers.SetPassword(id, request, user));
    }
}
