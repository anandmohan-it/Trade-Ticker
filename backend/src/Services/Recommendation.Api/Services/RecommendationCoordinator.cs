using System.Collections.Concurrent;
using TradeTicker.Contracts.Models;

namespace Recommendation.Api.Services;

public sealed class RecommendationCoordinator(
    MarketDataClient marketDataClient,
    NotificationClient notificationClient,
    SessionRecommendationEngine engine,
    ILogger<RecommendationCoordinator> logger)
{
    private readonly ConcurrentDictionary<string, StockRecommendationDto> _latestBySymbol = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, RecommendationCategory> _lastAlertedCategory = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _lastScanUtc = DateTimeOffset.MinValue;
    private readonly SemaphoreSlim _scanLock = new(1, 1);

    private static readonly HashSet<RecommendationCategory> DefaultWatchedCategories =
    [
        RecommendationCategory.StrongBuy,
        RecommendationCategory.StrongSell
    ];

    public async Task<RecommendationScanSummaryDto> ScanNifty100Async(
        bool forceAlerts,
        IReadOnlySet<RecommendationCategory>? watchedCategories,
        CancellationToken ct)
    {
        await _scanLock.WaitAsync(ct);
        try
        {
            var universe = await marketDataClient.GetUniverseAsync(ct);
            var symbols = universe.Count > 0
                ? universe.Select(s => s.Symbol).ToList()
                : Nifty100Universe.Stocks.Select(s => s.Symbol).ToList();

            var symbolSet = symbols.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var stale in _latestBySymbol.Keys.Where(k => !symbolSet.Contains(k)).ToList())
            {
                _latestBySymbol.TryRemove(stale, out _);
            }

            var seriesList = await marketDataClient.GetBatchAsync(symbols, 45, ct);
            var activeWatch = watchedCategories is { Count: > 0 } ? watchedCategories : DefaultWatchedCategories;

            var evaluated = new List<StockRecommendationDto>(seriesList.Count);
            var alertsTriggered = 0;

            foreach (var series in seriesList)
            {
                if (series.Candles.Count == 0) continue;

                var rec = engine.Evaluate(series);
                _latestBySymbol[rec.Symbol] = rec;
                evaluated.Add(rec);

                if (ShouldAlert(rec, forceAlerts, activeWatch))
                {
                    await PublishRecommendationAlertAsync(rec, ct);
                    _lastAlertedCategory[rec.Symbol] = rec.Category;
                    alertsTriggered++;
                }
            }

            _lastScanUtc = DateTimeOffset.UtcNow;
            logger.LogInformation(
                "Evaluated {Count} NSE shares; triggered {Alerts} category alerts",
                evaluated.Count,
                alertsTriggered);

            return BuildSummary(evaluated, alertsTriggered, _lastScanUtc);
        }
        finally
        {
            _scanLock.Release();
        }
    }

    public async Task<RecommendationScanSummaryDto> GetCurrentRecommendationsAsync(
        RecommendationCategory? category,
        string? sector,
        string? search,
        CancellationToken ct)
    {
        if (_latestBySymbol.IsEmpty)
        {
            await ScanNifty100Async(forceAlerts: false, DefaultWatchedCategories, ct);
        }

        IEnumerable<StockRecommendationDto> query = _latestBySymbol.Values;

        if (category.HasValue)
        {
            query = query.Where(r => r.Category == category.Value);
        }

        if (!string.IsNullOrWhiteSpace(sector))
        {
            query = query.Where(r => r.Sector.Equals(sector, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.Symbol.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.CompanyName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = query.OrderByDescending(r => r.CompositeScore).ToList();
        return BuildSummary(_latestBySymbol.Values.ToList(), 0, _lastScanUtc, filtered);
    }

    public async Task<StockDetailResponseDto?> GetStockDetailAsync(
        string symbol,
        bool triggerAlertIfMatched,
        CancellationToken ct)
    {
        var series = await marketDataClient.GetSeriesAsync(symbol, 45, googleEnrich: true, ct);
        if (series is null || series.Candles.Count == 0)
        {
            return null;
        }

        var rec = engine.Evaluate(series);
        _latestBySymbol[rec.Symbol] = rec;

        if (triggerAlertIfMatched && DefaultWatchedCategories.Contains(rec.Category))
        {
            await PublishRecommendationAlertAsync(rec, ct);
            _lastAlertedCategory[rec.Symbol] = rec.Category;
        }

        return new StockDetailResponseDto(rec, series.Candles);
    }

    public void RemoveFromCache(string symbol)
    {
        _latestBySymbol.TryRemove(symbol.Trim(), out _);
        _lastAlertedCategory.TryRemove(symbol.Trim(), out _);
    }

    private Task PublishRecommendationAlertAsync(StockRecommendationDto rec, CancellationToken ct)
    {
        var reason = string.Join(" • ", rec.MatchedSignals.Take(2));
        return notificationClient.PublishAlertAsync(new PublishAlertRequest(
            rec.Symbol,
            rec.CompanyName,
            rec.Sector,
            rec.LastPrice,
            rec.DayChangePct,
            rec.CompositeScore,
            rec.Category,
            reason), ct);
    }

    private bool ShouldAlert(
        StockRecommendationDto rec,
        bool forceAlerts,
        IReadOnlySet<RecommendationCategory> watchedCategories)
    {
        if (!watchedCategories.Contains(rec.Category))
        {
            _lastAlertedCategory.TryRemove(rec.Symbol, out _);
            return false;
        }

        if (forceAlerts)
        {
            return true;
        }

        return !_lastAlertedCategory.TryGetValue(rec.Symbol, out var previous) || previous != rec.Category;
    }

    private static RecommendationScanSummaryDto BuildSummary(
        IReadOnlyCollection<StockRecommendationDto> all,
        int alertsTriggered,
        DateTimeOffset scannedAt,
        IReadOnlyList<StockRecommendationDto>? overrideList = null)
    {
        var ordered = overrideList ?? all.OrderByDescending(r => r.CompositeScore).ToList();
        return new RecommendationScanSummaryDto(
            all.Count,
            all.Count(r => r.Category == RecommendationCategory.StrongBuy),
            all.Count(r => r.Category == RecommendationCategory.Buy),
            all.Count(r => r.Category == RecommendationCategory.Neutral),
            all.Count(r => r.Category == RecommendationCategory.Sell),
            all.Count(r => r.Category == RecommendationCategory.StrongSell),
            alertsTriggered,
            scannedAt == DateTimeOffset.MinValue ? DateTimeOffset.UtcNow : scannedAt,
            ordered);
    }
}
