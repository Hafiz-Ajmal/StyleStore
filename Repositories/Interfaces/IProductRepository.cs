using StyleStore.Models;

namespace StyleStore.Repositories.Interfaces;

public interface IProductRepository
{
    Task<Product?> GetDetailsAsync(int id);
}