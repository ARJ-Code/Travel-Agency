using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Payments;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Reserves;

// Online reserves: created PendingPayment with a PaymentIntent of Stripe, holding their places until
// ExpiresAt; confirmed when Stripe says they are paid (the client confirms, the webhook too).
public class ReserveTouristService : ReserveService<ReserveTourist, PaymentOnline>, IReserveTouristService
{
    private readonly IPaymentGateway _gateway;
    private readonly PlatformOptions _platform;
    private readonly TimeProvider _time;
    private readonly Settlements.ILedger _ledger;

    public ReserveTouristService(TravelAgencyContext context, ILogger<ReserveTouristService> logger,
        IPaymentGateway gateway, IOptions<PlatformOptions> platform, TimeProvider time, Settlements.ILedger ledger)
        : base(context, logger, platform.Value)
    {
        _gateway = gateway;
        _ledger = ledger;
        _platform = platform.Value;
        _time = time;
    }

    internal override Task<bool> CheckPermissions(UserBasic user, Package _)
    {
        return Task.FromResult(user.Role == Roles.Tourist);
    }

    // the saved travelers of the tourist travel too (a copy of their data), and the tourist pays unless
    // the request says who
    internal override async Task<ApiResponse<ReservePeople>> People(
        ReserveRequest<ReserveTourist, PaymentOnline> request, UserBasic user)
    {
        var ids = (request as ReserveTouristRequest)?.TravelerIds ?? [];
        if (ids.Distinct().Count() != ids.Count)
            return new BadRequest<ReservePeople>(Messages.RepeatedIdentities);

        var travelers = await Context.Travelers.AsNoTracking()
            .Where(t => t.TouristId == user.Id && ids.Contains(t.Id))
            .Select(t => new UserIdentityRequest
            {
                Name = t.Name, IdentityDocument = t.IdentityDocument, Nationality = t.Nationality
            })
            .ToListAsync();
        if (travelers.Count != ids.Count) return new NotFound<ReservePeople>(Messages.TravelerNotFound);

        var payer = request.UserIdentity ?? await Context.Tourists.AsNoTracking().Where(t => t.Id == user.Id)
            .Select(t => new UserIdentityRequest
            {
                Name = t.UserIdentity.Name, IdentityDocument = t.UserIdentity.IdentityDocument,
                Nationality = t.UserIdentity.Nationality
            })
            .FirstAsync();

        return new ApiResponse<ReservePeople>(new ReservePeople(payer, (request.UserIdentities ?? []).Concat(travelers).ToList()));
    }

    internal override async Task<ApiResponse<ReserveResponse>> Created(ReserveTourist reserve, PaymentOnline payment,
        ReserveRequest<ReserveTourist, PaymentOnline> request, UserBasic user)
    {
        reserve.Status = ReserveStatus.PendingPayment;
        reserve.ExpiresAt = _time.GetUtcNow().AddMinutes(_platform.ReserveHoldMinutes);

        var paymentRequest = await PaymentRequest(reserve, payment, request as ReserveTouristRequest, user);
        if (!paymentRequest.Ok) return paymentRequest.ConvertApiResponse<ReserveResponse>();

        GatewayPayment created;
        try
        {
            created = await _gateway.CreatePayment(paymentRequest.Value!);
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<ReserveResponse>(e.Message);
        }

        payment.ProviderPaymentId = created.Id;

        // a saved method (#40) may be charged at once
        if (created.Status == GatewayPaymentStatus.Succeeded) await MarkPaid(reserve, payment);
        else if (created.Status == GatewayPaymentStatus.Failed)
            return new BadRequest<ReserveResponse>(Messages.PaymentFailed(created.FailureMessage ?? ""));

        return new ApiResponse<ReserveResponse>(Response(reserve, payment, created.ClientSecret));
    }

