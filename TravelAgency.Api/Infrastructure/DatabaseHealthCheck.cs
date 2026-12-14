using Microsoft.Extensions.Diagnostics.HealthChecks;
using TravelAgency.DataBase;

namespace TravelAgency.Api.Infrastructure;

// /health is unhealthy (503) when the API cannot reach PostgreSQL
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly TravelAgencyContext _context;

    public DatabaseHealthCheck(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return await _context.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The database is not reachable");
    }
}
