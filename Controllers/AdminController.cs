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

    [HttpGet("/Admin")]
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

    [HttpGet("/Admin/Products")]
    public async Task<IActionResult> Products(string? search, int? categoryId, bool? active, int page = 1)
    {
        var query = _context.Products.AsNoTracking().Include(product => product.Category).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(product => EF.Functions.ILike(product.Name, $"%{search}%") ||
                (product.Description != null && EF.Functions.ILike(product.Description, $"%{search}%")));
        }
        if (active.HasValue) query = query.Where(product => product.IsActive == active.Value);
        if (categoryId is > 0) query = query.Where(product => product.CategoryId == categoryId.Value);
        var total = await query.CountAsync();
        const int pageSize = 20;
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        var products = await query.OrderBy(product => product.Name).ThenBy(product => product.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var categories = await _context.Categories.AsNoTracking().OrderBy(category => category.Name).ToListAsync();
        return View(new AdminProductListViewModel
        {
            Products = products,
            Categories = categories,
            CategoryId = categoryId,
            Search = search,
            Active = active,
            Page = page,
            PageCount = pageCount,
            TotalProducts = total
        });
    }

    [HttpGet("/Admin/Products/Details/{id:int}")]
    public async Task<IActionResult> ProductDetails(int id)
    {
        var product = await _context.Products.AsNoTracking().Include(item => item.Category).SingleOrDefaultAsync(item => item.Id == id);
        if (product == null) return NotFound();
        var hasOrderHistory = await _context.OrderLines.AnyAsync(line => line.ProductId == id);
        var cartReferences = await _context.UserCartItems.CountAsync(item => item.ProductId == id);
        return View(new AdminProductDetailsViewModel { Product = product, HasOrderHistory = hasOrderHistory, CartReferences = cartReferences });
    }

    [HttpPost("/Admin/Products/Delete/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();

        if (await _context.OrderLines.AnyAsync(line => line.ProductId == id))
        {
            TempData["AdminError"] = "This product has order history and cannot be deleted. Deactivate it instead.";
            return RedirectToAction(nameof(ProductDetails), new { id });
        }
        if (await _context.UserCartItems.AnyAsync(item => item.ProductId == id))
        {
            TempData["AdminError"] = "This product is in a customer's cart and cannot be deleted. Deactivate it instead.";
            return RedirectToAction(nameof(ProductDetails), new { id });
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();
        TempData["AdminMessage"] = "Product deleted.";
        return RedirectToAction(nameof(Products));
    }

    [HttpGet("/Admin/Categories")]
    public async Task<IActionResult> Categories(string? search)
    {
        var query = _context.Categories.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(category => EF.Functions.ILike(category.Name, $"%{search}%"));
        }
        var categories = await query.OrderBy(category => category.Name).Select(category => new AdminCategoryRowViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            IsActive = category.IsActive,
            ProductCount = _context.Products.Count(product => product.CategoryId == category.Id)
        }).ToListAsync();
        return View(categories);
    }

    [HttpGet("/Admin/Orders")]
    public async Task<IActionResult> Orders(string? search, string? status)
    {
        var allOrders = _context.Orders.AsNoTracking();
        var summary = new AdminOrderListViewModel
        {
            TotalOrders = await allOrders.CountAsync(),
            PendingOrders = await allOrders.CountAsync(order => order.Status == "Pending"),
            ProcessingOrders = await allOrders.CountAsync(order => order.Status == "Processing"),
            CompletedOrders = await allOrders.CountAsync(order => order.Status == "Completed")
        };
        var query = _context.Orders.AsNoTracking().Include(order => order.User).Include(order => order.Lines).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            var normalizedSearch = search.TrimStart('#').Trim();
            var numericId = int.TryParse(normalizedSearch, out var parsedId) ? parsedId : (int?)null;
            query = query.Where(order => EF.Functions.ILike(order.RecipientName, $"%{search}%") ||
                EF.Functions.ILike(order.User.Email ?? "", $"%{search}%") ||
                (numericId.HasValue && order.Id == numericId.Value));
        }
        if (status is "Pending" or "Processing" or "Shipped" or "Completed") query = query.Where(order => order.Status == status);
        var orders = await query.OrderByDescending(order => order.CreatedAtUtc).ToListAsync();
        return View(new AdminOrderListViewModel
        {
            Orders = orders, Search = search, Status = status,
            TotalOrders = summary.TotalOrders, PendingOrders = summary.PendingOrders,
            ProcessingOrders = summary.ProcessingOrders, CompletedOrders = summary.CompletedOrders
        });
    }

    [HttpGet("/Admin/Orders/Details/{id:int}")]
    public async Task<IActionResult> OrderDetails(int id)
    {
        var order = await _context.Orders.AsNoTracking().Include(item => item.User).Include(item => item.Lines).ThenInclude(line => line.Product)
            .SingleOrDefaultAsync(item => item.Id == id);
        return order == null ? NotFound() : View(order);
    }

    [HttpGet("/Admin/Notifications")]
    public async Task<IActionResult> Notifications()
    {
        var available = await AdminNotificationPersistenceAvailableAsync();
        var notifications = available
            ? await _context.AdminNotifications.AsNoTracking().OrderByDescending(item => item.CreatedAtUtc).Take(100)
                .Select(item => new AdminNotificationViewModel { Id = item.Id, OrderId = item.OrderId, Title = item.Title, Message = item.Message, CreatedAtUtc = item.CreatedAtUtc, IsRead = item.IsRead }).ToListAsync()
            : new List<AdminNotificationViewModel>();
        return View(new AdminNotificationPageViewModel { PersistenceAvailable = available, Notifications = notifications });
    }

    [HttpGet("/Admin/Notifications/Recent")]
    public async Task<IActionResult> RecentNotifications()
    {
        if (!await AdminNotificationPersistenceAvailableAsync())
            return Json(new { persistenceAvailable = false, unreadCount = 0, items = Array.Empty<AdminNotificationViewModel>() });

        var notifications = await _context.AdminNotifications.AsNoTracking().OrderByDescending(item => item.CreatedAtUtc).Take(20)
            .Select(item => new AdminNotificationViewModel { Id = item.Id, OrderId = item.OrderId, Title = item.Title, Message = item.Message, CreatedAtUtc = item.CreatedAtUtc, IsRead = item.IsRead }).ToListAsync();
        var unreadCount = await _context.AdminNotifications.CountAsync(item => !item.IsRead);
        return Json(new { persistenceAvailable = true, unreadCount, items = notifications });
    }

    [HttpPost("/Admin/Notifications/Read/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        if (!await AdminNotificationPersistenceAvailableAsync()) return Conflict("Notification persistence is not available yet.");
        var notification = await _context.AdminNotifications.FindAsync(id);
        if (notification == null) return NotFound();
        notification.IsRead = true;
        notification.ReadAtUtc ??= DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return Ok();
    }

    [HttpPost("/Admin/Notifications/ReadAll"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        if (!await AdminNotificationPersistenceAvailableAsync()) return Conflict("Notification persistence is not available yet.");
        await _context.AdminNotifications.Where(item => !item.IsRead)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.IsRead, true).SetProperty(item => item.ReadAtUtc, DateTime.UtcNow));
        return Ok();
    }

    private async Task<bool> AdminNotificationPersistenceAvailableAsync()
    {
        return (await _context.Database.GetAppliedMigrationsAsync())
            .Any(migration => migration.EndsWith("_" + AdminNotification.MigrationName, StringComparison.Ordinal));
    }

    [HttpGet("/Admin/Users")]
    public async Task<IActionResult> Users(string? search = null)
    {
        var customerRoleId = await _context.Roles.Where(role => role.Name == "Customer").Select(role => role.Id).SingleOrDefaultAsync();
        var customerIds = await _context.UserRoles.Where(userRole => userRole.RoleId == customerRoleId).Select(userRole => userRole.UserId).ToListAsync();
        var query = _context.Users.AsNoTracking().Where(user => customerIds.Contains(user.Id));
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(user => EF.Functions.ILike(user.Email ?? "", $"%{search}%") || EF.Functions.ILike(user.FullName, $"%{search}%"));
        }
        var customers = await query.OrderBy(user => user.Email).Select(user => new CustomerAdminRowViewModel
            {
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                EmailConfirmed = user.EmailConfirmed
            }).ToListAsync();
        return View(new CustomerManagementViewModel { Customers = customers, Search = search });
    }

    public async Task<IActionResult> Messages()
    {
        return View(await _context.ContactMessages.AsNoTracking().OrderByDescending(message => message.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("/Admin/Messages/Read/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkMessageRead(int id)
    {
        var message = await _context.ContactMessages.FindAsync(id);
        if (message == null) return NotFound();
        message.IsRead = true;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Messages));
    }

    [HttpPost("/Admin/Orders/Status/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(int id, string status, string? returnUrl = null)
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
        TempData["AdminMessage"] = $"Order #{order.Id} moved to {status}.";
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Orders));
    }

    [HttpGet("/Admin/Categories/Create")]
    public IActionResult CreateCategory() => View("CategoryForm", new CategoryFormViewModel());

    [HttpPost("/Admin/Categories/Create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(CategoryFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Name) && await _context.Categories.AnyAsync(category => EF.Functions.ILike(category.Name, model.Name.Trim())))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
        if (ModelState.IsValid)
        {
            _context.Categories.Add(new Category { Name = model.Name.Trim(), Description = model.Description?.Trim(), ImageUrl = model.ImageUrl, IsActive = model.IsActive });
            await _context.SaveChangesAsync();
            _cache.Remove("Categories");
            return RedirectToAction(nameof(Categories));
        }
        return View("CategoryForm", model);
    }

    [HttpGet("/Admin/Categories/Edit/{id:int}")]
    public async Task<IActionResult> EditCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        return View("CategoryForm", new CategoryFormViewModel { Id = category.Id, Name = category.Name, Description = category.Description, ImageUrl = category.ImageUrl, IsActive = category.IsActive });
    }

    [HttpPost("/Admin/Categories/Edit/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(int id, CategoryFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(model.Name) && await _context.Categories.AnyAsync(existing => existing.Id != id && EF.Functions.ILike(existing.Name, model.Name.Trim())))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
        if (!ModelState.IsValid) return View("CategoryForm", model);
        category.Name = model.Name.Trim();
        category.Description = model.Description?.Trim();
        category.ImageUrl = model.ImageUrl;
        category.IsActive = model.IsActive;
        await _context.SaveChangesAsync();
        _cache.Remove("Categories");
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost("/Admin/Categories/Toggle/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        category.IsActive = !category.IsActive;
        await _context.SaveChangesAsync();
        _cache.Remove("Categories");
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet("/Admin/Products/Create")]
    public async Task<IActionResult> CreateProduct()
    {
        return View("ProductForm", await BuildProductFormAsync(new ProductFormViewModel(), includeInactiveCategories: false));
    }

    [HttpPost("/Admin/Products/Create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProduct(ProductFormViewModel model)
    {
        if (!await _context.Categories.AnyAsync(c => c.Id == model.CategoryId && c.IsActive))
            ModelState.AddModelError(nameof(model.CategoryId), "Select an active category.");

        if (!ModelState.IsValid)
            return View("ProductForm", await BuildProductFormAsync(model, includeInactiveCategories: false));

        _context.Products.Add(new Product
        {
            Name = model.Name.Trim(), Description = model.Description?.Trim(), Price = model.Price, StockQuantity = model.StockQuantity,
            ImageUrl = model.ImageUrl, CategoryId = model.CategoryId, IsActive = model.IsActive
        });
        await _context.SaveChangesAsync();
        TempData["AdminMessage"] = "Product created and added to the catalogue.";
        return RedirectToAction(nameof(Products));
    }

    [HttpGet("/Admin/Products/Edit/{id:int}")]
    public async Task<IActionResult> EditProduct(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        var model = new ProductFormViewModel
        {
            Id = product.Id, Name = product.Name, Description = product.Description,
            Price = product.Price, StockQuantity = product.StockQuantity, ImageUrl = product.ImageUrl, CategoryId = product.CategoryId, IsActive = product.IsActive
        };
        return View("ProductForm", await BuildProductFormAsync(model, includeInactiveCategories: true));
    }

    [HttpPost("/Admin/Products/Edit/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProduct(int id, ProductFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        var selectedCategory = await _context.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == model.CategoryId);
        if (selectedCategory == null || (!selectedCategory.IsActive && selectedCategory.Id != product.CategoryId))
            ModelState.AddModelError(nameof(model.CategoryId), "Choose an active category. An existing inactive category can remain assigned to this product.");

        if (!ModelState.IsValid)
            return View("ProductForm", await BuildProductFormAsync(model, includeInactiveCategories: true));

        product.Name = model.Name.Trim();
        product.Description = model.Description?.Trim();
        product.Price = model.Price;
        product.StockQuantity = model.StockQuantity;
        product.ImageUrl = model.ImageUrl;
        product.CategoryId = model.CategoryId;
        product.IsActive = model.IsActive;
        await _context.SaveChangesAsync();
        TempData["AdminMessage"] = "Product details and inventory updated.";
        return RedirectToAction(nameof(Products));
    }

    [HttpPost("/Admin/Products/Toggle/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleProduct(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        product.IsActive = !product.IsActive;
        await _context.SaveChangesAsync();
        TempData["AdminMessage"] = product.IsActive ? "Product activated." : "Product deactivated.";
        return RedirectToAction(nameof(Products));
    }

    private async Task<ProductFormViewModel> BuildProductFormAsync(ProductFormViewModel model, bool includeInactiveCategories)
    {
        var query = _context.Categories.AsNoTracking();
        if (!includeInactiveCategories) query = query.Where(category => category.IsActive);
        model.Categories = await query.OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name + (c.IsActive ? "" : " (inactive)"), c.Id.ToString()))
            .ToListAsync();
        return model;
    }
}
