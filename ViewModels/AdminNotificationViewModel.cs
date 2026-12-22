namespace StyleStore.ViewModels;

public class AdminNotificationViewModel
{
    public int? Id { get; init; }
    public int OrderId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
    public bool IsRead { get; init; }
    public string Url => $"/Admin/Orders/Details/{OrderId}";
}
