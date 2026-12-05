using System.Text.Json;
using TradeTicker.Contracts.Models;

namespace MarketData.Api.Services;

public sealed record SymbolMetadataResult(
    string Symbol,
    string CompanyName);

/// <summary>
/// Fetches daily OHLCV candles and intraday 5-minute intervals for NSE (.NS) stocks via Yahoo Finance Chart API.
/// </summary>
public sealed class YahooFinanceMarketProvider(
    HttpClient httpClient,
    ILogger<YahooFinanceMarketProvider> logger)
{
    public async Task<SymbolMetadataResult?> TryValidateAndGetMetadataAsync(
        string nseSymbol,
        CancellationToken cancellationToken)
    {
        var normalized = nseSymbol.Trim().ToUpperInvariant();
        var yahooSymbol = $"{normalized}.NS";
        var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(yahooSymbol)}?range=5d&interval=1d";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("chart", out var chart) ||
                !chart.TryGetProperty("result", out var results) ||
                results.ValueKind != JsonValueKind.Array ||
                results.GetArrayLength() == 0)
            {
                return null;
            }

            var meta = results[0].GetProperty("meta");
            var name = TryGetString(meta, "longName")
                       ?? TryGetString(meta, "shortName")
                       ?? normalized;

            return new SymbolMetadataResult(normalized, name);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed validating symbol {Symbol}", yahooSymbol);
            return null;
        }
    }

    public async Task<IReadOnlyList<SymbolSuggestionDto>> SearchNseSymbolsAsync(
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        var trimmed = query.Trim();
        if (trimmed.Length < 2)
        {
            return [];
        }

        var url = $"https://query1.finance.yahoo.com/v1/finance/search?q={Uri.EscapeDataString(trimmed)}&quotesCount=20&newsCount=0&enableFuzzyQuery=true";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("quotes", out var quotes) ||
                quotes.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var results = new List<SymbolSuggestionDto>();
            foreach (var q in quotes.EnumerateArray())
            {
                var rawSym = TryGetString(q, "symbol");
                if (string.IsNullOrWhiteSpace(rawSym) ||
                    !rawSym.EndsWith(".NS", StringComparison.OrdinalIgnoreCase) ||
                    rawSym.StartsWith('^'))
                {
                    continue;
                }

                var quoteType = TryGetString(q, "quoteType");
                if (!string.IsNullOrWhiteSpace(quoteType) &&
                    !quoteType.Equals("EQUITY", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var symbol = rawSym[..^3].ToUpperInvariant();
                var companyName = TryGetString(q, "longname")
                                  ?? TryGetString(q, "shortname")
                                  ?? symbol;
                var sector = TryGetString(q, "sectorDisp")
                             ?? TryGetString(q, "sector")
                             ?? "NSE Equity";

                results.Add(new SymbolSuggestionDto(
                    symbol,
                    companyName,
                    sector,
                    "NSE",
                    InWatchlist: false));

                if (results.Count >= limit)
                {
                    break;
                }
            }

            return results;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "NSE symbol search failed for query '{Query}'", trimmed);
            return [];
        }
    }

    public async Task<StockMarketSeriesDto?> GetNseSeriesAsync(
        NiftyStockDefinition stock,
        int sessions,
        CancellationToken cancellationToken)
    {
        var yahooSymbol = $"{stock.Symbol}.NS";
        var range = sessions > 60 ? "6mo" : "3mo";
        var dailyUrl = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(yahooSymbol)}?range={range}&interval=1d";

        var dailyTask = FetchDailyAsync(stock, dailyUrl, sessions, cancellationToken);
        var intradayTask = FetchIntradayOrderFlowAsync(yahooSymbol, cancellationToken);

        await Task.WhenAll(dailyTask, intradayTask);

        var daily = await dailyTask;
        if (daily is null)
        {
            return null;
        }

        var intraday = await intradayTask;
        if (intraday is null)
        {
            var latestCandle = daily.Candles[^1];
            var bullish = latestCandle.Close >= latestCandle.Open;
            var buyVol = bullish ? latestCandle.Volume : 0L;
            var sellVol = bullish ? 0L : latestCandle.Volume;
            intraday = new IntradayOrderFlowDto(
                latestCandle.Volume,
                buyVol,
                sellVol,
                bullish ? 100m : 0m,
                bullish ? 0m : 100m,
                "DailyCandleFallback");
        }

        return daily with { TodayOrderFlow = intraday };
    }

    private async Task<StockMarketSeriesDto?> FetchDailyAsync(
        NiftyStockDefinition stock,
        string url,
        int sessions,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Yahoo Finance returned {StatusCode} for {Symbol}", response.StatusCode, stock.Symbol);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("chart", out var chart) ||
                !chart.TryGetProperty("result", out var results) ||
                results.ValueKind != JsonValueKind.Array ||
                results.GetArrayLength() == 0)
            {
                return null;
            }

            var result = results[0];
            var meta = result.GetProperty("meta");
            var timestamps = result.GetProperty("timestamp");
            var quote = result.GetProperty("indicators").GetProperty("quote")[0];

            var opens = quote.GetProperty("open");
            var highs = quote.GetProperty("high");
            var lows = quote.GetProperty("low");
            var closes = quote.GetProperty("close");
            var volumes = quote.GetProperty("volume");

            var istOffset = TimeSpan.FromMinutes(330);
            var candlesByDate = new Dictionary<DateOnly, CandleDto>();

            var count = timestamps.GetArrayLength();
            for (var i = 0; i < count; i++)
            {
                var closeVal = ReadDecimal(closes, i);
                if (closeVal is null || closeVal <= 0)
                {
                    continue;
                }

                var unixSeconds = timestamps[i].GetInt64();
                var istDate = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToOffset(istOffset).DateTime);

                var openVal = ReadDecimal(opens, i) ?? closeVal.Value;
                var highVal = ReadDecimal(highs, i) ?? Math.Max(openVal, closeVal.Value);
                var lowVal = ReadDecimal(lows, i) ?? Math.Min(openVal, closeVal.Value);
                var volumeVal = ReadLong(volumes, i) ?? 0L;

                candlesByDate[istDate] = new CandleDto(
                    istDate,
                    decimal.Round(openVal, 2),
                    decimal.Round(highVal, 2),
                    decimal.Round(lowVal, 2),
                    decimal.Round(closeVal.Value, 2),
                    volumeVal);
            }

            if (candlesByDate.Count == 0)
            {
                return null;
            }

            var orderedCandles = candlesByDate.Values
                .OrderBy(c => c.Date)
                .TakeLast(Math.Max(sessions, 35))
                .ToList();

            var lastPrice = meta.TryGetProperty("regularMarketPrice", out var rmp) && rmp.ValueKind == JsonValueKind.Number
                ? decimal.Round(rmp.GetDecimal(), 2)
                : orderedCandles[^1].Close;

            var previousClose = orderedCandles.Count >= 2
                ? orderedCandles[^2].Close
                : meta.TryGetProperty("chartPreviousClose", out var cpc) && cpc.ValueKind == JsonValueKind.Number
                    ? decimal.Round(cpc.GetDecimal(), 2)
                    : lastPrice;

            var dayChangePct = previousClose > 0
                ? decimal.Round(((lastPrice - previousClose) / previousClose) * 100m, 2)
                : 0m;

            var placeholderFlow = new IntradayOrderFlowDto(0, 0, 0, 50m, 50m, "Pending");

            return new StockMarketSeriesDto(
                stock.Symbol,
                stock.CompanyName,
                stock.Sector,
                stock.IsCustom,
                "INR",
                "NSE",
                "YahooFinance(.NS)",
                lastPrice,
                previousClose,
                dayChangePct,
                placeholderFlow,
                DateTimeOffset.UtcNow,
                orderedCandles);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed fetching Yahoo Finance daily data for {Symbol}", stock.Symbol);
            return null;
        }
    }

    private async Task<IntradayOrderFlowDto?> FetchIntradayOrderFlowAsync(
        string yahooSymbol,
        CancellationToken cancellationToken)
    {
        var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(yahooSymbol)}?range=1d&interval=5m";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("chart", out var chart) ||
                !chart.TryGetProperty("result", out var results) ||
                results.ValueKind != JsonValueKind.Array ||
                results.GetArrayLength() == 0)
            {
                return null;
            }

            var result = results[0];
            var meta = result.GetProperty("meta");
            if (!result.TryGetProperty("timestamp", out var timestamps) ||
                !result.TryGetProperty("indicators", out var indicators))
            {
                return null;
            }

            var quote = indicators.GetProperty("quote")[0];
            var opens = quote.GetProperty("open");
            var closes = quote.GetProperty("close");
            var volumes = quote.GetProperty("volume");

            long buyVol = 0;
            long sellVol = 0;
            long totalIntervalVol = 0;
            decimal? prevClose = null;

            var count = timestamps.GetArrayLength();
            for (var i = 0; i < count; i++)
            {
                var closeVal = ReadDecimal(closes, i);
                var openVal = ReadDecimal(opens, i);
                var volVal = ReadLong(volumes, i) ?? 0L;
                if (closeVal is null || volVal <= 0)
                {
                    if (closeVal is not null) prevClose = closeVal;
                    continue;
                }

                totalIntervalVol += volVal;
                var openOrPrev = openVal ?? prevClose ?? closeVal.Value;

                if (closeVal.Value > openOrPrev)
                {
                    buyVol += volVal;
                }
                else if (closeVal.Value < openOrPrev)
                {
                    sellVol += volVal;
                }
                else if (prevClose is not null && closeVal.Value > prevClose.Value)
                {
                    buyVol += volVal;
                }
                else if (prevClose is not null && closeVal.Value < prevClose.Value)
                {
                    sellVol += volVal;
                }
                else
                {
                    var half = volVal / 2;
                    buyVol += half;
                    sellVol += volVal - half;
                }

                prevClose = closeVal.Value;
            }

            var metaVol = meta.TryGetProperty("regularMarketVolume", out var rmv) && rmv.ValueKind == JsonValueKind.Number
                ? rmv.GetInt64()
                : totalIntervalVol;

            var effectiveTotal = buyVol + sellVol;
            if (effectiveTotal <= 0)
            {
                return null;
            }

            var buyPct = decimal.Round((buyVol / (decimal)effectiveTotal) * 100m, 1);
            var sellPct = decimal.Round(100m - buyPct, 1);

            return new IntradayOrderFlowDto(
                Math.Max(metaVol, totalIntervalVol),
                buyVol,
                sellVol,
                buyPct,
                sellPct,
                "Intraday5mFlow");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "Intraday 5m order-flow lookup skipped for {Symbol}", yahooSymbol);
            return null;
        }
    }

    private static string? TryGetString(JsonElement el, string prop)
    {
        return el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;
    }

    private static decimal? ReadDecimal(JsonElement array, int index)
    {
        if (index >= array.GetArrayLength()) return null;
        var el = array[index];
        return el.ValueKind == JsonValueKind.Number ? el.GetDecimal() : null;
    }

    private static long? ReadLong(JsonElement array, int index)
    {
        if (index >= array.GetArrayLength()) return null;
        var el = array[index];
        return el.ValueKind == JsonValueKind.Number ? el.GetInt64() : null;
    }
}
