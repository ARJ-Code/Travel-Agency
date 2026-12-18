using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Reserves;

// What happens when a confirmed reserve is cancelled: its places go back to the offers, and its payment is
// refunded (with Stripe, or recorded at the counter) and adjusts the balance of its agency (#16)
public interface IReserveCancellationListener
{
    Task Cancelled(Reserve reserve, Payment payment, decimal refund);
}

public interface ICancellationService
{
    Task<ApiResponse<CancellationPreviewResponse>> Preview(Guid id, UserBasic user);

    // an online reserve: by its tourist (the policy) or by its agency (any amount)
    Task<ApiResponse<CancellationResponse>> CancelTourist(Guid id, CancelReserveRequest request, UserBasic user);

    // a counter sale, by its agency: the refund is paid back at the counter
    Task<ApiResponse<CancellationResponse>> CancelTicket(Guid id, CancelReserveRequest request, UserBasic user);
}

public class CancellationService : ICancellationService
{
    private readonly TravelAgencyContext _context;
    private readonly IPaymentGateway _gateway;
    private readonly IEnumerable<IReserveCancellationListener> _listeners;
    private readonly TimeProvider _time;
    private readonly ILogger<CancellationService> _logger;

    public CancellationService(TravelAgencyContext context, IPaymentGateway gateway,
        IEnumerable<IReserveCancellationListener> listeners, TimeProvider time, ILogger<CancellationService> logger)
    {
        _context = context;
        _gateway = gateway;
        _listeners = listeners;
        _time = time;
        _logger = logger;
    }

    public async Task<ApiResponse<CancellationPreviewResponse>> Preview(Guid id, UserBasic user)
    {
        var reserve = await _context.ReserveTourists.AsNoTracking().Include(r => r.Payment).Include(r => r.Offers)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (reserve is null || !await CanSee(reserve, user))
            return new NotFound<CancellationPreviewResponse>(Messages.ReserveNotFound);

        var now = _time.GetUtcNow();
        var reason = Blocked(reserve, now);
        var percent = reason is null ? Percent(reserve, now) : 0;
        return new ApiResponse<CancellationPreviewResponse>(new CancellationPreviewResponse
        {
            CanCancel = reason is null, Reason = reason, RefundPercent = percent,
            RefundAmount = reserve.Status == ReserveStatus.Confirmed ? PolicyRefund(reserve, percent) : 0,
            Currency = reserve.Payment.Currency, StartsAt = reserve.StartsAt, Policy = reserve.CancellationPolicy
        });
    }

    public Task<ApiResponse<CancellationResponse>> CancelTourist(Guid id, CancelReserveRequest request, UserBasic user) =>
        Cancel<ReserveTourist>(id, request, user);

    public Task<ApiResponse<CancellationResponse>> CancelTicket(Guid id, CancelReserveRequest request, UserBasic user) =>
        Roles.IsAgency(user.Role)
            ? Cancel<ReserveTicket>(id, request, user)
            : Task.FromResult<ApiResponse<CancellationResponse>>(new Forbidden<CancellationResponse>(Messages.NoPermission));

    private async Task<ApiResponse<CancellationResponse>> Cancel<T>(Guid id, CancelReserveRequest request, UserBasic user)
        where T : Reserve
    {
        var byAgency = user.Role is Roles.AdminAgency or Roles.ManagerAgency;
        if (!byAgency && user.Role != Roles.Tourist) return new Forbidden<CancellationResponse>(Messages.NoPermission);

        // the payment is locked: its reserves (a checkout) are confirmed, expired and refunded one at a time
        var paymentId = await _context.Reserves.Where(r => r.Id == id).Select(r => (Guid?)r.PaymentId).FirstOrDefaultAsync();
        if (paymentId is null) return new NotFound<CancellationResponse>(Messages.ReserveNotFound);
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Payments\" WHERE \"Id\" = {paymentId} FOR UPDATE");

        var reserve = await _context.Set<T>().Include(r => r.Offers).FirstOrDefaultAsync(r => r.Id == id);
        if (reserve is null || !await CanSee(reserve, user)) return new NotFound<CancellationResponse>(Messages.ReserveNotFound);
        var payment = await _context.Payments.FirstAsync(p => p.Id == reserve.PaymentId);

        var now = _time.GetUtcNow();
        var reason = Blocked(reserve, now);
        if (reason is not null)
            return reserve.Status == ReserveStatus.Cancelled
                ? new Conflict<CancellationResponse>(reason)
                : new BadRequest<CancellationResponse>(reason);

