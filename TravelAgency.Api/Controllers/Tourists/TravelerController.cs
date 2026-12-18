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

namespace TravelAgency.Api.Controllers.Tourists;

// the travelers saved by the tourist of the token
[ApiController]
[Route("[controller]")]
[Authorize(Roles = Roles.Tourist)]
public class TravelerController : TravelAgencyController
{
    private readonly ITouristService _touristService;

    private readonly IQueryEntity<Traveler> _query;

    public TravelerController(ITouristService touristService, IQueryEntity<Traveler> query)
    {
        _touristService = touristService;
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<Traveler> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(ODataQueryOptions<Traveler> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "travelers", personalData: true);

    [HttpGet("{key}")]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Traveler> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UserIdentityRequest request)
    {
        var user = CurrentUser!;
        return ToCreated(await _touristService.CreateTraveler(request, user));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UserIdentityRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _touristService.UpdateTraveler(id, request, user));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var user = CurrentUser!;
        return ToResponse(await _touristService.DeleteTraveler(id, user));
    }
}
