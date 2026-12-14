using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Offers;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.AgencyManager)]
public class FlightOfferController : TravelAgencyController
{
    private readonly IOfferService<FlightOffer> _flightOfferService;

    private readonly IQueryEntity<FlightOffer> _query;

    public FlightOfferController(IOfferService<FlightOffer> flightOfferService, IQueryEntity<FlightOffer> query)
    {
        _flightOfferService = flightOfferService;
        _query = query;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<FlightOffer> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<FlightOffer> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> CreateFlightOffer([FromBody] FlightOfferRequest flightOffer)
    {
        var user = CurrentUser;
        return ToResponse(await _flightOfferService.CreateOffer(flightOffer, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateFlightOffer(Guid id, [FromBody] FlightOfferRequest flightOffer)
    {
        var user = CurrentUser;
        return ToResponse(await _flightOfferService.UpdateOffer(id, flightOffer, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteFlightOffer(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _flightOfferService.DeleteOffer(id, user!));
    }
}