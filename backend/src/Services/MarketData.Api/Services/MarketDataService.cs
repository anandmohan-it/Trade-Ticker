using Microsoft.Extensions.Caching.Memory;
using TradeTicker.Contracts.Models;

namespace MarketData.Api.Services;

public sealed class MarketDataService(
    YahooFinanceMarketProvider yahooProvider,
    GoogleFinanceQuoteProvider googleProvider,
    StockUniverseStore universeStore,
    IMemoryCache cache,
    IConfiguration configuration)
{
    private readonly int _cacheTtlSeconds = configuration.GetValue("MarketData:CacheTtlSeconds", 120);
    private readonly int _maxConcurrency = configuration.GetValue("MarketData:MaxConcurrentFetches", 8);
    private readonly bool _enableGoogleEnrichment = configuration.GetValue("MarketData:EnableGoogleFinanceEnrichment", true);

    public async Task<StockMarketSeriesDto?> GetStockSeriesAsync(
        string symbol,
        int sessions,
        bool enrichFromGoogle,
        CancellationToken cancellationToken)
    {
        var definition = universeStore.Find(symbol)
            ?? new NiftyStockDefinition(symbol.Trim().ToUpperInvariant(), symbol.Trim().ToUpperInvariant(), "Custom Watchlist", IsCustom: true);

        var cacheKey = $"series:{definition.Symbol}:{sessions}:{enrichFromGoogle}";
        if (cache.TryGetValue(cacheKey, out StockMarketSeriesDto? cached) && cached is not null)
        {
            return cached with
            {
                CompanyName = definition.CompanyName,
                Sector = definition.Sector,
                IsCustom = definition.IsCustom
            };
        }

        var series = await yahooProvider.GetNseSeriesAsync(definition, sessions, cancellationToken);
        if (series is null)
        {
            return null;
        }

        if (enrichFromGoogle && _enableGoogleEnrichment)
        {
            var googleQuote = await googleProvider.TryGetLiveQuoteAsync(definition.Symbol, cancellationToken);
            if (googleQuote is not null && googleQuote.LastPrice > 0)
            {
                var prevClose = googleQuote.PreviousClose is > 0 ? googleQuote.PreviousClose.Value : series.PreviousClose;
                var dayChange = prevClose > 0
                    ? decimal.Round(((googleQuote.LastPrice - prevClose) / prevClose) * 100m, 2)
                    : series.DayChangePct;

                series = series with
                {
                    DataSource = "YahooFinance(.NS)+GoogleFinance(NSE)",
                    LastPrice = decimal.Round(googleQuote.LastPrice, 2),
                    PreviousClose = decimal.Round(prevClose, 2),
                    DayChangePct = dayChange
                };
            }
        }

        cache.Set(cacheKey, series, TimeSpan.FromSeconds(_cacheTtlSeconds));
        return series;
    }

    public async Task<IReadOnlyList<StockMarketSeriesDto>> GetBatchSeriesAsync(
        IReadOnlyList<string> symbols,
        int sessions,
        CancellationToken cancellationToken)
    {
        var targetSymbols = symbols.Count > 0
            ? symbols
            : universeStore.GetAll().Select(s => s.Symbol).ToList();

        using var throttle = new SemaphoreSlim(_maxConcurrency);
        var tasks = targetSymbols.Select(async sym =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                return await GetStockSeriesAsync(sym, sessions, enrichFromGoogle: false, cancellationToken);
            }
            finally
            {
                throttle.Release();
            }
        });

        var results = await Task.WhenAll(tasks);
        return results.Where(r => r is not null).Cast<StockMarketSeriesDto>().ToList();
    }

    public async Task<(NiftyStockDefinition? Stock, string? Error)> AddCustomStockAsync(
        AddCustomStockRequest request,
        CancellationToken cancellationToken)
    {
        var rawSymbol = request.Symbol?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawSymbol))
        {
            return (null, "NSE symbol is required.");
        }

        if (rawSymbol.EndsWith(".NS", StringComparison.OrdinalIgnoreCase))
        {
            rawSymbol = rawSymbol[..^3];
        }

        if (universeStore.IsBaseNifty100(rawSymbol))
        {
            var existing = universeStore.Find(rawSymbol)!;
            return (existing, null);
        }

        var metadata = await yahooProvider.TryValidateAndGetMetadataAsync(rawSymbol, cancellationToken);
        if (metadata is null)
        {
            return (null, $"NSE symbol '{rawSymbol}' was not found on Yahoo Finance ({rawSymbol}.NS).");
        }

        var companyName = !string.IsNullOrWhiteSpace(request.CompanyName)
            ? request.CompanyName.Trim()
            : metadata.CompanyName;

        var sector = !string.IsNullOrWhiteSpace(request.Sector)
            ? request.Sector.Trim()
            : "Custom Watchlist";

        var saved = universeStore.UpsertCustom(rawSymbol, companyName, sector);
        return (saved, null);
    }
}
