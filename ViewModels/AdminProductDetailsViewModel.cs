using StyleStore.Models;

namespace StyleStore.ViewModels;

public class AdminProductDetailsViewModel
{
    public Product Product { get; init; } = null!;
    public bool HasOrderHistory { get; init; }
    public int CartReferences { get; init; }
}
