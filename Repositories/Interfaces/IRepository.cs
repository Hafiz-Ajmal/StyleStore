using System.Linq.Expressions;
namespace StyleStore.Repositories.Interfaces;

public interface IRepository<T> where T : class
{
    Task<List<T>> GetAllAsync();

    Task<T?> GetByIdAsync(int id);

    void Add(T enitity);

    void Update(T entity);

    void Delete(T entity);

    //Task SaveChangesAsync();

}