    // the PaymentIntent of a reserve: its purpose and id go in the metadata for the webhook; with a saved
    // method, or to save it, it belongs to the customer of the tourist in Stripe
    private async Task<ApiResponse<CreatePaymentRequest>> PaymentRequest(ReserveTourist reserve,
        PaymentOnline payment, ReserveTouristRequest? request, UserBasic user)
    {
        string? customer = null;
        string? method = null;
        if (request?.PaymentMethodId is { } methodId)
        {
            method = await Context.SavedPaymentMethods.AsNoTracking()
                .Where(m => m.Id == methodId && m.TouristId == user.Id)
                .Select(m => m.ProviderMethodId)
                .FirstOrDefaultAsync();
            if (method is null) return new NotFound<CreatePaymentRequest>(Messages.PaymentMethodNotFound);
        }

        if (method is not null || request?.SavePaymentMethod == true)
        {
            try
            {
                customer = await Customer(user);
            }
            catch (PaymentGatewayException e)
            {
                return new BadRequest<CreatePaymentRequest>(e.Message);
            }
        }

        payment.SavePaymentMethod = request?.SavePaymentMethod == true && method is null;

        return new ApiResponse<CreatePaymentRequest>(new CreatePaymentRequest(payment.Price, payment.Currency,
            $"Reserve {reserve.Id}", Metadata(reserve), customer, method, payment.SavePaymentMethod));
    }

    // the customer of the tourist in Stripe, created the first time
    private async Task<string> Customer(UserBasic user)
    {
        var tourist = await Context.Tourists.FirstAsync(t => t.Id == user.Id);
        if (tourist.StripeCustomerId is not null) return tourist.StripeCustomerId;

        tourist.StripeCustomerId = await _gateway.CreateCustomer(tourist.Name, tourist.Email);
        return tourist.StripeCustomerId;
    }

    protected static Dictionary<string, string> Metadata(Reserve reserve) => new()
    {
        ["purpose"] = PaymentPurposes.Reserve, ["reference"] = reserve.Id.ToString()
    };

    // confirmed: the sale goes to the balance of the agency (#16)
    private async Task MarkPaid(ReserveTourist reserve, PaymentOnline payment)
    {
        reserve.Status = ReserveStatus.Confirmed;
        reserve.ExpiresAt = null;
        payment.Status = PaymentStatus.Completed;
        payment.PaidAt = _time.GetUtcNow();
        await _ledger.Sale(reserve, payment, online: true);
    }

    public async Task<ApiResponse<ReserveResponse>> Confirm(Guid id, UserBasic user)
    {
        var owner = await Context.ReserveTourists.AsNoTracking().AnyAsync(r => r.Id == id && r.UserId == user.Id);
        if (!owner) return new NotFound<ReserveResponse>(Messages.ReserveNotFound);

        var settled = await Settle(id);
        if (!settled.Ok) return settled.ConvertApiResponse<ReserveResponse>();

        var (reserve, payment, gatewayPayment) = settled.Value!;
        return reserve.Status switch
        {
            ReserveStatus.Confirmed => new ApiResponse<ReserveResponse>(Response(reserve, payment)),
            ReserveStatus.Expired => new BadRequest<ReserveResponse>(Messages.ReserveExpired),
            ReserveStatus.PendingPayment when gatewayPayment?.Status == GatewayPaymentStatus.Failed =>
                new BadRequest<ReserveResponse>(Messages.PaymentFailed(gatewayPayment.FailureMessage ?? "")),
            ReserveStatus.PendingPayment => new BadRequest<ReserveResponse>(Messages.PaymentNotCompleted),
            _ => new BadRequest<ReserveResponse>(Messages.ReserveNotPending)
        };
    }

    public async Task<ApiResponse<ReserveResponse>> Payment(Guid id, UserBasic user)
    {
        var reserve = await Context.ReserveTourists.AsNoTracking().Include(r => r.Payment)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == user.Id);
        if (reserve is null) return new NotFound<ReserveResponse>(Messages.ReserveNotFound);
        if (reserve.Status != ReserveStatus.PendingPayment || reserve.Payment.ProviderPaymentId is null)
            return new Conflict<ReserveResponse>(Messages.ReserveNotPending);

