using System.Net.Http.Json;
using TradeTicker.Contracts.Models;

namespace Recommendation.Api.Services;

public sealed class NotificationClient(
    HttpClient httpClient,
    ILogger<NotificationClient> logger)
{
    public async Task PublishAlertAsync(PublishAlertRequest alert, CancellationToken ct)
    {
        try
        {
            var response = await httpClient.PostAsJsonAsync("/api/notifications/publish", alert, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Notification.Api returned {StatusCode} for {Symbol}", response.StatusCode, alert.Symbol);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed publishing alert to Notification.Api for {Symbol}", alert.Symbol);
        }
    }
}
