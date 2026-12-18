using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Payments;

namespace TravelAgency.Logic.Payments;

// What a feature does with the events of its payments (PaymentPurposes): confirm a reserve, activate an
// agency... It must be idempotent: the client confirms too, and Stripe may repeat an event.
public interface IPaymentEventHandler
{
    string Purpose { get; }

    Task Handle(PaymentEvent paymentEvent);
}

public interface IPaymentWebhookService
{
    Task<ApiResponse> Handle(string payload, string? signature);
}

// The webhook of Stripe: verifies the event, ignores the ones already handled, keeps the refunds of the
// payments up to date and gives the events of a PaymentIntent to the handler of its purpose.
public class PaymentWebhookService : IPaymentWebhookService
{
    private readonly TravelAgencyContext _context;
    private readonly IEnumerable<IPaymentEventHandler> _handlers;
    private readonly StripeOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<PaymentWebhookService> _logger;

    public PaymentWebhookService(TravelAgencyContext context, IEnumerable<IPaymentEventHandler> handlers,
        IOptions<StripeOptions> options, TimeProvider time, ILogger<PaymentWebhookService> logger)
    {
        _context = context;
        _handlers = handlers;
        _options = options.Value;
        _time = time;
        _logger = logger;
    }

    public async Task<ApiResponse> Handle(string payload, string? signature)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
            return new BadRequest(Messages.PaymentsNotConfigured);

        if (!StripeWebhook.VerifySignature(payload, signature, _options.WebhookSecret, _options.WebhookTolerance,
                _time.GetUtcNow()))
            return new BadRequest(Messages.InvalidWebhookSignature);

        var paymentEvent = StripeWebhook.Parse(payload);
        if (paymentEvent is null) return new BadRequest(Messages.InvalidWebhookSignature);

        if (await _context.ProcessedWebhookEvents.AnyAsync(e => e.Id == paymentEvent.Id))
        {
            _logger.LogInformation("Stripe event {EventId} ({EventType}) already handled", paymentEvent.Id,
                paymentEvent.Type);
            return new ApiResponse();
        }

        if (paymentEvent.Type == "charge.refunded") await Refunded(paymentEvent);

        var handler = _handlers.FirstOrDefault(h => h.Purpose == paymentEvent.Purpose);
        if (handler is not null) await handler.Handle(paymentEvent);

        _context.ChangeTracker.Clear();
        _context.ProcessedWebhookEvents.Add(new ProcessedWebhookEvent(paymentEvent.Id, paymentEvent.Type));
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // the same event delivered twice at the same time: the other delivery recorded it
        }

        _logger.LogInformation("Stripe event {EventId} ({EventType}) of payment {PaymentId} handled", paymentEvent.Id,
            paymentEvent.Type, paymentEvent.PaymentId);
        return new ApiResponse();
    }

    // a refund made in Stripe (or the confirmation of one made by the API, #15)
    private async Task Refunded(PaymentEvent paymentEvent)
    {
        if (paymentEvent.PaymentId is null) return;

        var payment = await _context.Payments.FirstOrDefaultAsync(p => p.ProviderPaymentId == paymentEvent.PaymentId);
        if (payment is null || paymentEvent.AmountRefunded <= payment.RefundedAmount) return;

        payment.RefundedAmount = paymentEvent.AmountRefunded;
        payment.Status = payment.RefundedAmount >= payment.Price ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        await _context.SaveChangesAsync();
    }
}
