using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;
using StyleStore.Repositories.Interfaces;

namespace StyleStore.Controllers;

public class ProductController : Controller
{
    private readonly StyleStoreIdentityDbContext _context;
    private readonly IProductRepository _productRepository;

    private readonly IRepository<Product> _products;
    private readonly IUnitOfWork _unitOfWork;

    public ProductController(
     StyleStoreIdentityDbContext context,
     IProductRepository productRepository, IUnitOfWork unitOfWork, IRepository<Product> products)
    {
        _context = context;
        _productRepository = productRepository;
        _unitOfWork = unitOfWork;
        _products = products;
    }

    public async Task<IActionResult> Index(
    string? category,
    string? search,
    string? sort = "name",
    int page = 1)
{
    var query = _context.Products
        .AsNoTracking()
        .Include(p => p.Category)
        .Where(p => p.IsActive && p.Category.IsActive);

    // Filter by selected category
    if (!string.IsNullOrWhiteSpace(category))
    {
        query = query.Where(
            p => p.Category.Name == category
        );
    }

    // Search by product name or description
    if (!string.IsNullOrWhiteSpace(search))
    {
        search = search.Trim();
        query = query.Where(p =>
            EF.Functions.ILike(p.Name, $"%{search}%") ||
            (p.Description != null && EF.Functions.ILike(p.Description, $"%{search}%"))
        );
    }

    var totalProducts = await query.CountAsync();
    const int pageSize = 12;
    var pageCount = Math.Max(1, (int)Math.Ceiling(totalProducts / (double)pageSize));
    page = Math.Clamp(page, 1, pageCount);

    query = sort?.ToLowerInvariant() switch
    {
        "price-asc" => query.OrderBy(p => p.Price).ThenBy(p => p.Name),
        "price-desc" => query.OrderByDescending(p => p.Price).ThenBy(p => p.Name),
        "newest" => query.OrderByDescending(p => p.Id),
        _ => query.OrderBy(p => p.Name)
    };

    var products = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

    ViewBag.SelectedCategory = category;
    ViewBag.Search = search;
    ViewBag.Sort = sort;
    ViewBag.Page = page;
    ViewBag.PageCount = pageCount;

    return View(products);
}

    [HttpGet("Product/Detail/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        if (id <= 0)
            return BadRequest();

        var product = await _productRepository.GetDetailsAsync(id);
        if (product == null)
            return NotFound();

        return View(product);
    }
    public async Task<IActionResult> Filter(int? categoryId)
    {

        var query = _context.Products.Where(p => p.IsActive && p.Category.IsActive);
        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }
        var products = await query.Select(p => new
        {
            id = p.Id,
            name = p.Name,
            description = p.Description,
            price = p.Price,
            stockQuantity = p.StockQuantity,
            imageUrl = p.ImageUrl,
            categoryName = p.Category.Name

        }).ToListAsync();

        return Json(products);
    }


    [HttpGet]
    public async Task<IActionResult> GetDetails(int id)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var product = await _productRepository.GetDetailsAsync(id);

        if (product == null)
        {
            return NotFound();
        }

        return Json(product);
    }
    // public async Task<IActionResult> Create(Product product)
    // {
    //     // Repository adds the product
    //     _productRepository.Add(product);

    //     // UnitOfWork saves pending changes
    //     await _unitOfWork.SaveChangesAsync();

    //     return RedirectToAction("Index");
    // }
}
