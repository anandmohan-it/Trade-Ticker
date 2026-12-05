namespace TradeTicker.Contracts.Models;

public sealed record CandleDto(
    DateOnly Date,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume);

public sealed record IntradayOrderFlowDto(
    long TodayVolume,
    long BuyVolume,
    long SellVolume,
    decimal BuyOrderPct,
    decimal SellOrderPct,
    string OrderFlowSource);

public sealed record StockMarketSeriesDto(
    string Symbol,
    string CompanyName,
    string Sector,
    bool IsCustom,
    string Currency,
    string Exchange,
    string DataSource,
    decimal LastPrice,
    decimal PreviousClose,
    decimal DayChangePct,
    IntradayOrderFlowDto TodayOrderFlow,
    DateTimeOffset FetchedAtUtc,
    IReadOnlyList<CandleDto> Candles);

public sealed record BatchMarketDataRequest(
    IReadOnlyList<string> Symbols,
    int Sessions = 45);

public sealed record AddCustomStockRequest(
    string Symbol,
    string? CompanyName = null,
    string? Sector = null);

public sealed record SymbolSuggestionDto(
    string Symbol,
    string CompanyName,
    string Sector,
    string Exchange,
    bool InWatchlist);
