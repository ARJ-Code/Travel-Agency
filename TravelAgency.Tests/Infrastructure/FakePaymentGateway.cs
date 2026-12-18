using System.Collections.Concurrent;
using TravelAgency.Logic.Core;

namespace TravelAgency.Tests.Infrastructure;

// Stripe in memory: payments start pending and a test decides how they end (Succeed, Fail), like the
// payer would in Stripe.js. Shared by every test, so each one uses the ids it created.
public class FakePaymentGateway : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, GatewayPayment> _payments = new();
    private readonly ConcurrentDictionary<string, GatewayPaymentMethod> _methods = new();

    public ConcurrentBag<(string PaymentId, decimal? Amount)> Refunds { get; } = new();

    public ConcurrentBag<string> Detached { get; } = new();

    // the next payment created with this method fails at once (a declined card)
    public const string DeclinedMethod = "pm_declined";

    // Stripe cannot be reached (a test sets it and puts it back)
    public bool Unavailable { get; set; }

    public Task<GatewayPayment> CreatePayment(CreatePaymentRequest request)
    {
        if (Unavailable) throw new PaymentGatewayException("Stripe is not available");
        var id = $"pi_fake_{Guid.NewGuid():N}";
        var status = request.PaymentMethodId switch
        {
            DeclinedMethod => GatewayPaymentStatus.Failed,
            // a saved method is charged at once
            not null => GatewayPaymentStatus.Succeeded,
            _ => GatewayPaymentStatus.Pending
        };
        var payment = new GatewayPayment(id, $"{id}_secret_fake", status, request.Amount, request.Currency,
            request.Metadata, request.PaymentMethodId, request.CustomerId,
            status == GatewayPaymentStatus.Failed ? "Your card was declined." : null);
        _payments[id] = payment;
        CreatedRequests[id] = request;
        return Task.FromResult(payment);
    }

    public ConcurrentDictionary<string, CreatePaymentRequest> CreatedRequests { get; } = new();

    public Task<GatewayPayment> GetPayment(string id) =>
        _payments.TryGetValue(id, out var payment)
            ? Task.FromResult(payment)
            : throw new PaymentGatewayException($"No such payment_intent: '{id}'");

    public Task CancelPayment(string id)
    {
        if (_payments.TryGetValue(id, out var payment) && payment.Status != GatewayPaymentStatus.Succeeded)
            _payments[id] = payment with { Status = GatewayPaymentStatus.Canceled };
        return Task.CompletedTask;
    }

    public Task<GatewayRefund> Refund(string paymentId, decimal? amount, string currency)
    {
        var payment = _payments[paymentId];
        Refunds.Add((paymentId, amount));
        return Task.FromResult(new GatewayRefund($"re_fake_{Guid.NewGuid():N}", amount ?? payment.Amount));
    }

    public Task<string> CreateCustomer(string name, string email) => Task.FromResult($"cus_fake_{Guid.NewGuid():N}");

    public Task<GatewayPaymentMethod> GetPaymentMethod(string id) =>
        _methods.TryGetValue(id, out var method)
            ? Task.FromResult(method)
            : Task.FromResult(new GatewayPaymentMethod(id, "card", "Visa ···· 4242", null));

    public Task DetachPaymentMethod(string id)
    {
        Detached.Add(id);
        return Task.CompletedTask;
    }

    // the payer paid in Stripe.js, with this method if given
    public GatewayPayment Succeed(string id, string? paymentMethodId = null) =>
        _payments[id] = _payments[id] with
        {
            Status = GatewayPaymentStatus.Succeeded,
            PaymentMethodId = paymentMethodId ?? _payments[id].PaymentMethodId
        };

    public GatewayPayment Fail(string id) =>
        _payments[id] = _payments[id] with
        {
            Status = GatewayPaymentStatus.Failed, FailureMessage = "Your card was declined."
        };

    public GatewayPayment Payment(string id) => _payments[id];

    // the payment created for something (the reference in its metadata: a reserve, an agency...)
    public string IdFor(Guid reference) =>
        CreatedRequests.Single(r => r.Value.Metadata.GetValueOrDefault("reference") == reference.ToString()).Key;

    public void AddPaymentMethod(GatewayPaymentMethod method) => _methods[method.Id] = method;
}
