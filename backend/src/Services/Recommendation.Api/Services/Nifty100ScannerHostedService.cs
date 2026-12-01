using TradeTicker.Contracts.Models;

namespace Recommendation.Api.Services;

public sealed class Nifty100ScannerHostedService(
    RecommendationCoordinator coordinator,
    IConfiguration configuration,
    ILogger<Nifty100ScannerHostedService> logger) : BackgroundService
{
    private readonly bool _enabled = configuration.GetValue("Scanner:Enabled", true);
    private readonly int _intervalSeconds = configuration.GetValue("Scanner:IntervalSeconds", 180);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled)
        {
            return;
        }

        // Allow MarketData.Api and Notification.Api to finish startup before the initial scan.
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(30, _intervalSeconds)));
        do
        {
            try
            {
                await coordinator.ScanNifty100Async(forceAlerts: false, watchedCategories: null, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Scheduled Nifty 100 scan encountered an error; will retry next cycle");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
