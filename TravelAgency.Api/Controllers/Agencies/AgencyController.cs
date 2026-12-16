using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Api.Infrastructure;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Agencies;
using TravelAgency.Logic.Settlements;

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

    // the balance of the agency with the platform (#16): what is not settled, the settlements to pay or to
    // be paid, the payout account and the commissions
    [HttpGet("me/balance")]
    [Authorize(Policy = Policies.AgencyManager)]
    public async Task<IActionResult> Balance([FromServices] ISettlementService settlements)
    {
        return ToResponse(await settlements.Balance(CurrentUser!));
    }

    // the receipt (PDF) of the registration fee paid
    [HttpGet("me/fee/receipt")]
    [Authorize(Policy = Policies.AgencyManager)]
    public async Task<IActionResult> FeeReceipt([FromServices] TravelAgency.Logic.Documents.IDocumentService documents)
    {
        return ToFile(await documents.FeeReceipt(CurrentUser!));
    }

    // to be settled before the end of the month: a user of the app settles it
    [HttpPost("me/settlements/request")]
    [Authorize(Roles = Roles.AdminAgency)]
    public async Task<IActionResult> RequestSettlement([FromServices] ISettlementService settlements)
    {
        return ToResponse(await settlements.Request(CurrentUser!));
    }

    // a settlement the agency owes, paid with Stripe.js and confirmed (also when it is overdue)
    [HttpPost("me/settlements/{id}/payment")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> SettlementPayment(Guid id, [FromBody] AgencyPaymentRequest? request,
        [FromServices] ISettlementService settlements)
    {
        return ToResponse(await settlements.CreateCharge(id, CurrentUser!, request ?? new AgencyPaymentRequest()));
    }

    // the payment methods the agency saved for its fee and its settlements (its admin)
    [HttpGet("me/payment-methods")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> PaymentMethods([FromServices] AgencyPaymentMethods methods)
    {
        return ToResponse(await methods.List(CurrentUser!));
    }

    [HttpDelete("me/payment-methods/{id}")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> DeletePaymentMethod(Guid id, [FromServices] AgencyPaymentMethods methods)
    {
        return ToResponse(await methods.Delete(id, CurrentUser!));
    }

    [HttpPost("me/payment-methods/{id}/default")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> SetDefaultPaymentMethod(Guid id, [FromServices] AgencyPaymentMethods methods)
    {
        return ToResponse(await methods.SetDefault(id, CurrentUser!));
    }

    [HttpPost("me/settlements/{id}/confirm")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> ConfirmSettlement(Guid id, [FromServices] ISettlementService settlements)
    {
        return ToResponse(await settlements.ConfirmCharge(id, CurrentUser!));
    }

    // where the platform pays the agency: read by its admin and managers, changed by its admin (password)
    [HttpGet("me/payout-account")]
    [Authorize(Policy = Policies.AgencyManager)]
    public async Task<IActionResult> PayoutAccount([FromServices] IPayoutAccountService accounts)
    {
        return ToResponse(await accounts.GetOwn(CurrentUser!));
    }

    [HttpPut("me/payout-account")]
    [Authorize(Roles = Roles.AdminAgency)]
    [AllowUnapprovedAgency]
    public async Task<IActionResult> SetPayoutAccount([FromBody] PayoutAccountRequest request,
        [FromServices] IPayoutAccountService accounts)
    {
        return ToResponse(await accounts.SetOwn(request, CurrentUser!));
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
    public async Task<IActionResult> FeePayment([FromBody] AgencyPaymentRequest? request)
    {
        return ToResponse(await _feePayments.CreatePayment(CurrentUser!, request ?? new AgencyPaymentRequest()));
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
