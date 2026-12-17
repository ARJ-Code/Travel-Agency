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
using TravelAgency.Logic.Settlements;

namespace TravelAgency.Api.Controllers.Admin;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.App)]
public class AdminAgencyController : TravelAgencyController
{
    private readonly IAccountAdminService _accountAdminService;

    private readonly IAgencyService _agencyService;

    private readonly IQueryEntity<AdminAgency> _query;

    public AdminAgencyController(IAccountAdminService accountAdminService, IAgencyService agencyService,
        IQueryEntity<AdminAgency> query)
    {
        _accountAdminService = accountAdminService;
        _agencyService = agencyService;
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<AdminAgency> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    public async Task<IActionResult> Export(ODataQueryOptions<AdminAgency> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "agencies", personalData: false);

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

    // only AdminApp: every field of the profile
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] AdminAgencyRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.Update(id, request, user));
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(Guid id)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.Approve(id, user));
    }

    [HttpPost("{id}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] AgencyRejectRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.Reject(id, request, user));
    }

    // settles the agency now (its request, or whenever the app decides)
    [HttpPost("{id}/settlements")]
    public async Task<IActionResult> Settle(Guid id, [FromServices] ISettlementService settlements)
    {
        return ToResponse(await settlements.SettleAgency(id, CurrentUser!));
    }

    // the payout account of the agency, to make its transfers
    [HttpGet("{id}/payout-account")]
    public async Task<IActionResult> PayoutAccount(Guid id, [FromServices] IPayoutAccountService accounts)
    {
        return ToResponse(await accounts.Get(id));
    }

    // the admin of the app accepts an account whose holder is not the legal name of the agency
    [HttpPost("{id}/payout-account/verify")]
    [Authorize(Roles = Roles.AdminApp)]
    public async Task<IActionResult> VerifyPayoutAccount(Guid id, [FromServices] IPayoutAccountService accounts)
    {
        return ToResponse(await accounts.Verify(id, CurrentUser!));
    }
}
