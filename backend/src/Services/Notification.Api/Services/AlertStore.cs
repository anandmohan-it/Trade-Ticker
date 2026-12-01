using System.Collections.Concurrent;
using TradeTicker.Contracts.Models;

namespace Notification.Api.Services;

public sealed class AlertStore
{
    private const int MaxStoredAlerts = 100;
    private readonly ConcurrentQueue<StockAlertDto> _alerts = new();

    public StockAlertDto Add(PublishAlertRequest request)
    {
        var alert = new StockAlertDto(
            Guid.NewGuid(),
            request.Symbol,
            request.CompanyName,
            request.Sector,
            request.LastPrice,
            request.DayChangePct,
            request.CompositeScore,
            request.Category,
            request.ReasonSummary,
            DateTimeOffset.UtcNow);

        _alerts.Enqueue(alert);
        while (_alerts.Count > MaxStoredAlerts && _alerts.TryDequeue(out _))
        {
        }

        return alert;
    }

    public IReadOnlyList<StockAlertDto> GetRecent(int take = 30) =>
        _alerts.Reverse().Take(Math.Clamp(take, 1, MaxStoredAlerts)).ToList();
}
