using Microsoft.AspNetCore.SignalR;
using Notification.Api.Hubs;
using Notification.Api.Services;
using TradeTicker.Contracts.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddSingleton<AlertStore>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("FrontendPolicy");

app.MapGet("/health", () => Results.Ok(new { Service = "Notification.Api", Status = "Healthy" }));

app.MapGet("/api/notifications/recent", (AlertStore store, int take = 30) =>
    Results.Ok(store.GetRecent(take)));

app.MapPost("/api/notifications/publish", async (
    PublishAlertRequest request,
    AlertStore store,
    IHubContext<AlertsHub> hubContext,
    CancellationToken ct) =>
{
    var alert = store.Add(request);
    await hubContext.Clients.All.SendAsync("ReceiveStockAlert", alert, ct);
    return Results.Ok(alert);
});

app.MapPost("/api/notifications/test", async (
    AlertStore store,
    IHubContext<AlertsHub> hubContext,
    CancellationToken ct) =>
{
    var sample = new PublishAlertRequest(
        "RELIANCE",
        "Reliance Industries Ltd.",
        "Energy",
        1369.10m,
        1.85m,
        74.5,
        RecommendationCategory.StrongBuy,
        "Test Alert: Bullish across 5, 10, 15, 20, 25, 30 trading sessions");

    var alert = store.Add(sample);
    await hubContext.Clients.All.SendAsync("ReceiveStockAlert", alert, ct);
    return Results.Ok(alert);
});

app.MapHub<AlertsHub>("/hubs/alerts");

app.Run();
