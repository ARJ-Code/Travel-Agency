using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Payments;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Agencies;

// An approved agency pays its registration fee (the one of the moment it registered) with Stripe; until
// then its users only read (AccountStatus.NotApproved)
public interface IAgencyFeePaymentService
{
    Task<ApiResponse<AgencyFeePaymentResponse>> CreatePayment(UserBasic user, AgencyPaymentRequest request);

    Task<ApiResponse<AgencyProfileResponse>> Confirm(UserBasic user, Func<Task<ApiResponse<AgencyProfileResponse>>> profile);

    // the webhook: a paid fee activates the agency (the same as Confirm)
    Task Paid(Guid feePaymentId);
}

public class AgencyFeePaymentService : IAgencyFeePaymentService
{
    private readonly TravelAgencyContext _context;
    private readonly IPaymentGateway _gateway;
    private readonly AccountStatus _accountStatus;
    private readonly TimeProvider _time;
    private readonly ILogger<AgencyFeePaymentService> _logger;
    private readonly AgencyPaymentMethods _methods;

    public AgencyFeePaymentService(TravelAgencyContext context, IPaymentGateway gateway, AccountStatus accountStatus,
        TimeProvider time, ILogger<AgencyFeePaymentService> logger, AgencyPaymentMethods methods)
    {
        _methods = methods;
        _context = context;
        _gateway = gateway;
        _accountStatus = accountStatus;
        _time = time;
        _logger = logger;
    }

