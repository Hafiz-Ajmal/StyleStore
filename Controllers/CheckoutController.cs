using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.Hubs;
using StyleStore.Models;
using StyleStore.ViewModels;

namespace StyleStore.Controllers;

public class CheckoutController : Controller
{
    private const string QuickProductSessionKey = "QuickCheckoutProductId";
    private readonly StyleStoreIdentityDbContext _context;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly ILogger<CheckoutController> _logger;

    public CheckoutController(StyleStoreIdentityDbContext context, IHubContext<NotificationHub> hub, ILogger<CheckoutController> logger)
    {
        _context = context;
        _hub = hub;
        _logger = logger;
    }

    [Authorize(Roles = "Customer,Admin"), HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cart = await _context.UserCartItems.AsNoTracking().Include(item => item.Product)
            .Where(item => item.UserId == userId).ToListAsync();
        if (cart.Count == 0) return RedirectToAction("Index", "Cart");

        var user = await _context.Users.FindAsync(userId);
        var model = new CheckoutViewModel
        {
            RecipientName = user?.FullName ?? "",
            PhoneNumber = user?.PhoneNumber ?? "",
            Subtotal = cart.Sum(item => item.Product.Price * item.Quantity),
            CanPlaceOrder = cart.All(item => item.Product.StockQuantity >= item.Quantity),
            Items = ToCheckoutLines(cart)
        };
        return View(model);
    }

