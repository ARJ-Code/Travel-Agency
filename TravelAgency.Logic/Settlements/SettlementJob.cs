using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TravelAgency.Logic.Settlements;

// Every hour, the agencies with movements of a month that ended are settled (once: the movements belong to
// their settlement afterwards)
public class SettlementJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ILogger<SettlementJob> _logger;

    public SettlementJob(IServiceScopeFactory scopes, TimeProvider time, ILogger<SettlementJob> logger)
    {
        _scopes = scopes;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), _time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var count = await scope.ServiceProvider.GetRequiredService<ISettlementService>().SettleDue(_time.GetUtcNow());
                if (count > 0) _logger.LogInformation("{Count} monthly settlements created", count);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogError(e, "The monthly settlement failed");
            }
        }
    }
}