    private Task<Agency?> AgencyOf(UserBasic user) =>
        _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => u.Agency).FirstOrDefaultAsync()!;

    // a new PaymentIntent of the fee (the pending ones are cancelled): with a saved method it is charged at
    // once; with a new card the client confirms it with Stripe.js
    public async Task<ApiResponse<AgencyFeePaymentResponse>> CreatePayment(UserBasic user, AgencyPaymentRequest request)
    {
        var agency = await AgencyOf(user);
        if (agency is null) return new NotFound<AgencyFeePaymentResponse>(Messages.AgencyNotFound);
        if (!agency.FeePending()) return new Conflict<AgencyFeePaymentResponse>(Messages.AgencyFeeNotPending);
        var agencyId = agency.Id;

        try
        {
            var pending = await _context.AgencyFeePayments.AsNoTracking()
                .Where(p => p.AgencyId == agencyId && p.Status == PaymentStatus.Pending).ToListAsync();
            foreach (var old in pending)
            {
                var existing = await _gateway.GetPayment(old.ProviderPaymentId);
                if (existing.Status == GatewayPaymentStatus.Succeeded)
                {
                    await Settle(old.Id);
                    return new Conflict<AgencyFeePaymentResponse>(Messages.AgencyFeeNotPending);
                }

                if (existing.Status != GatewayPaymentStatus.Canceled) await _gateway.CancelPayment(old.ProviderPaymentId);
                await _context.AgencyFeePayments.Where(p => p.Id == old.Id)
                    .ExecuteUpdateAsync(p => p.SetProperty(x => x.Status, PaymentStatus.Cancelled));
            }

            var options = await _methods.Resolve(agencyId, request);
            if (!options.Ok) return options.ConvertApiResponse<AgencyFeePaymentResponse>();
            var (customer, method) = options.Value;

            _context.ChangeTracker.Clear();
            agency = await _context.Agencies.FirstAsync(a => a.Id == agencyId);
            var feePayment = new AgencyFeePayment(agencyId, agency.RegistrationFee!.Value, agency.Currency ?? "USD", "")
            {
                Id = Guid.NewGuid(), SavePaymentMethod = request.SavePaymentMethod && method is null
            };
            var created = await _gateway.CreatePayment(new CreatePaymentRequest(feePayment.Amount, feePayment.Currency,
                $"Registration fee of {agency.Name}", new Dictionary<string, string>
                {
                    ["purpose"] = PaymentPurposes.AgencyFee, ["reference"] = feePayment.Id.ToString()
                }, customer, method, feePayment.SavePaymentMethod));
            if (created.Status == GatewayPaymentStatus.Failed)
                return new BadRequest<AgencyFeePaymentResponse>(Messages.PaymentFailed(created.FailureMessage ?? ""));

            feePayment.ProviderPaymentId = created.Id;
            _context.AgencyFeePayments.Add(feePayment);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Agency {AgencyId} started paying its fee of {Amount} {Currency}", agencyId,
                feePayment.Amount, feePayment.Currency);

            // a saved method was charged at once
            var paid = created.Status == GatewayPaymentStatus.Succeeded && (await Settle(feePayment.Id)).Ok;
            return new ApiResponse<AgencyFeePaymentResponse>(
                new AgencyFeePaymentResponse(created.ClientSecret, feePayment.Amount, feePayment.Currency, paid));
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<AgencyFeePaymentResponse>(e.Message);
        }
    }

    public async Task<ApiResponse<AgencyProfileResponse>> Confirm(UserBasic user,
        Func<Task<ApiResponse<AgencyProfileResponse>>> profile)
    {
        var agency = await AgencyOf(user);
        if (agency is null) return new NotFound<AgencyProfileResponse>(Messages.AgencyNotFound);
        if (!agency.FeePending()) return await profile();

        var pending = await _context.AgencyFeePayments.AsNoTracking()
            .Where(p => p.AgencyId == agency.Id && p.Status == PaymentStatus.Pending)
            .OrderByDescending(p => p.CreatedAt).Select(p => (Guid?)p.Id).FirstOrDefaultAsync();
        if (pending is null) return new NotFound<AgencyProfileResponse>(Messages.AgencyFeePaymentNotFound);

        var settled = await Settle(pending.Value);
        if (!settled.Ok) return settled.ConvertApiResponse<AgencyProfileResponse>();

        return settled.Value!.Status switch
        {
            GatewayPaymentStatus.Succeeded => await profile(),
            GatewayPaymentStatus.Failed => new BadRequest<AgencyProfileResponse>(
                Messages.PaymentFailed(settled.Value.FailureMessage ?? "")),
            _ => new BadRequest<AgencyProfileResponse>(Messages.PaymentNotCompleted)
        };
    }

    public async Task Paid(Guid feePaymentId) => await Settle(feePaymentId);

    // reads the payment in Stripe and, when it is paid, activates the agency (locked: once)
    private async Task<ApiResponse<GatewayPayment>> Settle(Guid feePaymentId)
    {
        _context.ChangeTracker.Clear();
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"AgencyFeePayments\" WHERE \"Id\" = {feePaymentId} FOR UPDATE");

        var feePayment = await _context.AgencyFeePayments.Include(p => p.Agency).FirstOrDefaultAsync(p => p.Id == feePaymentId);
        if (feePayment is null) return new NotFound<GatewayPayment>(Messages.AgencyFeePaymentNotFound);

        GatewayPayment payment;
        try
        {
            payment = await _gateway.GetPayment(feePayment.ProviderPaymentId);
        }
        catch (PaymentGatewayException e)
        {
            return new BadRequest<GatewayPayment>(e.Message);
        }

        if (feePayment.Status == PaymentStatus.Pending && payment.Status == GatewayPaymentStatus.Succeeded)
        {
            var now = _time.GetUtcNow();
            feePayment.Status = PaymentStatus.Completed;
            feePayment.PaidAt = now;
            feePayment.Agency.FeePaidAt ??= now;
            await _context.SaveChangesAsync();
            if (feePayment.SavePaymentMethod && payment.PaymentMethodId is not null)
                await _methods.Save(feePayment.AgencyId, payment.PaymentMethodId);
            _accountStatus.ForgetAgency(feePayment.AgencyId);
            _logger.LogInformation("Agency {AgencyId} paid its fee of {Amount} {Currency} (Stripe payment {PaymentId})",
                feePayment.AgencyId, feePayment.Amount, feePayment.Currency, feePayment.ProviderPaymentId);
        }

        await transaction.CommitAsync();
        return new ApiResponse<GatewayPayment>(payment);
    }
}

// The events of Stripe of the payments of registration fees
public class AgencyFeePaymentHandler : IPaymentEventHandler
{
    private readonly IAgencyFeePaymentService _fees;

    public AgencyFeePaymentHandler(IAgencyFeePaymentService fees)
    {
        _fees = fees;
    }

    public string Purpose => PaymentPurposes.AgencyFee;

    public async Task Handle(PaymentEvent paymentEvent)
    {
        if (paymentEvent.Type == "payment_intent.succeeded" && Guid.TryParse(paymentEvent.Reference, out var id))
            await _fees.Paid(id);
    }
}
