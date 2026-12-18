using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Services;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.App)]
public class CityController : TravelAgencyController
{
    private readonly ICityService _cityService;

    private readonly IQueryEntity<City> _query;

    private readonly ICatalogActivationService<City> _activation;

    public CityController(ICityService cityService, IQueryEntity<City> query,
        ICatalogActivationService<City> activation)
    {
        _cityService = cityService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<City> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<City> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "cities");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<City> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> CreateFacility([FromBody] CityRequest city)
    {
        var user = CurrentUser;
        return ToCreated(await _cityService.CreateCity(city, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateFacility(Guid id, [FromBody] CityRequest city)
    {
        var user = CurrentUser;
        return ToResponse(await _cityService.UpdateCity(id, city, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteFacility(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _cityService.DeleteCity(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}