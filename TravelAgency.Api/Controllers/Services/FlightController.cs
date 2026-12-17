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
public class FlightController : TravelAgencyController
{
    private readonly IFlightService _flightService;

    private readonly IQueryEntity<Flight> _query;

    private readonly ICatalogActivationService<Flight> _activation;

    public FlightController(IFlightService flightService, IQueryEntity<Flight> query,
        ICatalogActivationService<Flight> activation)
    {
        _flightService = flightService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<Flight> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<Flight> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "flights");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Flight> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> CreateFlight([FromBody] FlightRequest flight)
    {
        var user = CurrentUser;
        return ToCreated(await _flightService.CreateFlight(flight, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateFlight(Guid id, [FromBody] FlightRequest flight)
    {
        var user = CurrentUser;
        return ToResponse(await _flightService.UpdateFlight(id, flight, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteFlight(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _flightService.DeleteFlight(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}