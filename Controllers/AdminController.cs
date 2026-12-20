using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using StyleStore.Models;
using Microsoft.Extensions.Caching.Memory;

namespace StyleStore.Controllers;

[Authorize(Policy = "AdminPortalAccess")]
public class AdminController : Controller
{
    private readonly StyleStoreIdentityDbContext _context;
    private readonly IMemoryCache _cache;

    public AdminController(StyleStoreIdentityDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IActionResult> Index()
    {
        var dashboard = new AdminDashboardViewModel
        {
            TotalProducts = await _context.Products.CountAsync(),

            TotalCategories = await _context.Categories.CountAsync(),

            TotalUsers = await _context.Users.CountAsync(),
            TotalOrders = await _context.Orders.CountAsync()
        };

        return View(dashboard);
    }

    public async Task<IActionResult> Products()
    {
        return View(await _context.Products.Include(p => p.Category).OrderBy(p => p.Name).ToListAsync());
    }

    public async Task<IActionResult> Categories()
    {
        return View(await _context.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync());
    }

    public async Task<IActionResult> Orders()
    {
        return View(await _context.Orders.AsNoTracking().Include(order => order.User).OrderByDescending(order => order.CreatedAtUtc).ToListAsync());
    }

    public async Task<IActionResult> Users()
    {
        var customerRoleId = await _context.Roles.Where(role => role.Name == "Customer").Select(role => role.Id).SingleOrDefaultAsync();
        var customerIds = await _context.UserRoles.Where(userRole => userRole.RoleId == customerRoleId).Select(userRole => userRole.UserId).ToListAsync();
        var customers = await _context.Users.AsNoTracking().Where(user => customerIds.Contains(user.Id))
            .OrderBy(user => user.Email).Select(user => new CustomerAdminRowViewModel
            {
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                EmailConfirmed = user.EmailConfirmed
            }).ToListAsync();
        return View(customers);
    }

    public async Task<IActionResult> Messages()
    {
        return View(await _context.ContactMessages.AsNoTracking().OrderByDescending(message => message.CreatedAtUtc).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkMessageRead(int id)
    {
        var message = await _context.ContactMessages.FindAsync(id);
        if (message == null) return NotFound();
        message.IsRead = true;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Messages));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(int id, string status)
    {
        if (status is not ("Processing" or "Shipped" or "Completed")) return BadRequest();
        var order = await _context.Orders.FindAsync(id);
        if (order == null) return NotFound();
        var validTransition = (order.Status, status) switch
        {
            ("Pending", "Processing") => true,
            ("Processing", "Shipped") => true,
            ("Shipped", "Completed") => true,
            _ => false
        };
        if (!validTransition) return BadRequest("Invalid order status transition.");
        order.Status = status;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Orders));
    }

    [HttpGet]
    public IActionResult CreateCategory() => View("CategoryForm", new CategoryFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(CategoryFormViewModel model)
    {
        if (ModelState.IsValid)
        {
            _context.Categories.Add(new Category { Name = model.Name.Trim(), Description = model.Description?.Trim(), ImageUrl = model.ImageUrl, IsActive = model.IsActive });
            await _context.SaveChangesAsync();
            _cache.Remove("Categories");
            return RedirectToAction(nameof(Categories));
        }
        return View("CategoryForm", model);
    }

    [HttpGet]
    public async Task<IActionResult> EditCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        return View("CategoryForm", new CategoryFormViewModel { Id = category.Id, Name = category.Name, Description = category.Description, ImageUrl = category.ImageUrl, IsActive = category.IsActive });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(int id, CategoryFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        if (!ModelState.IsValid) return View("CategoryForm", model);
        category.Name = model.Name.Trim();
        category.Description = model.Description?.Trim();
        category.ImageUrl = model.ImageUrl;
        category.IsActive = model.IsActive;
        await _context.SaveChangesAsync();
        _cache.Remove("Categories");
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        category.IsActive = !category.IsActive;
        await _context.SaveChangesAsync();
        _cache.Remove("Categories");
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet]
    public async Task<IActionResult> CreateProduct()
    {
        return View("ProductForm", await BuildProductFormAsync(new ProductFormViewModel()));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProduct(ProductFormViewModel model)
    {
        if (!await _context.Categories.AnyAsync(c => c.Id == model.CategoryId && c.IsActive))
            ModelState.AddModelError(nameof(model.CategoryId), "Select an active category.");

        if (!ModelState.IsValid)
            return View("ProductForm", await BuildProductFormAsync(model));

        _context.Products.Add(new Product
        {
            Name = model.Name.Trim(), Description = model.Description?.Trim(), Price = model.Price, StockQuantity = model.StockQuantity,
            ImageUrl = model.ImageUrl, CategoryId = model.CategoryId, IsActive = model.IsActive
        });
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Products));
    }

    [HttpGet]
    public async Task<IActionResult> EditProduct(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        var model = new ProductFormViewModel
        {
            Id = product.Id, Name = product.Name, Description = product.Description,
            Price = product.Price, StockQuantity = product.StockQuantity, ImageUrl = product.ImageUrl, CategoryId = product.CategoryId, IsActive = product.IsActive
        };
        return View("ProductForm", await BuildProductFormAsync(model));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProduct(int id, ProductFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        if (!await _context.Categories.AnyAsync(c => c.Id == model.CategoryId))
            ModelState.AddModelError(nameof(model.CategoryId), "Select a valid category.");

        if (!ModelState.IsValid)
            return View("ProductForm", await BuildProductFormAsync(model));

        product.Name = model.Name.Trim();
        product.Description = model.Description?.Trim();
        product.Price = model.Price;
        product.StockQuantity = model.StockQuantity;
        product.ImageUrl = model.ImageUrl;
        product.CategoryId = model.CategoryId;
        product.IsActive = model.IsActive;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Products));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleProduct(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        product.IsActive = !product.IsActive;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Products));
    }

    private async Task<ProductFormViewModel> BuildProductFormAsync(ProductFormViewModel model)
    {
        model.Categories = await _context.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name + (c.IsActive ? "" : " (inactive)"), c.Id.ToString()))
            .ToListAsync();
        return model;
    }
}
