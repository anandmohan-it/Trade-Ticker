using TradeTicker.Contracts.Models;

namespace Recommendation.Api.Services;

/// <summary>
/// Evaluates stock price action across 5, 10, 15, 20, 25, and 30 trading sessions
/// combined with today's buy/sell order flow percentage and volume of trades.
/// </summary>
public sealed class SessionRecommendationEngine
{
    public static readonly int[] SessionHorizons = [5, 10, 15, 20, 25, 30];

    public StockRecommendationDto Evaluate(StockMarketSeriesDto series)
    {
        var candles = series.Candles;
        var lastPrice = series.LastPrice > 0 ? series.LastPrice : candles[^1].Close;
        var latestVolume = candles[^1].Volume;

        var windows = new List<SessionWindowMetricDto>(SessionHorizons.Length);
        foreach (var horizon in SessionHorizons)
        {
            var slice = candles.TakeLast(Math.Min(horizon, candles.Count)).ToList();
            var sma = slice.Average(c => c.Close);
            var priceVsSmaPct = sma > 0 ? ((lastPrice - sma) / sma) * 100m : 0m;

            var startClose = slice[0].Close;
            var returnPct = startClose > 0 ? ((lastPrice - startClose) / startClose) * 100m : 0m;

            var periodHigh = slice.Max(c => c.High);
            var periodLow = slice.Min(c => c.Low);
            var range = periodHigh - periodLow;
            var positionInRangePct = range > 0 ? ((lastPrice - periodLow) / range) * 100m : 50m;

            var avgVolume = (decimal)slice.Average(c => (double)c.Volume);
            var volumeRatio = avgVolume > 0 ? latestVolume / avgVolume : 1m;

            var signal = DetermineWindowSignal(priceVsSmaPct, returnPct);

            windows.Add(new SessionWindowMetricDto(
                horizon,
                decimal.Round(sma, 2),
                decimal.Round(priceVsSmaPct, 2),
                decimal.Round(returnPct, 2),
                decimal.Round(periodHigh, 2),
                decimal.Round(periodLow, 2),
                decimal.Round(positionInRangePct, 1),
                decimal.Round(avgVolume, 0),
                decimal.Round(volumeRatio, 2),
                signal));
        }

        var rsi14 = ComputeRsi14(candles);
        var (sessionScore, reasons) = ComputeSessionScoreAndReasons(windows, rsi14, lastPrice);

        var w20 = windows.First(w => w.SessionCount == 20);
        var todayVolume = series.TodayOrderFlow.TodayVolume > 0
            ? series.TodayOrderFlow.TodayVolume
            : latestVolume;
        var todayVolumeRatio = w20.AverageVolume > 0
            ? decimal.Round(todayVolume / w20.AverageVolume, 2)
            : 1m;

        var buyOrderPct = series.TodayOrderFlow.BuyOrderPct;
        var sellOrderPct = series.TodayOrderFlow.SellOrderPct;
        var todayScore = ComputeTodayScore(buyOrderPct, sellOrderPct, todayVolumeRatio);
        var todayCategory = ClassifyToday(todayScore, buyOrderPct, sellOrderPct, todayVolumeRatio);

        AddTodayReasons(reasons, buyOrderPct, sellOrderPct, todayVolumeRatio, todayCategory);

        // Blend 65% multi-session trend (5D–30D) with 35% today's buy/sell order % & volume of trades
        var compositeScore = Math.Clamp((sessionScore * 0.65) + (todayScore * 0.35), -100.0, 100.0);
        var overallCategory = ClassifyOverall(compositeScore);

        return new StockRecommendationDto(
            series.Symbol,
            series.CompanyName,
            series.Sector,
            series.IsCustom,
            series.Exchange,
            series.DataSource,
            lastPrice,
            series.PreviousClose,
            series.DayChangePct,
            decimal.Round(rsi14, 1),
            todayVolume,
            todayVolumeRatio,
            buyOrderPct,
            sellOrderPct,
            series.TodayOrderFlow.OrderFlowSource,
            Math.Round(todayScore, 1),
            todayCategory,
            Math.Round(compositeScore, 1),
            overallCategory,
            reasons,
            windows,
            DateTimeOffset.UtcNow);
    }

    private static double ComputeTodayScore(
        decimal buyOrderPct,
        decimal sellOrderPct,
        decimal todayVolumeRatio)
    {
        var netImbalance = (double)(buyOrderPct - sellOrderPct); // -100 .. +100
        var volumeWeight = todayVolumeRatio switch
        {
            >= 2.0m => 1.5,
            >= 1.3m => 1.25,
            >= 0.8m => 1.0,
            _ => 0.75
        };

        return Math.Clamp(netImbalance * volumeWeight, -100.0, 100.0);
    }

    private static RecommendationCategory ClassifyToday(
        double todayScore,
        decimal buyOrderPct,
        decimal sellOrderPct,
        decimal todayVolumeRatio)
    {
        if (todayScore >= 35.0 || (buyOrderPct >= 64m && todayVolumeRatio >= 1.1m))
            return RecommendationCategory.StrongBuy;
        if (todayScore >= 12.0)
            return RecommendationCategory.Buy;
        if (todayScore <= -35.0 || (sellOrderPct >= 64m && todayVolumeRatio >= 1.1m))
            return RecommendationCategory.StrongSell;
        if (todayScore <= -12.0)
            return RecommendationCategory.Sell;
        return RecommendationCategory.Neutral;
    }

