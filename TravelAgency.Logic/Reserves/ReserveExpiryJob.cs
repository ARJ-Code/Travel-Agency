using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Reserves;

// Every minute, the online reserves that were not paid in time release their places
public class ReserveExpiryJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ILogger<ReserveExpiryJob> _logger;

    public ReserveExpiryJob(IServiceScopeFactory scopes, TimeProvider time, ILogger<ReserveExpiryJob> logger)
    {
        _scopes = scopes;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), _time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var reserves = scope.ServiceProvider.GetRequiredService<IReserveTouristService>();
                var expired = await reserves.ExpireDue(_time.GetUtcNow());
                if (expired > 0) _logger.LogInformation("{Count} reserves expired without payment", expired);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogError(e, "The expiry of reserves failed");
            }
        }
    }
}