    // This action records only the selected product in server-side session. Guests are then
    // sent through the existing Identity login flow; their cart remains untouched.
    [HttpGet("/Checkout/Quick")]
    public async Task<IActionResult> Quick(int? productId)
    {
        if (productId is > 0)
        {
            var exists = await _context.Products.AnyAsync(product => product.Id == productId.Value && product.IsActive && product.Category.IsActive);
            if (!exists) return NotFound();
            HttpContext.Session.SetInt32(QuickProductSessionKey, productId.Value);
        }

        var selectedProductId = HttpContext.Session.GetInt32(QuickProductSessionKey);
        if (selectedProductId is null) return RedirectToAction("Index", "Product");

        if (User.Identity?.IsAuthenticated != true)
            return RedirectToPage("/Account/Login", new { area = "Identity", returnUrl = "/Checkout/Quick" });

        if (!(User.IsInRole("Customer") || User.IsInRole("Admin"))) return Forbid();

        var product = await _context.Products.AsNoTracking().Include(item => item.Category)
            .SingleOrDefaultAsync(item => item.Id == selectedProductId.Value && item.IsActive && item.Category.IsActive);
        if (product == null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _context.Users.FindAsync(userId);
        var model = new CheckoutViewModel
        {
            IsQuickCheckout = true,
            QuickQuantity = 1,
            CanPlaceOrder = product.StockQuantity > 0,
            RecipientName = user?.FullName ?? "",
            PhoneNumber = user?.PhoneNumber ?? "",
            Subtotal = product.Price,
            Items = [new CheckoutLineViewModel
            {
                Name = product.Name, ImageUrl = product.ImageUrl, Quantity = 1,
                UnitPrice = product.Price, StockQuantity = product.StockQuantity
            }]
        };
        return View("Index", model);
    }

    [Authorize(Roles = "Customer,Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CheckoutViewModel model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cart = await _context.UserCartItems.Include(item => item.Product).ThenInclude(product => product.Category)
            .Where(item => item.UserId == userId).ToListAsync();
        var selection = cart.Select(item => new CheckoutSelection(item.Product, item.Quantity, item)).ToList();
        return await CompleteOrderAsync(model, selection, userId, isQuick: false);
    }

    [Authorize(Roles = "Customer,Admin"), HttpPost("/Checkout/Quick"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Quick(CheckoutViewModel model)
    {
        var selectedProductId = HttpContext.Session.GetInt32(QuickProductSessionKey);
        if (selectedProductId is null) return BadRequest("The quick-checkout selection has expired. Start again from a product.");

        var product = await _context.Products.Include(item => item.Category)
            .SingleOrDefaultAsync(item => item.Id == selectedProductId.Value);
        if (product == null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var selection = new List<CheckoutSelection> { new(product, model.QuickQuantity, null) };
        return await CompleteOrderAsync(model, selection, userId, isQuick: true);
    }

    private async Task<IActionResult> CompleteOrderAsync(CheckoutViewModel model, List<CheckoutSelection> selection, string userId, bool isQuick)
    {
        model.IsQuickCheckout = isQuick;
        model.CanPlaceOrder = selection.Count > 0 && selection.All(item => item.Product.StockQuantity > 0);
        if (selection.Count == 0) ModelState.AddModelError(string.Empty, "Your cart is empty.");

        if (isQuick && model.QuickQuantity is < 1 or > 99)
            ModelState.AddModelError(nameof(model.QuickQuantity), "Quantity must be between 1 and 99.");

        model.Items = ToCheckoutLines(selection);
        model.Subtotal = selection.Sum(item => item.Product.Price * item.Quantity);
        if (!ModelState.IsValid) return View("Index", model);

        foreach (var item in selection)
        {
            if (!item.Product.IsActive || !item.Product.Category.IsActive || item.Quantity is < 1 or > 99)
            {
                ModelState.AddModelError(string.Empty, "A selected product is no longer available. Review your order and try again.");
                return View("Index", model);
            }
            if (item.Product.StockQuantity < item.Quantity)
            {
                model.CanPlaceOrder = false;
                ModelState.AddModelError(string.Empty, $"There is not enough stock for {item.Product.Name}. Reduce the quantity and try again.");
                return View("Index", model);
            }
        }

        var notificationPersistenceAvailable = false;
        try
        {
            notificationPersistenceAvailable = (await _context.Database.GetAppliedMigrationsAsync())
                .Any(migration => migration.EndsWith("_" + AdminNotification.MigrationName, StringComparison.Ordinal));
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not check Admin notification migration state. Checkout will continue without notification persistence.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var order = new StoreOrder
        {
            UserId = userId,
            RecipientName = model.RecipientName.Trim(),
            PhoneNumber = model.PhoneNumber.Trim(),
            DeliveryAddress = model.DeliveryAddress.Trim(),
            City = model.City.Trim(),
            PostalCode = model.PostalCode?.Trim(),
            PaymentMethod = model.PaymentMethod,
            Status = "Pending"
        };

        foreach (var item in selection)
        {
            var changed = await _context.Products
                .Where(product => product.Id == item.Product.Id && product.IsActive && product.Category.IsActive && product.StockQuantity >= item.Quantity)
                .ExecuteUpdateAsync(update => update.SetProperty(product => product.StockQuantity, product => product.StockQuantity - item.Quantity));
            if (changed != 1)
            {
                await transaction.RollbackAsync();
                model.CanPlaceOrder = false;
                ModelState.AddModelError(string.Empty, $"There is not enough stock for {item.Product.Name}. Review your order and try again.");
                return View("Index", model);
            }

            var lineTotal = item.Product.Price * item.Quantity;
            order.Lines.Add(new StoreOrderLine
            {
                ProductId = item.Product.Id,
                ProductName = item.Product.Name,
                UnitPrice = item.Product.Price,
                Quantity = item.Quantity,
                LineTotal = lineTotal
            });
            order.Total += lineTotal;
        }

        _context.Orders.Add(order);
        if (!isQuick) _context.UserCartItems.RemoveRange(selection.Where(item => item.CartItem is not null).Select(item => item.CartItem!));
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        _logger.LogInformation("Order {OrderId} committed with {OrderLineCount} order lines (quick checkout: {IsQuickCheckout}).", order.Id, order.Lines.Count, isQuick);
        if (isQuick) HttpContext.Session.Remove(QuickProductSessionKey);

        AdminNotification? storedNotification = null;
        if (notificationPersistenceAvailable)
        {
            storedNotification = new AdminNotification
            {
                OrderId = order.Id,
                Title = $"New order #{order.Id}",
                Message = $"Order #{order.Id} total: Rs. {order.Total:N0}",
                CreatedAtUtc = DateTime.UtcNow
            };
            try
            {
                _context.AdminNotifications.Add(storedNotification);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Persisted Admin notification {NotificationId} for order {OrderId}.", storedNotification.Id, order.Id);
            }
            catch (Exception exception)
            {
                _context.Entry(storedNotification).State = EntityState.Detached;
                storedNotification = null;
                _logger.LogError(exception, "Order {OrderId} committed, but its Admin notification could not be persisted.", order.Id);
            }
        }
        else
        {
            _logger.LogInformation("Order {OrderId} committed; Admin notification persistence is unavailable, so only live delivery will be attempted.", order.Id);
        }

        try
        {
            await _hub.Clients.Group("Admins").SendAsync("ReceiveNotification", new AdminNotificationViewModel
            {
                Id = storedNotification?.Id,
                OrderId = order.Id,
                Title = $"New order #{order.Id}",
                Message = $"Order #{order.Id} total: Rs. {order.Total:N0}",
                CreatedAtUtc = DateTime.UtcNow,
                IsRead = false
            });
            _logger.LogInformation("Published Admin notification for committed order {OrderId}.", order.Id);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Order {OrderId} was committed but its live Admin notification could not be delivered.", order.Id);
        }

        return RedirectToAction(nameof(Confirmation), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var order = await _context.Orders.AsNoTracking().Include(item => item.Lines)
            .FirstOrDefaultAsync(item => item.Id == id && item.UserId == userId);
        return order == null ? NotFound() : View(order);
    }

    private static IReadOnlyList<CheckoutLineViewModel> ToCheckoutLines(IEnumerable<UserCartItem> cart) => cart
        .Select(item => new CheckoutLineViewModel
        {
            Name = item.Product.Name, ImageUrl = item.Product.ImageUrl, Quantity = item.Quantity,
            UnitPrice = item.Product.Price, StockQuantity = item.Product.StockQuantity
        }).ToList();

    private static IReadOnlyList<CheckoutLineViewModel> ToCheckoutLines(IEnumerable<CheckoutSelection> selection) => selection
        .Select(item => new CheckoutLineViewModel
        {
            Name = item.Product.Name, ImageUrl = item.Product.ImageUrl, Quantity = item.Quantity,
            UnitPrice = item.Product.Price, StockQuantity = item.Product.StockQuantity
        }).ToList();

    private sealed record CheckoutSelection(Product Product, int Quantity, UserCartItem? CartItem);
}