    private static void AddTodayReasons(
        List<string> reasons,
        decimal buyOrderPct,
        decimal sellOrderPct,
        decimal todayVolumeRatio,
        RecommendationCategory todayCategory)
    {
        if (buyOrderPct >= 58m)
        {
            reasons.Insert(0, $"Today Buy Orders {buyOrderPct:F1}% vs Sell {sellOrderPct:F1}%");
        }
        else if (sellOrderPct >= 58m)
        {
            reasons.Insert(0, $"Today Sell Orders {sellOrderPct:F1}% vs Buy {buyOrderPct:F1}%");
        }
        else
        {
            reasons.Add($"Today Balanced Orders ({buyOrderPct:F1}% Buy / {sellOrderPct:F1}% Sell)");
        }

        if (todayVolumeRatio >= 1.4m)
        {
            reasons.Insert(Math.Min(1, reasons.Count), $"High Today Volume ({todayVolumeRatio:F2}x 20D avg)");
        }
        else if (todayCategory is RecommendationCategory.StrongBuy or RecommendationCategory.StrongSell)
        {
            reasons.Insert(Math.Min(1, reasons.Count), $"Today Call: {todayCategory}");
        }
    }

    private static WindowSignal DetermineWindowSignal(decimal priceVsSmaPct, decimal returnPct)
    {
        if (priceVsSmaPct >= 0.4m && returnPct > 0m) return WindowSignal.Bullish;
        if (priceVsSmaPct <= -0.4m && returnPct < 0m) return WindowSignal.Bearish;
        return WindowSignal.Neutral;
    }

    private static (double Score, List<string> Signals) ComputeSessionScoreAndReasons(
        IReadOnlyList<SessionWindowMetricDto> windows,
        decimal rsi14,
        decimal lastPrice)
    {
        double score = 0;
        var reasons = new List<string>();

        foreach (var w in windows)
        {
            var smaContribution = Math.Clamp((double)w.PriceVsSmaPct * 1.4, -7.0, 7.0);
            var returnContribution = Math.Clamp((double)w.ReturnPct * 0.6, -5.0, 5.0);
            score += smaContribution + returnContribution;
        }

        var bullishCount = windows.Count(w => w.Signal == WindowSignal.Bullish);
        var bearishCount = windows.Count(w => w.Signal == WindowSignal.Bearish);

        score += (bullishCount - bearishCount) * 2.5;

        if (bullishCount == SessionHorizons.Length)
        {
            reasons.Add("Bullish across all 6 windows (5D–30D)");
        }
        else if (bearishCount == SessionHorizons.Length)
        {
            reasons.Add("Bearish across all 6 windows (5D–30D)");
        }
        else if (bullishCount >= 4)
        {
            reasons.Add($"Bullish in {bullishCount}/6 session windows");
        }
        else if (bearishCount >= 4)
        {
            reasons.Add($"Bearish in {bearishCount}/6 session windows");
        }

        var w30 = windows[^1];
        if (w30.PositionInRangePct >= 90m)
        {
            score += 5.0;
            reasons.Add("Near 30-session high breakout");
        }
        else if (w30.PositionInRangePct <= 10m)
        {
            score -= 5.0;
            reasons.Add("Near 30-session low breakdown");
        }

        if (rsi14 is >= 55m and <= 74m)
        {
            score += 5.0;
            reasons.Add($"Healthy bullish RSI ({rsi14:F1})");
        }
        else if (rsi14 is >= 26m and <= 45m)
        {
            score -= 5.0;
            reasons.Add($"Bearish momentum RSI ({rsi14:F1})");
        }
        else if (rsi14 > 78m)
        {
            reasons.Add($"Overbought RSI ({rsi14:F1})");
        }
        else if (rsi14 < 25m)
        {
            reasons.Add($"Oversold RSI ({rsi14:F1})");
        }

        var w5 = windows[0];
        if (lastPrice > w5.Sma && w5.Sma > w30.Sma)
        {
            reasons.Add("5D SMA > 30D SMA golden alignment");
        }
        else if (lastPrice < w5.Sma && w5.Sma < w30.Sma)
        {
            reasons.Add("5D SMA < 30D SMA death alignment");
        }

        return (Math.Clamp(score, -100.0, 100.0), reasons);
    }

    private static RecommendationCategory ClassifyOverall(double score) => score switch
    {
        >= 50.0 => RecommendationCategory.StrongBuy,
        >= 18.0 => RecommendationCategory.Buy,
        <= -50.0 => RecommendationCategory.StrongSell,
        <= -18.0 => RecommendationCategory.Sell,
        _ => RecommendationCategory.Neutral
    };

    private static decimal ComputeRsi14(IReadOnlyList<CandleDto> candles)
    {
        if (candles.Count < 15)
        {
            return 50m;
        }

        var slice = candles.TakeLast(15).ToList();
        decimal gains = 0m;
        decimal losses = 0m;

        for (var i = 1; i < slice.Count; i++)
        {
            var delta = slice[i].Close - slice[i - 1].Close;
            if (delta >= 0) gains += delta;
            else losses += Math.Abs(delta);
        }

        var avgGain = gains / 14m;
        var avgLoss = losses / 14m;

        if (avgLoss == 0m) return avgGain == 0m ? 50m : 100m;
        var rs = avgGain / avgLoss;
        return 100m - (100m / (1m + rs));
    }
}
