using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Settlements;

namespace TravelAgency.Api.Controllers.Settings;

// The settings of the platform: the registration fee of agencies (public, to show it when registering),
// changed by the admin of the app, with its history for the users of the app
[ApiController]
[Route("[controller]")]
public class SettingsController : TravelAgencyController
{
    private readonly ISettingsService _settingsService;

    private readonly IQueryEntity<AgencyFee> _fees;

    public SettingsController(ISettingsService settingsService, IQueryEntity<AgencyFee> fees)
    {
        _settingsService = settingsService;
        _fees = fees;
    }

    [HttpGet("agency-fee")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAgencyFee()
    {
        return ToResponse(await _settingsService.GetAgencyFee());
    }

    // the cancellation policy of the agencies without their own
    [HttpGet("cancellation-policy")]
    [AllowAnonymous]
    public IActionResult GetCancellationPolicy([FromServices] Microsoft.Extensions.Options.IOptions<PlatformOptions> platform)
    {
        return Ok(platform.Value.DefaultCancellationPolicy());
    }

    [HttpPut("agency-fee")]
    [Authorize(Roles = Roles.AdminApp)]
    public async Task<IActionResult> SetAgencyFee([FromBody] AgencyFeeRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _settingsService.SetAgencyFee(request, user));
    }

    // newest first with $orderby=from desc
    [HttpGet("agency-fee/history")]
    [Authorize(Policy = Policies.App)]
    public async Task<IActionResult> GetAgencyFeeHistory(ODataQueryOptions<AgencyFee> options)
    {
        var user = CurrentUser!;
        return OdataResponse(await _fees.Get(user), options);
    }

    // the commissions of the platform (percent) on online and counter sales (#16)
    [HttpGet("commission-rates")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCommissionRates([FromServices] ICommissionRateService rates)
    {
        return ToResponse(await rates.Get());
    }

    [HttpPut("commission-rates")]
    [Authorize(Roles = Roles.AdminApp)]
    public async Task<IActionResult> SetCommissionRates([FromBody] CommissionRatesRequest request,
        [FromServices] ICommissionRateService rates)
    {
        return ToResponse(await rates.Set(request, CurrentUser!));
    }

    [HttpGet("commission-rates/history")]
    [Authorize(Policy = Policies.App)]
    public async Task<IActionResult> GetCommissionRateHistory(ODataQueryOptions<CommissionRate> options,
        [FromServices] IQueryEntity<CommissionRate> history)
    {
        return OdataResponse(await history.Get(CurrentUser), options);
    }
}
