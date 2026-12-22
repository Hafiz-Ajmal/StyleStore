using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;

namespace StyleStore.Hubs;

[Authorize(Policy = "AdminPortalAccess")]
public class NotificationHub : Hub
{
    private readonly ILogger<NotificationHub> _logger;

    public NotificationHub(ILogger<NotificationHub> logger) => _logger = logger;

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole("Admin") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
            _logger.LogInformation("Authorized Admin SignalR connection {ConnectionId} joined the admin notification group.", Context.ConnectionId);
        }
        else
        {
            _logger.LogWarning("An authorized non-Admin principal connected to the Admin notification hub; group membership was denied.");
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (exception is null)
            _logger.LogInformation("Admin notification SignalR connection {ConnectionId} disconnected.", Context.ConnectionId);
        else
            _logger.LogWarning(exception, "Admin notification SignalR connection {ConnectionId} disconnected unexpectedly.", Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
