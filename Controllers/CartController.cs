using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;
using StyleStore.Repositories.Interfaces;
using StyleStore.ViewModels;
using StyleStore.Services;

namespace StyleStore.Controllers;

public class CartController : Controller
{
    private const string CartSessionKey = "ShoppingCart";

    private readonly StyleStoreIdentityDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public CartController(
        StyleStoreIdentityDbContext context,
        IUnitOfWork unitOfWork)
    {
        _context = context;
        _unitOfWork = unitOfWork;
    }

    private string? CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    private bool IsLoggedIn =>
        User.Identity?.IsAuthenticated == true;

    // Display cart
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        CartViewModel viewModel;

        if (IsLoggedIn)
        {
            var userId = CurrentUserId!;

            // Transfer any existing guest cart into this account.
            await MergeGuestCartAsync(userId);

            viewModel = await GetUserCartAsync(userId);
        }
        else
        {
            viewModel = await GetGuestCartAsync();
        }

        return View(viewModel);
    }

    // Add product
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int productId)
    {
        if (productId <= 0)
            return BadRequest();

        var availableStock = await _context.Products
            .Where(p =>
                p.Id == productId &&
                p.IsActive &&
                p.Category.IsActive)
            .Select(p => (int?)p.StockQuantity)
            .SingleOrDefaultAsync();

        if (availableStock == null || availableStock.Value <= 0)
            return Conflict("This product is out of stock and cannot be added to your cart.");

        if (IsLoggedIn)
        {
            var userId = CurrentUserId!;

            await MergeGuestCartAsync(userId);

            var item = await _context.UserCartItems
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    x.ProductId == productId);

            if (item == null)
            {
                _context.UserCartItems.Add(new UserCartItem
                {
                    UserId = userId,
                    ProductId = productId,
                    Quantity = 1
                });
            }
            else if (item.Quantity >= availableStock.Value)
            {
                return Conflict($"Only {availableStock.Value} unit(s) are available. Your cart already contains that quantity.");
            }
            else if (item.Quantity < CartQuantityRules.MaximumQuantity)
            {
                item.Quantity = Math.Min(CartQuantityRules.Increment(item.Quantity), availableStock.Value);
            }

            await _unitOfWork.SaveChangesAsync();
        }
        else
        {
            var cartItems = GetSessionCartItems();

            var item = cartItems.FirstOrDefault(
                x => x.ProductId == productId);

            if (item == null)
            {
                cartItems.Add(new CartItem
                {
                    ProductId = productId,
                    Quantity = 1
                });
            }
            else if (item.Quantity >= availableStock.Value)
            {
                return Conflict($"Only {availableStock.Value} unit(s) are available. Your cart already contains that quantity.");
            }
            else if (item.Quantity < CartQuantityRules.MaximumQuantity)
            {
                item.Quantity = Math.Min(CartQuantityRules.Increment(item.Quantity), availableStock.Value);
            }

            SaveSessionCart(cartItems);
        }

        TempData["CartMessage"] = "Product added to cart.";

        return RedirectToAction(nameof(Index));
    }

    // Update quantity
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(
        int productId,
        int quantity)
    {
        if (productId <= 0 || quantity < 1 || quantity > 99)
            return BadRequest();

        var availableStock = await _context.Products
            .Where(product => product.Id == productId && product.IsActive && product.Category.IsActive)
            .Select(product => (int?)product.StockQuantity)
            .SingleOrDefaultAsync();
        if (availableStock == null) return NotFound();
        if (quantity > availableStock.Value)
            return Conflict($"Only {availableStock.Value} unit(s) are available. Reduce the quantity and try again.");

        if (IsLoggedIn)
        {
            var userId = CurrentUserId!;

            var item = await _context.UserCartItems
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    x.ProductId == productId);

            if (item == null)
                return NotFound();

            item.Quantity = quantity;

            await _unitOfWork.SaveChangesAsync();
        }
        else
        {
            var cartItems = GetSessionCartItems();

            var item = cartItems.FirstOrDefault(
                x => x.ProductId == productId);

            if (item == null)
                return NotFound();

            item.Quantity = quantity;

            SaveSessionCart(cartItems);
        }

        TempData["CartMessage"] = "Cart updated.";

        return RedirectToAction(nameof(Index));
    }

    // Remove one product
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int productId)
    {
        if (IsLoggedIn)
        {
            var userId = CurrentUserId!;

            var item = await _context.UserCartItems
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    x.ProductId == productId);

            if (item == null)
                return NotFound();

            _context.UserCartItems.Remove(item);

            await _unitOfWork.SaveChangesAsync();
        }
        else
        {
            var cartItems = GetSessionCartItems();

            cartItems.RemoveAll(x => x.ProductId == productId);

            SaveSessionCart(cartItems);
        }

        TempData["CartMessage"] = "Product removed.";

        return RedirectToAction(nameof(Index));
    }

    // Clear complete cart
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        if (IsLoggedIn)
        {
            var userId = CurrentUserId!;

            var items = await _context.UserCartItems
                .Where(x => x.UserId == userId)
                .ToListAsync();

            _context.UserCartItems.RemoveRange(items);

            await _unitOfWork.SaveChangesAsync();

            HttpContext.Session.Remove(CartSessionKey);
        }
        else
        {
            HttpContext.Session.Remove(CartSessionKey);
        }

        TempData["CartMessage"] = "Cart cleared.";

        return RedirectToAction(nameof(Index));
    }

    // Return cart count for navbar
    [HttpGet]
    public async Task<IActionResult> Count()
    {
        int count;

        if (IsLoggedIn)
        {
            var userId = CurrentUserId!;

            await MergeGuestCartAsync(userId);

            count = await _context.UserCartItems
                .Where(x => x.UserId == userId)
                .SumAsync(x => (int?)x.Quantity) ?? 0;
        }
        else
        {
            count = GetSessionCartItems().Sum(x => x.Quantity);
        }

        return Json(new { count });
    }

    // Build logged-in user's cart
    private async Task<CartViewModel> GetUserCartAsync(string userId)
    {
        var databaseItems = await _context.UserCartItems
            .Include(x => x.Product)
            .ThenInclude(p => p.Category)
            .Where(x => x.UserId == userId)
            .ToListAsync();

        // Remove unavailable products
        var invalidItems = databaseItems
            .Where(x =>
                !x.Product.IsActive ||
                !x.Product.Category.IsActive)
            .ToList();

        if (invalidItems.Count > 0)
        {
            _context.UserCartItems.RemoveRange(invalidItems);

            await _unitOfWork.SaveChangesAsync();

            databaseItems = databaseItems
                .Except(invalidItems)
                .ToList();
        }

        var viewModel = new CartViewModel();

        foreach (var item in databaseItems)
        {
            viewModel.Items.Add(new CartLineViewModel
            {
                ProductId = item.ProductId,
                Name = item.Product.Name,
                ImageUrl = item.Product.ImageUrl,
                UnitPrice = item.Product.Price,
                Quantity = item.Quantity
            });
        }

        viewModel.Subtotal =
            viewModel.Items.Sum(x => x.LineTotal);

        viewModel.TotalQuantity =
            viewModel.Items.Sum(x => x.Quantity);

        return viewModel;
    }

    // Build anonymous visitor's cart
    private async Task<CartViewModel> GetGuestCartAsync()
    {
        var cartItems = GetSessionCartItems();

        var viewModel = new CartViewModel();

        if (cartItems.Count == 0)
            return viewModel;

        var ids = cartItems.Select(x => x.ProductId).ToList();

        var products = await _context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p =>
                ids.Contains(p.Id) &&
                p.IsActive &&
                p.Category.IsActive)
            .ToListAsync();

        var lookup = products.ToDictionary(p => p.Id);

        // Remove unavailable products from guest cart
        cartItems = cartItems
            .Where(x => lookup.ContainsKey(x.ProductId))
            .ToList();

        SaveSessionCart(cartItems);

        foreach (var item in cartItems)
        {
            var product = lookup[item.ProductId];

            viewModel.Items.Add(new CartLineViewModel
            {
                ProductId = product.Id,
                Name = product.Name,
                ImageUrl = product.ImageUrl,
                UnitPrice = product.Price,
                Quantity = item.Quantity
            });
        }

        viewModel.Subtotal =
            viewModel.Items.Sum(x => x.LineTotal);

        viewModel.TotalQuantity =
            viewModel.Items.Sum(x => x.Quantity);

        return viewModel;
    }

    // Merge anonymous cart into the logged-in user's cart
    private async Task MergeGuestCartAsync(string userId)
    {
        var guestItems = GetSessionCartItems();

        if (guestItems.Count == 0)
            return;

        var productIds = guestItems
            .Select(x => x.ProductId)
            .Distinct()
            .ToList();

        var validIds = await _context.Products
            .AsNoTracking()
            .Where(p =>
                productIds.Contains(p.Id) &&
                p.IsActive &&
                p.Category.IsActive)
            .Select(p => p.Id)
            .ToListAsync();

        var stockById = await _context.Products.AsNoTracking()
            .Where(p => validIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.StockQuantity);

        var existingItems = await _context.UserCartItems
            .Where(x =>
                x.UserId == userId &&
                productIds.Contains(x.ProductId))
            .ToListAsync();

        var lookup = existingItems.ToDictionary(x => x.ProductId);

        foreach (var guestItem in guestItems)
        {
            if (!validIds.Contains(guestItem.ProductId) || !stockById.TryGetValue(guestItem.ProductId, out var stock) || stock <= 0)
                continue;

            if (lookup.TryGetValue(guestItem.ProductId, out var existing))
            {
                existing.Quantity = Math.Min(CartQuantityRules.Merge(existing.Quantity, guestItem.Quantity), stock);
            }
            else
            {
                var newItem = new UserCartItem
                {
                    UserId = userId,
                    ProductId = guestItem.ProductId,
                    Quantity = Math.Min(Math.Min(guestItem.Quantity, CartQuantityRules.MaximumQuantity), stock)
                };

                _context.UserCartItems.Add(newItem);
                lookup[guestItem.ProductId] = newItem;
            }
        }

        await _unitOfWork.SaveChangesAsync();

        // Remove guest cart only after successful database save.
        HttpContext.Session.Remove(CartSessionKey);
    }

    // Read anonymous cart
    private List<CartItem> GetSessionCartItems()
    {
        var json = HttpContext.Session.GetString(CartSessionKey);

        if (string.IsNullOrWhiteSpace(json))
            return new List<CartItem>();

        try
        {
            return JsonSerializer.Deserialize<List<CartItem>>(json)
                   ?? new List<CartItem>();
        }
        catch (JsonException)
        {
            HttpContext.Session.Remove(CartSessionKey);
            return new List<CartItem>();
        }
    }

    // Save anonymous cart
    private void SaveSessionCart(List<CartItem> items)
    {
        if (items.Count == 0)
        {
            HttpContext.Session.Remove(CartSessionKey);
            return;
        }

        HttpContext.Session.SetString(
            CartSessionKey,
            JsonSerializer.Serialize(items));
    }
}
