using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TravelAgency.Api.Core;
using TravelAgency.Logic.Payments;

namespace TravelAgency.Api.Controllers.Payments;

// The events of the payment provider. Stripe signs each one (Stripe-Signature), so it needs no session.
[ApiController]
[Route("webhooks")]
[AllowAnonymous]
public class WebhooksController : TravelAgencyController
{
    private readonly IPaymentWebhookService _webhookService;

    public WebhooksController(IPaymentWebhookService webhookService)
    {
        _webhookService = webhookService;
    }

    // the raw body: the signature is computed over its exact bytes
    [HttpPost("stripe")]
    public async Task<IActionResult> Stripe()
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync();

        return ToResponse(await _webhookService.Handle(payload, Request.Headers[StripeWebhook.SignatureHeader]));
    }
}

// The public configuration of the payments for the client (the publishable key of Stripe)
[ApiController]
[Route("payments")]
[AllowAnonymous]
public class PaymentsController : TravelAgencyController
{
    private readonly StripeOptions _options;

    public PaymentsController(IOptions<StripeOptions> options)
    {
        _options = options.Value;
    }

    [HttpGet("config")]
    public IActionResult Config() => Ok(new { publishableKey = _options.PublishableKey });
}
