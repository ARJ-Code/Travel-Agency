using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Api.Infrastructure;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Agencies;

namespace TravelAgency.Api.Controllers.Agencies;

// The profile of the agency of the current user (/Agency/me) and the public profile of any approved
// agency (/Agency/{id}; its offers are the OData lists filtered by agencyId)
[ApiController]
[Route("[controller]")]
public class AgencyController : TravelAgencyController
{
    private readonly IAgencyService _agencyService;
    private readonly IAgencyFeePaymentService _feePayments;

    public AgencyController(IAgencyService agencyService, IAgencyFeePaymentService feePayments)
    {
        _agencyService = agencyService;
        _feePayments = feePayments;
    }

    [HttpGet("me")]
    [Authorize(Policy = Policies.Agency)]
    public async Task<IActionResult> GetOwn()
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.GetOwn(user));
    }

    [HttpPut("me")]
    [Authorize(Policy = Policies.AgencyManager)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> UpdateOwn([FromBody] AgencyContactRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.UpdateOwn(request, user));
    }

    // documents uploaded with POST /AgencyDocument, for the review of an agency not approved yet
    [HttpPost("me/documents")]
    [Authorize(Policy = Policies.AgencyManager)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> AttachDocuments([FromBody] AgencyDocumentsRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.AttachDocuments(request, user));
    }

    // a rejected agency, fixed, waits for a new review
    [HttpPost("me/resubmit")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> Resubmit()
    {
        var user = CurrentUser!;
        return ToResponse(await _agencyService.Resubmit(user));
    }

    // the cancellation policy of the new reserves of the agency (no steps: the one of the platform)
    [HttpPut("me/cancellation-policy")]
    [Authorize(Policy = Policies.AgencyManager)]
    public async Task<IActionResult> SetCancellationPolicy([FromBody] CancellationPolicyRequest request)
    {
        return ToResponse(await _agencyService.SetCancellationPolicy(request, CurrentUser!));
    }

    // an approved agency pays its registration fee with Stripe.js and confirms it; then it works at once
    [HttpPost("me/fee/payment")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> FeePayment()
    {
        return ToResponse(await _feePayments.CreatePayment(CurrentUser!));
    }

    [HttpPost("me/fee/confirm")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> ConfirmFee()
    {
        var user = CurrentUser!;
        return ToResponse(await _feePayments.Confirm(user, () => _agencyService.GetOwn(user)));
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublic(Guid id)
    {
        return ToResponse(await _agencyService.GetPublic(id));
    }
}
