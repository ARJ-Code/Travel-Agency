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
public class FacilityController : TravelAgencyController
{
    private readonly IFacilityService _facilityService;

    private readonly IQueryEntity<Facility> _query;

    private readonly ICatalogActivationService<Facility> _activation;

    public FacilityController(IFacilityService facilityService, IQueryEntity<Facility> query,
        ICatalogActivationService<Facility> activation)
    {
        _facilityService = facilityService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<Facility> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<Facility> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "facilities");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Facility> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> CreateFacility([FromBody] FacilityRequest facility)
    {
        var user = CurrentUser;
        return ToCreated(await _facilityService.CreateFacility(facility, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateFacility(Guid id, [FromBody] FacilityRequest facility)
    {
        var user = CurrentUser;
        return ToResponse(await _facilityService.UpdateFacility(id, facility, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteFacility(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _facilityService.DeleteFacility(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}