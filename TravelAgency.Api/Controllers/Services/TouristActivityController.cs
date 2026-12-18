using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Services;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Services;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.App)]
public class TouristActivityController : TravelAgencyController
{
    private readonly IQueryEntity<TouristActivity> _query;

    private readonly ICatalogActivationService<TouristActivity> _activation;
    private readonly ITouristActivityService _touristActivityService;

    public TouristActivityController(ITouristActivityService touristActivityService,
        IQueryEntity<TouristActivity> query,
        ICatalogActivationService<TouristActivity> activation)
    {
        _touristActivityService = touristActivityService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<TouristActivity> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<TouristActivity> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "tourist-activities");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<TouristActivity> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPost]
    public async Task<IActionResult> CreateTouristActivity([FromBody] TouristActivityRequest touristActivity)
    {
        var user = CurrentUser;
        return ToCreated(await _touristActivityService.CreateTouristActivity(touristActivity, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTouristActivity(Guid id, [FromBody] TouristActivityRequest touristActivity)
    {
        var user = CurrentUser;
        return ToResponse(await _touristActivityService.UpdateTouristActivity(id, touristActivity, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTouristActivity(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _touristActivityService.DeleteTouristActivity(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}