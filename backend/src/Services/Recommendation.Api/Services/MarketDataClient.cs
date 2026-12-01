using System.Net.Http.Json;
using TradeTicker.Contracts.Models;

namespace Recommendation.Api.Services;

public sealed class MarketDataClient(HttpClient httpClient)
{
    public async Task<IReadOnlyList<NiftyStockDefinition>> GetUniverseAsync(CancellationToken ct)
    {
        var response = await httpClient.GetAsync("/api/market/universe", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<NiftyStockDefinition>>(cancellationToken: ct)
               ?? [];
    }

    public async Task<StockMarketSeriesDto?> GetSeriesAsync(
        string symbol,
        int sessions,
        bool googleEnrich,
        CancellationToken ct)
    {
        var response = await httpClient.GetAsync(
            $"/api/market/candles/{Uri.EscapeDataString(symbol)}?sessions={sessions}&googleEnrich={googleEnrich}",
            ct);

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        return await response.Content.ReadFromJsonAsync<StockMarketSeriesDto>(cancellationToken: ct);
    }

    public async Task<IReadOnlyList<StockMarketSeriesDto>> GetBatchAsync(
        IReadOnlyList<string> symbols,
        int sessions,
        CancellationToken ct)
    {
        var response = await httpClient.PostAsJsonAsync(
            "/api/market/candles/batch",
            new BatchMarketDataRequest(symbols, sessions),
            ct);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<StockMarketSeriesDto>>(cancellationToken: ct)
               ?? [];
    }
}
