namespace StyleStore.ViewModels;

public class CustomerManagementViewModel
{
    public IReadOnlyList<CustomerAdminRowViewModel> Customers { get; init; } = [];
    public string? Search { get; init; }
}
