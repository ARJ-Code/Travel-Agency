using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Logic.Request;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Audit;

namespace TravelAgency.Api.Controllers.Audit;

// The audit log, newest first with $orderby=createdAt desc; filters by action, userId, targetType,
// targetId and createdAt.
[ApiController]
[Route("[controller]")]
[Authorize]
public class AdminAuditController : TravelAgencyController
{
    private readonly IQueryEntity<AuditEntry> _query;

    public AdminAuditController(IQueryEntity<AuditEntry> query)
    {
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<AuditEntry> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    public async Task<IActionResult> Export(ODataQueryOptions<AuditEntry> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "audit", personalData: false);

    [HttpGet("{key}")]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<AuditEntry> options)
    {
        var user = CurrentUser!;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }
}
