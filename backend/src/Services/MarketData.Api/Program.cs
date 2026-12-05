using MarketData.Api.Services;
using TradeTicker.Contracts.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<StockUniverseStore>();
builder.Services.AddHttpClient<YahooFinanceMarketProvider>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(12);
});
builder.Services.AddHttpClient<GoogleFinanceQuoteProvider>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(6);
});
builder.Services.AddScoped<MarketDataService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { Service = "MarketData.Api", Status = "Healthy" }));

app.MapGet("/api/market/nifty100", () => Results.Ok(Nifty100Universe.Stocks));

app.MapGet("/api/market/universe", (StockUniverseStore store) => Results.Ok(store.GetAll()));

app.MapGet("/api/market/search", async (
    string? q,
    MarketDataService marketDataService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(q))
    {
        return Results.Ok(Array.Empty<SymbolSuggestionDto>());
    }

    var matches = await marketDataService.SearchSymbolsAsync(q, ct);
    return Results.Ok(matches);
});

app.MapPost("/api/market/universe/custom", async (
    AddCustomStockRequest request,
    MarketDataService marketDataService,
    CancellationToken ct) =>
{
    var (stock, error) = await marketDataService.AddCustomStockAsync(request, ct);
    return stock is null
        ? Results.BadRequest(new { Message = error })
        : Results.Ok(stock);
});

app.MapDelete("/api/market/universe/custom/{symbol}", (
    string symbol,
    StockUniverseStore store) =>
{
    if (store.IsBaseNifty100(symbol))
    {
        return Results.BadRequest(new { Message = $"'{symbol.ToUpperInvariant()}' is a Nifty 100 base stock and cannot be removed." });
    }

    return store.RemoveCustom(symbol)
        ? Results.Ok(new { Removed = symbol.ToUpperInvariant() })
        : Results.NotFound(new { Message = $"Custom stock '{symbol.ToUpperInvariant()}' was not found." });
});

app.MapGet("/api/market/candles/{symbol}", async (
    string symbol,
    MarketDataService marketDataService,
    int sessions = 45,
    bool googleEnrich = true,
    CancellationToken ct = default) =>
{
    var clampedSessions = Math.Clamp(sessions, 30, 120);
    var series = await marketDataService.GetStockSeriesAsync(symbol, clampedSessions, googleEnrich, ct);
    return series is null
        ? Results.NotFound(new { Message = $"Unable to fetch NSE data for symbol '{symbol}'." })
        : Results.Ok(series);
});

app.MapPost("/api/market/candles/batch", async (
    BatchMarketDataRequest request,
    MarketDataService marketDataService,
    CancellationToken ct) =>
{
    var clampedSessions = Math.Clamp(request.Sessions, 30, 120);
    var result = await marketDataService.GetBatchSeriesAsync(request.Symbols, clampedSessions, ct);
    return Results.Ok(result);
});

app.Run();
