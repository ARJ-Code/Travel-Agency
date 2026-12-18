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
public class ExcursionController : TravelAgencyController
{
    private readonly IExcursionService _excursionService;

    private readonly IQueryEntity<Excursion> _query;

    private readonly ICatalogActivationService<Excursion> _activation;

    public ExcursionController(IExcursionService excursionService, IQueryEntity<Excursion> query,
        ICatalogActivationService<Excursion> activation)
    {
        _excursionService = excursionService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<Excursion> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<Excursion> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "excursions");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Excursion> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> CreateExcursion([FromBody] ExcursionRequest excursion)
    {
        var user = CurrentUser;
        return ToCreated(await _excursionService.CreateExcursion(excursion, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateExcursion(Guid id, [FromBody] ExcursionRequest excursion)
    {
        var user = CurrentUser;
        return ToResponse(await _excursionService.UpdateExcursion(id, excursion, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteExcursion(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _excursionService.DeleteExcursion(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}