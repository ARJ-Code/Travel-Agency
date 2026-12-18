using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Queries;
using TravelAgency.Domain.Offers;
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
                Name = t.Name, IdentityDocument = t.IdentityDocument, NationalityCode = t.NationalityCode
            })
            .ToListAsync();
        if (travelers.Count != ids.Count) return new NotFound<ReservePeople>(Messages.TravelerNotFound);

        var payer = request.UserIdentity ?? await Context.Tourists.AsNoTracking().Where(t => t.Id == user.Id)
            .Select(t => new UserIdentityRequest
            {
                Name = t.UserIdentity.Name, IdentityDocument = t.UserIdentity.IdentityDocument,
                NationalityCode = t.UserIdentity.NationalityCode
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
        PaymentOnline payment, IOnlinePaymentOptions? request, UserBasic user)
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

    // The cart of a tourist: every item is reserved PendingPayment in one transaction (all fit or none is
    // made), with one payment for all of them; the confirmation, the expiry and the webhook of any of its
    // reserves move them all
    public async Task<ApiResponse<CheckoutResponse>> Checkout(CheckoutRequest request, UserBasic user)
    {
        if (user.Role != Roles.Tourist) return new Forbidden<CheckoutResponse>(Messages.NoPermission);

        // the people of the trip: saved travelers (a copy of their data) or new ones
        var travelerIds = request.People.Where(p => p.TravelerId is not null).Select(p => p.TravelerId!.Value).ToList();
        var travelers = await Context.Travelers.AsNoTracking()
            .Where(t => t.TouristId == user.Id && travelerIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var people = new List<UserIdentityRequest>();
        foreach (var person in request.People)
        {
            if (person.TravelerId is { } travelerId)
            {
                if (!travelers.TryGetValue(travelerId, out var t))
                    return new NotFound<CheckoutResponse>(Messages.TravelerNotFound);
                people.Add(new UserIdentityRequest
                {
                    Name = t.Name, IdentityDocument = t.IdentityDocument, NationalityCode = t.NationalityCode
                });
            }
            else people.Add(person.Identity!);
        }

        if (people.Select(x => new { x.Name, x.NationalityCode, x.IdentityDocument }).Distinct().Count() != people.Count)
            return new BadRequest<CheckoutResponse>(Messages.RepeatedIdentities);

        var payer = request.UserIdentity ?? await Context.Tourists.AsNoTracking().Where(t => t.Id == user.Id)
            .Select(t => new UserIdentityRequest
            {
                Name = t.UserIdentity.Name, IdentityDocument = t.UserIdentity.IdentityDocument,
                NationalityCode = t.UserIdentity.NationalityCode
            })
            .FirstAsync();

        await using var transaction = await Context.Database.BeginTransactionAsync();
        var now = _time.GetUtcNow();

        var items = new List<(CheckoutItem Item, Package Package, List<Offer> Offers)>();
        foreach (var item in request.Items)
        {
            var package = await Context.Packages
                .Include(x => x.FlightOffers).Include(x => x.HotelOffers).Include(x => x.ExcursionOffers)
                .FirstOrDefaultAsync(item.IsSingleOffer
                    ? p => p.IsSingleOffer &&
                           (p.HotelOffers.Any(o => o.Id == item.Id) || p.ExcursionOffers.Any(o => o.Id == item.Id) ||
                            p.FlightOffers.Any(o => o.Id == item.Id))
                    : p => p.Id == item.Id);
            if (package is null) return new NotFound<CheckoutResponse>(Messages.PackageNotFound);

            if (!await Context.Packages.Where(p => p.Id == package.Id).AnyAsync(Sellable.Package))
                return new BadRequest<CheckoutResponse>(Messages.NotAvailableItem(package.Name));
            if (package.IsExpired(now))
                return new BadRequest<CheckoutResponse>(package.IsSingleOffer ? Messages.OfferExpired : Messages.PackageExpired);

            var travelDate = ReserveService<ReserveTourist, PaymentOnline>.CheckTravelDate(item.TravelDate, package);
            if (!travelDate.Ok) return travelDate.ConvertApiResponse<CheckoutResponse>();

            items.Add((item, package, ReserveService<ReserveTourist, PaymentOnline>.Offers(package).ToList()));
        }

        if (items.Select(i => i.Package.Currency).Distinct().Count() > 1)
            return new BadRequest<CheckoutResponse>(Messages.CheckoutMixedCurrencies);

        // every offer of the cart locked at once, in the order of the ids, and its places taken for all the
        // items that have it
        var needed = items.SelectMany(i => i.Offers.Select(o => (o.Id, i.Item.People.Count)))
            .GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.Sum(x => x.Count));
        var offerIds = needed.Keys.ToArray();
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Offers\" WHERE \"Id\" = ANY({offerIds}) ORDER BY \"Id\" FOR UPDATE");
        var reserved = await Context.Offers.AsNoTracking().Where(o => offerIds.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.Reserved);
        foreach (var (_, package, offers) in items)
            if (offers.Any(o => reserved[o.Id] + needed[o.Id] > o.Availability))
            {
                Logger.LogInformation("Checkout of user {UserId} rejected: package {PackageId} has no availability",
                    user.Id, package.Id);
                return new BadRequest<CheckoutResponse>(Messages.NoAvailabilityFor(package.Name));
            }

        foreach (var offer in items.SelectMany(i => i.Offers).DistinctBy(o => o.Id))
            offer.Reserved = reserved[offer.Id] + needed[offer.Id];

        var prices = items.Select(i => i.Package.CalculatePrice() * i.Item.People.Count).ToList();
        var payerIdentity = await Helpers.ManageUserIdentity(new[] { payer }, Context);
        var payment = new PaymentOnline(payerIdentity[0].Id, prices.Sum(), items[0].Package.Currency);
        Context.PaymentsOnline.Add(payment);
        await Context.SaveChangesAsync();

        var expiresAt = now.AddMinutes(_platform.ReserveHoldMinutes);
        var reserves = new List<ReserveTourist>();
        for (var i = 0; i < items.Count; i++)
        {
            var (item, package, offers) = items[i];
            var reserve = new ReserveTourist(package.Id, user.Id, payment.Id, item.People.Count)
            {
                Price = prices[i], Status = ReserveStatus.PendingPayment, ExpiresAt = expiresAt,
                TravelDate = item.TravelDate?.ToUniversalTime()
            };
            reserve.StartsAt = reserve.TravelDate ?? package.StartDate();
            var agencyId = offers[0].AgencyId;
            reserve.CancellationPolicy = await Context.Agencies.Where(a => a.Id == agencyId)
                .Select(a => a.CancellationPolicy).FirstOrDefaultAsync() ?? _platform.DefaultCancellationPolicy();
            foreach (var offer in offers) reserve.Offers.Add(offer);
            reserve.UserIdentities = await Helpers.ManageUserIdentity(item.People.Select(p => people[p]), Context);
            Context.ReserveTourists.Add(reserve);
            reserves.Add(reserve);
        }

        await Context.SaveChangesAsync();

        var paymentRequest = await PaymentRequest(reserves[0], payment, request, user);
        if (!paymentRequest.Ok) return paymentRequest.ConvertApiResponse<CheckoutResponse>();

        GatewayPayment created;
        try
        {
            created = await _gateway.CreatePayment(paymentRequest.Value! with
            {
                Description = $"Checkout of {reserves.Count} reserves"
            });
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<CheckoutResponse>(e.Message);
        }

        payment.ProviderPaymentId = created.Id;
        if (created.Status == GatewayPaymentStatus.Succeeded)
            foreach (var reserve in reserves) await MarkPaid(reserve, payment);
        else if (created.Status == GatewayPaymentStatus.Failed)
            return new BadRequest<CheckoutResponse>(Messages.PaymentFailed(created.FailureMessage ?? ""));

        await Context.SaveChangesAsync();
        await transaction.CommitAsync();

        Logger.LogInformation("Checkout of user {UserId}: {Count} reserves, {Price} {Currency}, payment {PaymentId}",
            user.Id, reserves.Count, payment.Price, payment.Currency, payment.Id);

        return new ApiResponse<CheckoutResponse>(new CheckoutResponse
        {
            ReserveIds = reserves.Select(r => r.Id).ToList(), Status = reserves[0].Status, Amount = payment.Price,
            Currency = payment.Currency, ClientSecret = created.ClientSecret,
            ExpiresAt = reserves[0].Status == ReserveStatus.PendingPayment ? expiresAt : null,
            PaymentStatus = payment.Status
        });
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
        var paymentId = await Context.ReserveTourists.Where(r => r.Id == id).Select(r => (Guid?)r.PaymentId)
            .FirstOrDefaultAsync();
        if (paymentId is null) return new NotFound<(ReserveTourist, PaymentOnline, GatewayPayment?)>(Messages.ReserveNotFound);

        // the reserves of one payment (a checkout) move together: the payment is locked
        await using var transaction = await Context.Database.BeginTransactionAsync();
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Payments\" WHERE \"Id\" = {paymentId} FOR UPDATE");

        var reserves = await Context.ReserveTourists.Include(r => r.Payment).Include(r => r.Offers)
            .Where(r => r.PaymentId == paymentId).ToListAsync();
        var reserve = reserves.First(r => r.Id == id);
        var pending = reserves.Where(r => r.Status == ReserveStatus.PendingPayment).ToList();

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
            foreach (var paid in pending) await MarkPaid(paid, payment);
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

            payment.Status = PaymentStatus.Cancelled;
            foreach (var expired in pending)
            {
                expired.Status = ReserveStatus.Expired;
                await ReserveService.ReleasePlaces(Context, expired);
                Logger.LogInformation("Reserve {ReserveId} expired without payment: {People} places released",
                    expired.Id, expired.Quantity);
            }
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
