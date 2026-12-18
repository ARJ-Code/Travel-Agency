using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Agencies;

public class SettingsService : ISettingsService
{
    private readonly TravelAgencyContext _context;

    private readonly IAuditLog _audit;

    private readonly ILogger<SettingsService> _logger;

    public SettingsService(TravelAgencyContext context, IAuditLog audit, ILogger<SettingsService> logger)
    {
        _context = context;
        _audit = audit;
        _logger = logger;
    }

    // the newest fee (the migration creates the first one)
    public async Task<ApiResponse<AgencyFeeResponse>> GetAgencyFee()
    {
        var fee = await Current();
        return fee is null
            ? new NotFound<AgencyFeeResponse>(Messages.ElementNotFound)
            : new ApiResponse<AgencyFeeResponse>(new AgencyFeeResponse(fee.Amount, fee.Currency, fee.From));
    }

    // a new fee from now on: the agencies already registered keep theirs
    public async Task<ApiResponse<AgencyFeeResponse>> SetAgencyFee(AgencyFeeRequest request, UserBasic user)
    {
        if (user.Role != Roles.AdminApp) return new Forbidden<AgencyFeeResponse>(Messages.NotAdminOfApp);

        var current = await Current();
        var fee = new AgencyFee(Money.Round(request.Amount), request.Currency) { UserId = user.Id };
        _context.AgencyFees.Add(fee);
        _audit.Record(user, AuditActions.AgencyFeeChanged, nameof(AgencyFee), fee.Id, null,
            current is null ? null : new { current.Amount, current.Currency }, new { fee.Amount, fee.Currency });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Agency fee set to {Amount} {Currency} by user {UserId}", fee.Amount, fee.Currency,
            user.Id);

        return new ApiResponse<AgencyFeeResponse>(new AgencyFeeResponse(fee.Amount, fee.Currency, fee.From));
    }

    private Task<AgencyFee?> Current() =>
        _context.AgencyFees.AsNoTracking().OrderByDescending(f => f.From).FirstOrDefaultAsync();
}