        try
        {
            var payment = await _gateway.GetPayment(reserve.Payment.ProviderPaymentId);
            return new ApiResponse<ReserveResponse>(Response(reserve, reserve.Payment, payment.ClientSecret));
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<ReserveResponse>(e.Message);
        }
    }

    // The webhook: a paid reserve is confirmed (the same as Confirm, without its owner)
    public async Task Paid(Guid id) => await Settle(id);

    public async Task<int> ExpireDue(DateTimeOffset now)
    {
        var due = await Context.ReserveTourists.AsNoTracking()
            .Where(r => r.Status == ReserveStatus.PendingPayment && r.ExpiresAt < now)
            .Select(r => r.Id)
            .ToListAsync();

        var expired = 0;
        foreach (var id in due)
        {
            var settled = await Settle(id, now);
            if (settled.Ok && settled.Value!.Reserve.Status == ReserveStatus.Expired) expired++;
        }

        return expired;
    }

    // Reads the payment of a pending reserve in Stripe and moves the reserve: paid → Confirmed; not paid
    // and out of time → Expired (the PaymentIntent is cancelled and the places released). The reserve is
    // locked, so the client, the webhook and the expiry job settle it once.
    private async Task<ApiResponse<(ReserveTourist Reserve, PaymentOnline Payment, GatewayPayment? Gateway)>> Settle(
        Guid id, DateTimeOffset? expireAt = null)
    {
        Context.ChangeTracker.Clear();
        await using var transaction = await Context.Database.BeginTransactionAsync();
        await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Reserves\" WHERE \"Id\" = {id} FOR UPDATE");

        var reserve = await Context.ReserveTourists.Include(r => r.Payment).Include(r => r.Offers)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (reserve is null) return new NotFound<(ReserveTourist, PaymentOnline, GatewayPayment?)>(Messages.ReserveNotFound);

        var payment = reserve.Payment;
        if (reserve.Status != ReserveStatus.PendingPayment || payment.ProviderPaymentId is null)
            return new((reserve, payment, null));

        GatewayPayment gatewayPayment;
        try
        {
            gatewayPayment = await _gateway.GetPayment(payment.ProviderPaymentId);
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<(ReserveTourist, PaymentOnline, GatewayPayment?)>(e.Message);
        }

        if (gatewayPayment.Status == GatewayPaymentStatus.Succeeded)
        {
            await MarkPaid(reserve, payment);
            if (payment.SavePaymentMethod && gatewayPayment.PaymentMethodId is not null)
                await SaveMethod(reserve.UserId, gatewayPayment.PaymentMethodId);
            Logger.LogInformation("Reserve {ReserveId} paid with Stripe payment {PaymentId}: confirmed", reserve.Id,
                payment.ProviderPaymentId);
        }
        else if (expireAt is not null && gatewayPayment.Status != GatewayPaymentStatus.Processing)
        {
            try
            {
                await _gateway.CancelPayment(payment.ProviderPaymentId);
            }
            catch (PaymentGatewayException e)
            {
                // paid in the last second: the next run reads it as succeeded
                Logger.LogWarning("Payment {PaymentId} of reserve {ReserveId} could not be cancelled: {Error}",
                    payment.ProviderPaymentId, reserve.Id, e.Message);
                return new((reserve, payment, gatewayPayment));
            }

            reserve.Status = ReserveStatus.Expired;
            payment.Status = PaymentStatus.Cancelled;
            await ReserveService.ReleasePlaces(Context, reserve);
            Logger.LogInformation("Reserve {ReserveId} expired without payment: {People} places released", reserve.Id,
                reserve.Quantity);
        }

        await Context.SaveChangesAsync();
        await transaction.CommitAsync();
        return new((reserve, payment, gatewayPayment));
    }

    // the method of a payment, saved for the next reserves of the tourist (the first one is the default)
    private async Task SaveMethod(Guid touristId, string providerMethodId)
    {
        if (await Context.SavedPaymentMethods.AnyAsync(m => m.TouristId == touristId && m.ProviderMethodId == providerMethodId))
            return;

        GatewayPaymentMethod method;
        try
        {
            method = await _gateway.GetPaymentMethod(providerMethodId);
        }
        catch (PaymentGatewayException e)
        {
            // the reserve is paid anyway: only the method is not saved
            Logger.LogWarning("Payment method of tourist {TouristId} not saved: {Error}", touristId, e.Message);
            return;
        }

        var saved = new Domain.Users.SavedPaymentMethod(touristId, method.Id, method.Type, method.Label)
        {
            IsDefault = !await Context.SavedPaymentMethods.AnyAsync(m => m.TouristId == touristId)
        };
        Context.SavedPaymentMethods.Add(saved);
        Logger.LogInformation("Tourist {TouristId} saved payment method {MethodId}", touristId, saved.Id);
    }

}

// The events of Stripe of the payments of reserves
public class ReservePaymentHandler : IPaymentEventHandler
{
    private readonly ReserveTouristService _reserves;

    public ReservePaymentHandler(ReserveTouristService reserves)
    {
        _reserves = reserves;
    }

    public string Purpose => PaymentPurposes.Reserve;

    public async Task Handle(PaymentEvent paymentEvent)
    {
        if (paymentEvent.Type == "payment_intent.succeeded" && Guid.TryParse(paymentEvent.Reference, out var id))
            await _reserves.Paid(id);
    }
}
