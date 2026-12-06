namespace StyleStore.Repositories.Interfaces;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync();

}