        var refund = 0m;
        if (reserve.Status == ReserveStatus.PendingPayment)
        {
            // not paid yet: its payment is cancelled in Stripe, nothing to give back
            if (payment.ProviderPaymentId is not null)
            {
                try
                {
                    await _gateway.CancelPayment(payment.ProviderPaymentId);
                }
                catch (PaymentGatewayException e)
                {
                    return new BadRequest<CancellationResponse>(e.Message);
                }
            }

            payment.Status = PaymentStatus.Cancelled;

            // the other reserves of its checkout were paid with the same payment: they are cancelled too
            var siblings = await _context.Set<T>().Include(r => r.Offers)
                .Where(r => r.PaymentId == reserve.PaymentId && r.Id != reserve.Id && r.Status == ReserveStatus.PendingPayment)
                .ToListAsync();
            foreach (var sibling in siblings)
            {
                sibling.Status = ReserveStatus.Cancelled;
                sibling.ExpiresAt = null;
                sibling.CancelledAt = now;
                sibling.CancelledById = user.Id;
                sibling.RefundAmount = 0;
                await ReserveService.ReleasePlaces(_context, sibling);
            }
        }
        else
        {
            var refundable = Math.Min(Price(reserve, payment), payment.Price - payment.RefundedAmount);
            refund = byAgency
                ? request.Amount ?? refundable
                : Math.Min(PolicyRefund(reserve, Percent(reserve, now)), refundable);
            if (refund > refundable) return new BadRequest<CancellationResponse>(Messages.RefundTooLarge(refundable.ToString("0.00")));

            if (refund > 0 && payment.Provider == PaymentProviders.Stripe && payment.ProviderPaymentId is not null)
            {
                try
                {
                    await _gateway.Refund(payment.ProviderPaymentId, refund == payment.Price ? null : refund, payment.Currency);
                }
                catch (PaymentGatewayException e)
                {
                    return new BadRequest<CancellationResponse>(e.Message);
                }
            }

            payment.RefundedAmount += refund;
            if (payment.RefundedAmount > 0)
                payment.Status = payment.RefundedAmount >= payment.Price ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        }

        reserve.Status = ReserveStatus.Cancelled;
        reserve.ExpiresAt = null;
        reserve.CancelledAt = now;
        reserve.CancelledById = user.Id;
        reserve.RefundAmount = refund;
        await ReserveService.ReleasePlaces(_context, reserve);
        foreach (var listener in _listeners) await listener.Cancelled(reserve, payment, refund);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Reserve {ReserveId} cancelled by user {UserId}: {Refund} {Currency} given back, {People} places released",
            reserve.Id, user.Id, refund, payment.Currency, reserve.Quantity);

        return new ApiResponse<CancellationResponse>(new CancellationResponse
        {
            Id = reserve.Id, Status = reserve.Status, RefundAmount = refund, Currency = payment.Currency,
            PaymentStatus = payment.Status
        });
    }

    // why it cannot be cancelled now, or null
    private static string? Blocked(Reserve reserve, DateTimeOffset now) => reserve.Status switch
    {
        ReserveStatus.Cancelled => Messages.ReserveAlreadyCancelled,
        ReserveStatus.Expired => Messages.ReserveNotPending,
        _ when reserve.StartsAt is not null && now >= reserve.StartsAt => Messages.ReserveAlreadyStarted,
        _ => null
    };

    private static decimal Percent(Reserve reserve, DateTimeOffset now) =>
        reserve.StartsAt is null ? 100 : CancellationPolicy.RefundPercent(reserve.CancellationPolicy, reserve.StartsAt.Value, now);

    private static decimal PolicyRefund(Reserve reserve, decimal percent) =>
        Money.Round(Price(reserve, reserve is ReserveTourist t ? t.Payment : null) * percent / 100);

    // what the reserve cost (before checkouts, the price of its payment)
    private static decimal Price(Reserve reserve, Payment? payment) =>
        reserve.Price > 0 ? reserve.Price : payment?.Price ?? 0;

    // its tourist, or the managers and employees of its agency
    private async Task<bool> CanSee(Reserve reserve, UserBasic user)
    {
        if (user.Role == Roles.Tourist) return reserve.UserId == user.Id && reserve is ReserveTourist;
        if (!Roles.IsAgency(user.Role)) return false;

        var agencyId = await _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => (Guid?)u.AgencyId).FirstOrDefaultAsync();
        return reserve.Offers.Any(o => o.AgencyId == agencyId);
    }
}
