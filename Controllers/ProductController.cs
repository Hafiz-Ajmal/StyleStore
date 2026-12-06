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
    string? search)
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
        query = query.Where(p =>
            p.Name.Contains(search) ||
            (p.Description != null && p.Description.Contains(search))
        );
    }

    var products = await query.ToListAsync();

    ViewBag.SelectedCategory = category;
    ViewBag.Search = search;

    return View(products);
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