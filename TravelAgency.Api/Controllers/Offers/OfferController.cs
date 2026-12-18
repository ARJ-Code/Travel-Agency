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

// The endpoints of every kind of offer (/HotelOffer, /ExcursionOffer, /FlightOffer): anyone reads
// them, the admins and managers of the agency write them.
[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.AgencyManager)]
public abstract class OfferController<TOffer, TRequest> : TravelAgencyController
    where TOffer : Offer where TRequest : OfferRequest<TOffer>
{
    private readonly IOfferService<TOffer> _offerService;

    private readonly IQueryEntity<TOffer> _query;

    protected OfferController(IOfferService<TOffer> offerService, IQueryEntity<TOffer> query)
    {
        _offerService = offerService;
        _query = query;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<TOffer> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<TOffer> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, typeof(TOffer).Name.Replace("Offer", "").ToLowerInvariant() + "-offers", personalData: false);

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<TOffer> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TRequest offer)
    {
        var user = CurrentUser;
        return ToCreated(await _offerService.CreateOffer(offer, user!));
    }

    [HttpPost("{id}/republish")]
    public async Task<IActionResult> Republish(Guid id, [FromBody] RepublishOfferRequest request) =>
        ToCreated(await _offerService.Republish(id, request, CurrentUser!));

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] TRequest offer)
    {
        var user = CurrentUser;
        return ToResponse(await _offerService.UpdateOffer(id, offer, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _offerService.DeleteOffer(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _offerService.SetActive(id, request.IsActive!.Value, user!));
    }
}
