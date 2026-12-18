using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Settlements;

public interface ICommissionRateService
{
    Task<ApiResponse<CommissionRatesResponse>> Get();

    Task<ApiResponse<CommissionRatesResponse>> Set(CommissionRatesRequest request, UserBasic user);
}

// The commissions of the platform, set by the admin of the app with their history: the new ones apply to
// the sales from now on
public class CommissionRateService : ICommissionRateService
{
    private readonly TravelAgencyContext _context;
    private readonly ILedger _ledger;
    private readonly IAuditLog _audit;
    private readonly ILogger<CommissionRateService> _logger;

    public CommissionRateService(TravelAgencyContext context, ILedger ledger, IAuditLog audit,
        ILogger<CommissionRateService> logger)
    {
        _context = context;
        _ledger = ledger;
        _audit = audit;
        _logger = logger;
    }

    public async Task<ApiResponse<CommissionRatesResponse>> Get() =>
        new(new CommissionRatesResponse(await _ledger.Rate(CommissionKinds.Online), await _ledger.Rate(CommissionKinds.Counter)));

    public async Task<ApiResponse<CommissionRatesResponse>> Set(CommissionRatesRequest request, UserBasic user)
    {
        if (user.Role != Roles.AdminApp) return new Forbidden<CommissionRatesResponse>(Messages.NotAdminOfApp);

        var before = (await Get()).Value!;
        var online = new CommissionRate(CommissionKinds.Online, request.Online) { UserId = user.Id };
        var counter = new CommissionRate(CommissionKinds.Counter, request.Counter) { UserId = user.Id, From = online.From };
        _context.CommissionRates.AddRange(online, counter);
        _audit.Record(user, AuditActions.CommissionRatesChanged, nameof(CommissionRate), online.Id, null, before,
            new { request.Online, request.Counter });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Commissions set to {Online}% online and {Counter}% at the counter by user {UserId}",
            request.Online, request.Counter, user.Id);
        return new ApiResponse<CommissionRatesResponse>(new CommissionRatesResponse(request.Online, request.Counter));
    }
}
