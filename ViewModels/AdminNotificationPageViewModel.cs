namespace StyleStore.ViewModels;

public class AdminNotificationPageViewModel
{
    public bool PersistenceAvailable { get; init; }
    public IReadOnlyList<AdminNotificationViewModel> Notifications { get; init; } = [];
}
