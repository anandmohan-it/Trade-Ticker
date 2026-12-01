using System.Globalization;
using System.Text.RegularExpressions;

namespace MarketData.Api.Services;

public sealed record GoogleQuoteSnapshot(
    decimal LastPrice,
    decimal? PreviousClose);

/// <summary>
/// Fetches near-live NSE quote attributes from Google Finance (e.g. RELIANCE:NSE).
/// Used to enrich or validate live prices alongside OHLCV session history.
/// </summary>
public sealed partial class GoogleFinanceQuoteProvider(
    HttpClient httpClient,
    ILogger<GoogleFinanceQuoteProvider> logger)
{
    public async Task<GoogleQuoteSnapshot?> TryGetLiveQuoteAsync(
        string nseSymbol,
        CancellationToken cancellationToken)
    {
        try
        {
            var encodedSymbol = Uri.EscapeDataString($"{nseSymbol}:NSE");
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://www.google.com/finance/quote/{encodedSymbol}");
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var priceMatch = LastPriceRegex().Match(html);
            if (!priceMatch.Success ||
                !decimal.TryParse(priceMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var lastPrice))
            {
                return null;
            }

            decimal? prevClose = null;
            var prevMatch = PreviousCloseRegex().Match(html);
            if (prevMatch.Success &&
                decimal.TryParse(prevMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedPrev))
            {
                prevClose = parsedPrev;
            }

            return new GoogleQuoteSnapshot(lastPrice, prevClose);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "Google Finance quote lookup skipped for {Symbol}", nseSymbol);
            return null;
        }
    }

    [GeneratedRegex(@"data-last-price=""([0-9]+(?:\.[0-9]+)?)""", RegexOptions.Compiled)]
    private static partial Regex LastPriceRegex();

    [GeneratedRegex(@"data-previous-close=""([0-9]+(?:\.[0-9]+)?)""", RegexOptions.Compiled)]
    private static partial Regex PreviousCloseRegex();
}
