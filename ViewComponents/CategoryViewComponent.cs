using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;

namespace StyleStore.ViewComponents;

public class CategoryViewComponent : ViewComponent
{
    private const string CacheKey = "Categories";

    private readonly StyleStoreIdentityDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly ILogger<CategoryViewComponent> _logger;

    public CategoryViewComponent(
        StyleStoreIdentityDbContext context,
        IMemoryCache cache,
        ILogger<CategoryViewComponent> logger)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        // Check whether categories already exist in cache
        var categories = _cache.Get<List<Category>>(CacheKey);

        if (categories != null)
        {
            _logger.LogInformation("CACHE HIT: Categories retrieved from memory.");

            return View(categories);
        }

        // Cache miss: retrieve categories from database
        _logger.LogInformation("CACHE MISS: Fetching categories from PostgreSQL.");

        categories = await _context.Categories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .ToListAsync();

        // Store categories in cache for 10 minutes
        _cache.Set(
            CacheKey,
            categories,
            TimeSpan.FromMinutes(10)
        );

        return View(categories);
    }
}
