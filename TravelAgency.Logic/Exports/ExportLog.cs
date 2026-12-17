using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Exports;

// Who exported what (#35): every export is logged, and the ones with personal data (users, reserves) go to
// the audit log too, in the agency of the user when it belongs to one
public interface IExportLog
{
    Task Exported(UserBasic user, string list, string format, long rows, string? filter, bool personalData);
}

public class ExportLog : IExportLog
{
    private readonly TravelAgencyContext _context;
    private readonly IAuditLog _audit;
    private readonly ILogger<ExportLog> _logger;

    public ExportLog(TravelAgencyContext context, IAuditLog audit, ILogger<ExportLog> logger)
    {
        _context = context;
        _audit = audit;
        _logger = logger;
    }

    public async Task Exported(UserBasic user, string list, string format, long rows, string? filter, bool personalData)
    {
        _logger.LogInformation("User {UserId} exported {List} as {Format}: {Rows} rows", user.Id, list, format, rows);
        if (!personalData) return;

        var agencyId = Roles.IsAgency(user.Role)
            ? await _context.UserAgencies.Where(u => u.Id == user.Id).Select(u => (Guid?)u.AgencyId).FirstOrDefaultAsync()
            : null;
        _audit.Record(user, AuditActions.ListExported, list, user.Id, agencyId, null, new { format, rows, filter });
        await _context.SaveChangesAsync();
    }
}
