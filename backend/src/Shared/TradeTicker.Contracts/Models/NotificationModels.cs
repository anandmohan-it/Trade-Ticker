namespace TradeTicker.Contracts.Models;

public sealed record StockAlertDto(
    Guid AlertId,
    string Symbol,
    string CompanyName,
    string Sector,
    decimal LastPrice,
    decimal DayChangePct,
    double CompositeScore,
    RecommendationCategory Category,
    string ReasonSummary,
    DateTimeOffset TriggeredAtUtc);

public sealed record PublishAlertRequest(
    string Symbol,
    string CompanyName,
    string Sector,
    decimal LastPrice,
    decimal DayChangePct,
    double CompositeScore,
    RecommendationCategory Category,
    string ReasonSummary);
