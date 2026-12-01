using Microsoft.AspNetCore.SignalR;

namespace Notification.Api.Hubs;

public sealed class AlertsHub : Hub
{
    public Task SubscribeCategories(string[] categories)
    {
        return Groups.AddToGroupAsync(Context.ConnectionId, "all-alerts");
    }

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "all-alerts");
        await base.OnConnectedAsync();
    }
}
