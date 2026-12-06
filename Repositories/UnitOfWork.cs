using StyleStore.Areas.Identity.Data;
using StyleStore.Repositories.Interfaces;

namespace StyleStore.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly StyleStoreIdentityDbContext _context;

    public UnitOfWork(StyleStoreIdentityDbContext context)
    {
        _context = context;
    }

    public Task<int> SaveChangesAsync()
    {
        return _context.SaveChangesAsync();
    }
}