using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.Logic.Documents;

namespace TravelAgency.Api.Controllers.Reserves;

// The users of an agency check the QR of a ticket of one of its reserves, and mark it used
[ApiController]
[Route("tickets")]
[Authorize(Policy = Policies.Agency)]
public class TicketsController : TravelAgencyController
{
    private readonly IDocumentService _documents;

    public TicketsController(IDocumentService documents)
    {
        _documents = documents;
    }

    [HttpPost("check")]
    public async Task<IActionResult> Check([FromBody] TicketCheckRequest request)
    {
        return ToResponse(await _documents.Check(request, CurrentUser!));
    }
}
