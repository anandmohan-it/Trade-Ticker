using Recommendation.Api.Services;
using TradeTicker.Contracts.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton<SessionRecommendationEngine>();
builder.Services.AddSingleton<RecommendationCoordinator>();
builder.Services.AddHostedService<Nifty100ScannerHostedService>();

var marketDataBaseUrl = builder.Configuration["Services:MarketDataBaseUrl"] ?? "http://localhost:5101";
var notificationBaseUrl = builder.Configuration["Services:NotificationBaseUrl"] ?? "http://localhost:5103";

builder.Services.AddHttpClient<MarketDataClient>(client =>
{
    client.BaseAddress = new Uri(marketDataBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(45);
});

builder.Services.AddHttpClient<NotificationClient>(client =>
{
    client.BaseAddress = new Uri(notificationBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { Service = "Recommendation.Api", Status = "Healthy" }));

app.MapGet("/api/recommendations", async (
    RecommendationCoordinator coordinator,
    RecommendationCategory? category = null,
    string? sector = null,
    string? search = null,
    CancellationToken ct = default) =>
{
    var summary = await coordinator.GetCurrentRecommendationsAsync(category, sector, search, ct);
    return Results.Ok(summary);
});

app.MapGet("/api/recommendations/{symbol}", async (
    string symbol,
    RecommendationCoordinator coordinator,
    bool triggerAlert = false,
    CancellationToken ct = default) =>
{
    var detail = await coordinator.GetStockDetailAsync(symbol, triggerAlert, ct);
    return detail is null
        ? Results.NotFound(new { Message = $"No data found for symbol '{symbol}'." })
        : Results.Ok(detail);
});

app.MapDelete("/api/recommendations/{symbol}", (
    string symbol,
    RecommendationCoordinator coordinator) =>
{
    coordinator.RemoveFromCache(symbol);
    return Results.Ok(new { Removed = symbol.ToUpperInvariant() });
});

app.MapPost("/api/recommendations/scan", async (
    RecommendationCoordinator coordinator,
    bool forceAlerts = false,
    string? watchCategories = null,
    CancellationToken ct = default) =>
{
    HashSet<RecommendationCategory>? parsedCategories = null;
    if (!string.IsNullOrWhiteSpace(watchCategories))
    {
        parsedCategories = watchCategories
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(raw => Enum.TryParse<RecommendationCategory>(raw, ignoreCase: true, out var cat) ? cat : (RecommendationCategory?)null)
            .Where(cat => cat.HasValue)
            .Select(cat => cat!.Value)
            .ToHashSet();
    }

    var result = await coordinator.ScanNifty100Async(forceAlerts, parsedCategories, ct);
    return Results.Ok(result);
});

app.Run();
