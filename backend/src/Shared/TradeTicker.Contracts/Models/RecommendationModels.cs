using System.Text.Json.Serialization;

namespace TradeTicker.Contracts.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RecommendationCategory
{
    StrongBuy,
    Buy,
    Neutral,
    Sell,
    StrongSell
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WindowSignal
{
    Bullish,
    Neutral,
    Bearish
}

public sealed record SessionWindowMetricDto(
    int SessionCount,
    decimal Sma,
    decimal PriceVsSmaPct,
    decimal ReturnPct,
    decimal PeriodHigh,
    decimal PeriodLow,
    decimal PositionInRangePct,
    decimal AverageVolume,
    decimal VolumeRatio,
    WindowSignal Signal);

public sealed record StockRecommendationDto(
    string Symbol,
    string CompanyName,
    string Sector,
    bool IsCustom,
    string Exchange,
    string DataSource,
    decimal LastPrice,
    decimal PreviousClose,
    decimal DayChangePct,
    decimal Rsi14,
    long TodayVolume,
    decimal TodayVolumeRatio,
    decimal BuyOrderPct,
    decimal SellOrderPct,
    string OrderFlowSource,
    double TodayScore,
    RecommendationCategory TodayCategory,
    double CompositeScore,
    RecommendationCategory Category,
    IReadOnlyList<string> MatchedSignals,
    IReadOnlyList<SessionWindowMetricDto> SessionWindows,
    DateTimeOffset EvaluatedAtUtc);

public sealed record StockDetailResponseDto(
    StockRecommendationDto Recommendation,
    IReadOnlyList<CandleDto> Candles);

public sealed record RecommendationScanSummaryDto(
    int TotalEvaluated,
    int StrongBuyCount,
    int BuyCount,
    int NeutralCount,
    int SellCount,
    int StrongSellCount,
    int AlertsTriggered,
    DateTimeOffset ScannedAtUtc,
    IReadOnlyList<StockRecommendationDto> Recommendations);
