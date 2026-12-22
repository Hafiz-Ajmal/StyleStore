using StyleStore.Models;

namespace StyleStore.ViewModels;

public class AdminProductListViewModel
{
    public IReadOnlyList<Product> Products { get; init; } = [];
    public IReadOnlyList<Category> Categories { get; init; } = [];
    public int? CategoryId { get; init; }
    public string? Search { get; init; }
    public bool? Active { get; init; }
    public int Page { get; init; }
    public int PageCount { get; init; }
    public int TotalProducts { get; init; }
}
