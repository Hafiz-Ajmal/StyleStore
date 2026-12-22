using StyleStore.Models;

namespace StyleStore.ViewModels;

public class CustomerHomeViewModel
{
    public IReadOnlyList<Category> Categories { get; init; } = [];
    public IReadOnlyList<Product> FeaturedProducts { get; init; } = [];
}
