using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;
using TravelAgency.Logic.Settlements;

namespace TravelAgency.Api.Controllers.Settlements;

// The settlements of the agencies (#16): an agency reads its own, the app every one and records the
// transfers of the payouts
[ApiController]
[Route("[controller]")]
public class SettlementController : TravelAgencyController
{
    private readonly IQueryEntity<Settlement> _query;
    private readonly ISettlementService _settlements;

    public SettlementController(IQueryEntity<Settlement> query, ISettlementService settlements)
    {
        _query = query;
        _settlements = settlements;
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Get(ODataQueryOptions<Settlement> options)
    {
        return OdataResponse(await _query.Get(CurrentUser), options);
    }

    [HttpGet("export")]
    [Authorize]
    public async Task<IActionResult> Export(ODataQueryOptions<Settlement> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "settlements");

    [HttpGet("{key}")]
    [Authorize]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Settlement> options)
    {
        return OdataSingleResponse(await _query.Get(CurrentUser), options, s => s.Id == key);
    }

    // the receipt (PDF) of a settlement: its agency and the app
    [HttpGet("{id}/receipt")]
    [Authorize]
    public async Task<IActionResult> Receipt(Guid id, [FromServices] TravelAgency.Logic.Documents.IDocumentService documents)
    {
        return ToFile(await documents.SettlementReceipt(id, CurrentUser!));
    }

    // the transfer the platform made to the payout account of the agency
    [HttpPost("{id}/paid")]
    [Authorize(Policy = Policies.App)]
    public async Task<IActionResult> Paid(Guid id, [FromBody] SettlementPaidRequest request)
    {
        return ToResponse(await _settlements.MarkPaid(id, request, CurrentUser!));
    }
}

// The movements of the balance of the agencies: the sales and refunds with the commission of the platform
[ApiController]
[Route("[controller]")]
[Authorize]
public class LedgerController : TravelAgencyController
{
    private readonly IQueryEntity<LedgerEntry> _query;

    public LedgerController(IQueryEntity<LedgerEntry> query)
    {
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<LedgerEntry> options)
    {
        return OdataResponse(await _query.Get(CurrentUser), options);
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(ODataQueryOptions<LedgerEntry> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "ledger");
}
