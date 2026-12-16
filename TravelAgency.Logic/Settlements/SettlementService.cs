using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Payments;

namespace TravelAgency.Logic.Settlements;

public interface ISettlementService
{
    Task<ApiResponse<BalanceResponse>> Balance(UserBasic user);

    // the admin of the agency asks to be settled before the end of the month
    Task<ApiResponse> Request(UserBasic user);

    // a user of the app settles an agency now
    Task<ApiResponse<List<SettlementResponse>>> SettleAgency(Guid agencyId, UserBasic user);

    // the monthly settlement: the movements of the months that ended
    Task<int> SettleDue(DateTimeOffset now);

    // a user of the app records the transfer of a payout
    Task<ApiResponse<SettlementResponse>> MarkPaid(Guid id, SettlementPaidRequest request, UserBasic user);

    Task<ApiResponse<SettlementChargeResponse>> CreateCharge(Guid id, UserBasic user, Agencies.AgencyPaymentRequest request);

    Task<ApiResponse<SettlementResponse>> ConfirmCharge(Guid id, UserBasic user);

    // the webhook: a charge paid in Stripe
    Task ChargePaid(Guid id);
}

// The settlements of the agencies (#16): the movements not settled yet, in each currency, become one
// settlement that the platform pays (a transfer) or the agency pays (with Stripe).
public class SettlementService : ISettlementService
{
    private readonly TravelAgencyContext _context;
    private readonly ILedger _ledger;
    private readonly IPaymentGateway _gateway;
    private readonly AccountStatus _accountStatus;
    private readonly IAuditLog _audit;
    private readonly PlatformOptions _platform;
    private readonly TimeProvider _time;
    private readonly ILogger<SettlementService> _logger;
    private readonly Agencies.AgencyPaymentMethods _methods;

    public SettlementService(TravelAgencyContext context, ILedger ledger, IPaymentGateway gateway,
        AccountStatus accountStatus, IAuditLog audit, IOptions<PlatformOptions> platform, TimeProvider time,
        ILogger<SettlementService> logger, Agencies.AgencyPaymentMethods methods)
    {
        _methods = methods;
        _context = context;
        _ledger = ledger;
        _gateway = gateway;
        _accountStatus = accountStatus;
        _audit = audit;
        _platform = platform.Value;
        _time = time;
        _logger = logger;
    }

