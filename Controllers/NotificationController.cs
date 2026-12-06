using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using StyleStore.Hubs;

namespace StyleStore.Controllers;

public class NotificationController : Controller
{
    private readonly IHubContext<NotificationHub> _hubContext;

    public NotificationController(
        IHubContext<NotificationHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task<IActionResult> Test()
    {
        await _hubContext.Clients.All.SendAsync(
            "ReceiveNotification",
            "Hello! SignalR is working in StyleStore!"
        );

        return Content("Notification sent!");
    }
}