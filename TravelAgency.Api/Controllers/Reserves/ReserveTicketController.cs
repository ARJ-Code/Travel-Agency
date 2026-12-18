using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Documents;
using TravelAgency.Logic.Reserves;

namespace TravelAgency.Api.Controllers.Reserves;

[ApiController]
[Route("[controller]")]
public class ReserveTicketController : TravelAgencyController
{
    private readonly IQueryEntity<ReserveTicket> _query;
    private readonly IReserveService<ReserveTicket, PaymentTicket> _reserveTicketService;

    public ReserveTicketController
        (IReserveService<ReserveTicket, PaymentTicket> reserveTicketService, IQueryEntity<ReserveTicket> query)
    {
        _reserveTicketService = reserveTicketService;
        _query = query;
    }

    [HttpGet]
    [Authorize(Policy = Policies.ReserveTouristAgency)]
    public async Task<IActionResult> Get(ODataQueryOptions<ReserveTicket> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    [Authorize(Policy = Policies.ReserveTouristAgency)]
    public async Task<IActionResult> Export(ODataQueryOptions<ReserveTicket> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "counter-reserves", personalData: true);

    // the people of a reserve, as CSV or Excel
    [HttpGet("{id}/people/export")]
    [Authorize(Policy = Policies.ReserveTouristAgency)]
    public async Task<IActionResult> PeopleExport(Guid id, [FromQuery] ExportRequest export) =>
        await ExportPeople(await _query.Get(CurrentUser), id, export);

    [HttpGet("{key}")]
    [Authorize(Policy = Policies.ReserveTouristAgency)]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<ReserveTicket> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    [Authorize(Policy = Policies.AgencyEmployee)]
    public async Task<IActionResult> CreateReserveTicket([FromBody] ReserveTicketRequest reserveTicket)
    {
        var user = CurrentUser;
        return ToCreated(await _reserveTicketService.CreateReserve(reserveTicket, user!));
    }

    // by its tourist (the refund of the policy) or by the admin or a manager of its agency (any amount, all
    // by default): the places go back to the offers and the payment is refunded
    [HttpPost("{id}/cancel")]
    [Authorize(Policy = Policies.AgencyManager)]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelReserveRequest? request,
        [FromServices] ICancellationService cancellations)
    {
        return ToResponse(await cancellations.CancelTicket(id, request ?? new CancelReserveRequest(), CurrentUser!));
    }

    // the receipt (PDF) of a confirmed or cancelled reserve: its tourist and its agency
    [HttpGet("{id}/receipt")]
    [Authorize(Policy = Policies.Agency)]
    public async Task<IActionResult> Receipt(Guid id, [FromServices] IDocumentService documents)
    {
        return ToFile(await documents.ReserveReceipt(id, CurrentUser!));
    }

    // the ticket (PDF) with the QR code that the agency checks
    [HttpGet("{id}/ticket")]
    [Authorize(Policy = Policies.Agency)]
    public async Task<IActionResult> Ticket(Guid id, [FromServices] IDocumentService documents)
    {
        return ToFile(await documents.Ticket(id, CurrentUser!));
    }

    // the token of the QR, for a client that draws it
    [HttpGet("{id}/ticket/token")]
    [Authorize(Policy = Policies.Agency)]
    public async Task<IActionResult> TicketToken(Guid id, [FromServices] IDocumentService documents)
    {
        return ToResponse(await documents.TicketToken(id, CurrentUser!));
    }
}