    private Task<Guid?> AgencyOf(UserBasic user) =>
        _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => (Guid?)u.AgencyId).FirstOrDefaultAsync();

    public async Task<ApiResponse<BalanceResponse>> Balance(UserBasic user)
    {
        var agencyId = await AgencyOf(user);
        if (agencyId is null) return new NotFound<BalanceResponse>(Messages.AgencyNotFound);

        var now = _time.GetUtcNow();
        var unsettled = await _context.LedgerEntries.AsNoTracking()
            .Where(e => e.AgencyId == agencyId && e.SettlementId == null)
            .GroupBy(e => e.Currency).Select(g => new { Currency = g.Key, Net = g.Sum(e => e.Net) }).ToListAsync();
        var open = await _context.Settlements.AsNoTracking()
            .Where(s => s.AgencyId == agencyId &&
                        (s.Status == SettlementStatus.PayoutPending || s.Status == SettlementStatus.ChargePending))
            .Select(s => new { s.Currency, s.Amount, s.Status, s.DueAt }).ToListAsync();
        var account = await _context.AgencyPayoutAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.AgencyId == agencyId);
        var requested = await _context.Agencies.Where(a => a.Id == agencyId).Select(a => a.SettlementRequestedAt).FirstAsync();

        var currencies = unsettled.Select(u => u.Currency).Concat(open.Select(o => o.Currency)).Distinct();
        return new ApiResponse<BalanceResponse>(new BalanceResponse
        {
            Balances = currencies.Select(c => new CurrencyBalance(c,
                unsettled.Where(u => u.Currency == c).Sum(u => u.Net),
                open.Where(o => o.Currency == c && o.Status == SettlementStatus.PayoutPending).Sum(o => o.Amount),
                -open.Where(o => o.Currency == c && o.Status == SettlementStatus.ChargePending).Sum(o => o.Amount)))
                .ToList(),
            SettlementRequestedAt = requested,
            Overdue = open.Any(o => o.Status == SettlementStatus.ChargePending && o.DueAt < now),
            PayoutAccount = account is null ? null : PayoutAccountService.Response(account),
            Rates = new CommissionRatesResponse(await _ledger.Rate(CommissionKinds.Online),
                await _ledger.Rate(CommissionKinds.Counter))
        });
    }

    public async Task<ApiResponse> Request(UserBasic user)
    {
        var agency = await _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => u.Agency).FirstOrDefaultAsync();
        if (agency is null) return new NotFound(Messages.AgencyNotFound);

        agency.SettlementRequestedAt ??= _time.GetUtcNow();
        await _context.SaveChangesAsync();
        _logger.LogInformation("Agency {AgencyId} asked to be settled", agency.Id);
        return new ApiResponse();
    }

    public async Task<ApiResponse<List<SettlementResponse>>> SettleAgency(Guid agencyId, UserBasic user)
    {
        if (!await _context.Agencies.AnyAsync(a => a.Id == agencyId))
            return new NotFound<List<SettlementResponse>>(Messages.AgencyNotFound);

        var settlements = await Settle(agencyId, _time.GetUtcNow(), user.Id);
        foreach (var settlement in settlements)
            _audit.Record(user, AuditActions.AgencySettled, nameof(Settlement), settlement.Id, agencyId, null,
                new { settlement.Amount, settlement.Currency, settlement.Status });
        await _context.SaveChangesAsync();

        var accounts = await VerifiedAccount(agencyId);
        return new ApiResponse<List<SettlementResponse>>(settlements.Select(s => Response(s, accounts)).ToList());
    }

    public async Task<int> SettleDue(DateTimeOffset now)
    {
        // the first moment of this month in the time zone of the platform
        var local = TimeZoneInfo.ConvertTime(now, _platform.TimeZoneInfo());
        var monthStart = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, local.Offset).ToUniversalTime();

        var agencies = await _context.LedgerEntries.AsNoTracking()
            .Where(e => e.SettlementId == null && e.CreatedAt < monthStart)
            .Select(e => e.AgencyId).Distinct().ToListAsync();

        var count = 0;
        foreach (var agencyId in agencies)
            count += (await Settle(agencyId, monthStart, null)).Count;
        return count;
    }

    // the movements of an agency before until, one settlement per currency (the agency is locked, so two
    // settlements never take the same movements)
    private async Task<List<Settlement>> Settle(Guid agencyId, DateTimeOffset until, Guid? userId)
    {
        _context.ChangeTracker.Clear();
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Agencies\" WHERE \"Id\" = {agencyId} FOR UPDATE");

        var entries = await _context.LedgerEntries
            .Where(e => e.AgencyId == agencyId && e.SettlementId == null && e.CreatedAt < until).ToListAsync();
        var account = await _context.AgencyPayoutAccounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.AgencyId == agencyId && a.Verified);
        var now = _time.GetUtcNow();

        var settlements = new List<Settlement>();
        foreach (var group in entries.GroupBy(e => e.Currency))
        {
            var amount = group.Sum(e => e.Net);
            var settlement = new Settlement(agencyId, amount, group.Key, until)
            {
                Id = Guid.NewGuid(), CreatedById = userId,
                Status = amount switch
                {
                    > 0 => SettlementStatus.PayoutPending,
                    < 0 => SettlementStatus.ChargePending,
                    _ => SettlementStatus.Closed
                },
                DueAt = amount < 0 ? now.AddDays(_platform.SettlementDueDays) : null,
                PayoutHolder = amount > 0 ? account?.Holder : null,
                PayoutBank = amount > 0 ? account?.Bank : null,
                PayoutAccountNumber = amount > 0 ? account?.AccountNumber : null
            };
            _context.Settlements.Add(settlement);
            foreach (var entry in group) entry.SettlementId = settlement.Id;
            settlements.Add(settlement);

            _logger.LogInformation("Agency {AgencyId} settled until {Until}: {Amount} {Currency} ({Status})", agencyId,
                until, amount, group.Key, settlement.Status);
        }

        var agency = await _context.Agencies.FirstAsync(a => a.Id == agencyId);
        agency.SettlementRequestedAt = null;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        _accountStatus.ForgetAgency(agencyId);
        return settlements;
    }

    public async Task<ApiResponse<SettlementResponse>> MarkPaid(Guid id, SettlementPaidRequest request, UserBasic user)
    {
        var settlement = await _context.Settlements.FirstOrDefaultAsync(s => s.Id == id);
        if (settlement is null) return new NotFound<SettlementResponse>(Messages.SettlementNotFound);
        if (settlement.Status != SettlementStatus.PayoutPending)
            return new Conflict<SettlementResponse>(Messages.SettlementNotPayout);

        // the account of the moment it was settled, or the verified one set since
        if (settlement.PayoutAccountNumber is null)
        {
            var account = await _context.AgencyPayoutAccounts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.AgencyId == settlement.AgencyId && a.Verified);
            if (account is null) return new BadRequest<SettlementResponse>(Messages.MissingPayoutAccount);
            settlement.PayoutHolder = account.Holder;
            settlement.PayoutBank = account.Bank;
            settlement.PayoutAccountNumber = account.AccountNumber;
        }

        settlement.Status = SettlementStatus.Paid;
        settlement.PaidAt = _time.GetUtcNow();
        settlement.PaidById = user.Id;
        settlement.TransferReference = request.Reference;
        _audit.Record(user, AuditActions.SettlementPaid, nameof(Settlement), id, settlement.AgencyId, null,
            new { settlement.Amount, settlement.Currency, settlement.TransferReference });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Settlement {SettlementId} of agency {AgencyId} paid by transfer {Reference}", id,
            settlement.AgencyId, request.Reference);
        return new ApiResponse<SettlementResponse>(Response(settlement, true));
    }

    // a charge of the agency of the user, pending
    private async Task<Settlement?> OwnCharge(Guid id, UserBasic user)
    {
        var agencyId = await AgencyOf(user);
        return await _context.Settlements.FirstOrDefaultAsync(s => s.Id == id && s.AgencyId == agencyId);
    }

    // a new PaymentIntent of the charge (a previous one is cancelled): a saved method is charged at once
    public async Task<ApiResponse<SettlementChargeResponse>> CreateCharge(Guid id, UserBasic user,
        Agencies.AgencyPaymentRequest request)
    {
        var settlement = await OwnCharge(id, user);
        if (settlement is null) return new NotFound<SettlementChargeResponse>(Messages.SettlementNotFound);
        if (settlement.Status != SettlementStatus.ChargePending)
            return new Conflict<SettlementChargeResponse>(Messages.SettlementNotCharge);

        try
        {
            if (settlement.ProviderPaymentId is not null)
            {
                var existing = await _gateway.GetPayment(settlement.ProviderPaymentId);
                if (existing.Status == GatewayPaymentStatus.Succeeded)
                {
                    await Settled(settlement.Id);
                    return new Conflict<SettlementChargeResponse>(Messages.SettlementNotCharge);
                }

                if (existing.Status != GatewayPaymentStatus.Canceled) await _gateway.CancelPayment(settlement.ProviderPaymentId);
            }

            var options = await _methods.Resolve(settlement.AgencyId, request);
            if (!options.Ok) return options.ConvertApiResponse<SettlementChargeResponse>();
            var (customer, method) = options.Value;

            settlement.SavePaymentMethod = request.SavePaymentMethod && method is null;
            var created = await _gateway.CreatePayment(new CreatePaymentRequest(-settlement.Amount, settlement.Currency,
                $"Settlement {settlement.Id}", new Dictionary<string, string>
                {
                    ["purpose"] = PaymentPurposes.Settlement, ["reference"] = settlement.Id.ToString()
                }, customer, method, settlement.SavePaymentMethod));
            if (created.Status == GatewayPaymentStatus.Failed)
                return new BadRequest<SettlementChargeResponse>(Messages.PaymentFailed(created.FailureMessage ?? ""));

            settlement.ProviderPaymentId = created.Id;
            await _context.SaveChangesAsync();

            var paid = created.Status == GatewayPaymentStatus.Succeeded && (await Settled(settlement.Id)).Ok;
            return new ApiResponse<SettlementChargeResponse>(
                new SettlementChargeResponse(created.ClientSecret, -settlement.Amount, settlement.Currency, paid));
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<SettlementChargeResponse>(e.Message);
        }
    }

    public async Task<ApiResponse<SettlementResponse>> ConfirmCharge(Guid id, UserBasic user)
    {
        var settlement = await OwnCharge(id, user);
        if (settlement is null) return new NotFound<SettlementResponse>(Messages.SettlementNotFound);
        if (settlement.Status == SettlementStatus.Paid) return new ApiResponse<SettlementResponse>(Response(settlement, true));
        if (settlement.ProviderPaymentId is null) return new BadRequest<SettlementResponse>(Messages.PaymentNotCompleted);

        var payment = await Settled(id);
        if (!payment.Ok) return payment.ConvertApiResponse<SettlementResponse>();

        settlement = await _context.Settlements.AsNoTracking().FirstAsync(s => s.Id == id);
        return payment.Value!.Status switch
        {
            GatewayPaymentStatus.Succeeded => new ApiResponse<SettlementResponse>(Response(settlement, true)),
            GatewayPaymentStatus.Failed => new BadRequest<SettlementResponse>(Messages.PaymentFailed(payment.Value.FailureMessage ?? "")),
            _ => new BadRequest<SettlementResponse>(Messages.PaymentNotCompleted)
        };
    }

    public async Task ChargePaid(Guid id) => await Settled(id);

    // reads the charge in Stripe and, when it is paid, the settlement is Paid (locked: once)
    private async Task<ApiResponse<GatewayPayment>> Settled(Guid id)
    {
        _context.ChangeTracker.Clear();
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Settlements\" WHERE \"Id\" = {id} FOR UPDATE");

        var settlement = await _context.Settlements.FirstOrDefaultAsync(s => s.Id == id);
        if (settlement?.ProviderPaymentId is null) return new NotFound<GatewayPayment>(Messages.SettlementNotFound);

        GatewayPayment payment;
        try
        {
            payment = await _gateway.GetPayment(settlement.ProviderPaymentId);
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<GatewayPayment>(e.Message);
        }

        if (settlement.Status == SettlementStatus.ChargePending && payment.Status == GatewayPaymentStatus.Succeeded)
        {
            settlement.Status = SettlementStatus.Paid;
            settlement.PaidAt = _time.GetUtcNow();
            await _context.SaveChangesAsync();
            _accountStatus.ForgetAgency(settlement.AgencyId);
            if (settlement.SavePaymentMethod && payment.PaymentMethodId is not null)
                await _methods.Save(settlement.AgencyId, payment.PaymentMethodId);
            _logger.LogInformation("Agency {AgencyId} paid settlement {SettlementId}: {Amount} {Currency}",
                settlement.AgencyId, id, -settlement.Amount, settlement.Currency);
        }

        await transaction.CommitAsync();
        return new ApiResponse<GatewayPayment>(payment);
    }

    private Task<bool> VerifiedAccount(Guid agencyId) =>
        _context.AgencyPayoutAccounts.AnyAsync(a => a.AgencyId == agencyId && a.Verified);

    internal static SettlementResponse Response(Settlement s, bool hasVerifiedAccount) => new()
    {
        Id = s.Id, AgencyId = s.AgencyId, Amount = s.Amount, Currency = s.Currency, Status = s.Status, Until = s.Until,
        DueAt = s.DueAt, PaidAt = s.PaidAt, TransferReference = s.TransferReference,
        PayoutAccountNumber = s.PayoutAccountNumber,
        MissingPayoutAccount = s.Status == SettlementStatus.PayoutPending && s.PayoutAccountNumber is null && !hasVerifiedAccount
    };
}

// The events of Stripe of the charges of settlements
public class SettlementPaymentHandler : IPaymentEventHandler
{
    private readonly ISettlementService _settlements;

    public SettlementPaymentHandler(ISettlementService settlements)
    {
        _settlements = settlements;
    }

    public string Purpose => PaymentPurposes.Settlement;

    public async Task Handle(PaymentEvent paymentEvent)
    {
        if (paymentEvent.Type == "payment_intent.succeeded" && Guid.TryParse(paymentEvent.Reference, out var id))
            await _settlements.ChargePaid(id);
    }
}
