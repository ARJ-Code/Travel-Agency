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
public class TouristPlaceController : TravelAgencyController
{
    private readonly IQueryEntity<TouristPlace> _query;

    private readonly ICatalogActivationService<TouristPlace> _activation;
    private readonly ITouristPlaceService _touristPlaceService;

    public TouristPlaceController(ITouristPlaceService touristPlaceService, IQueryEntity<TouristPlace> query,
        ICatalogActivationService<TouristPlace> activation)
    {
        _touristPlaceService = touristPlaceService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<TouristPlace> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<TouristPlace> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "tourist-places");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<TouristPlace> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPost]
    public async Task<IActionResult> CreateTouristPlace([FromBody] TouristPlaceRequest touristPlace)
    {
        var user = CurrentUser;
        return ToCreated(await _touristPlaceService.CreateTouristPlace(touristPlace, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTouristPlace(Guid id, [FromBody] TouristPlaceRequest touristPlace)
    {
        var user = CurrentUser;
        return ToResponse(await _touristPlaceService.UpdateTouristPlace(id, touristPlace, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTouristPlace(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _touristPlaceService.DeleteTouristPlace(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}