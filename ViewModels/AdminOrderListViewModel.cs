using StyleStore.Models;

namespace StyleStore.ViewModels;

public class AdminOrderListViewModel
{
    public IReadOnlyList<StoreOrder> Orders { get; init; } = [];
    public string? Search { get; init; }
    public string? Status { get; init; }
    public int TotalOrders { get; init; }
    public int PendingOrders { get; init; }
    public int ProcessingOrders { get; init; }
    public int CompletedOrders { get; init; }
}
