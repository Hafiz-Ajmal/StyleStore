using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;
using StyleStore.ViewModels;
using StyleStore.Hubs;

namespace StyleStore.Controllers;

[Authorize(Roles = "Customer,Admin")]
public class CheckoutController : Controller
{
    private readonly StyleStoreIdentityDbContext _context;
    private readonly IHubContext<NotificationHub> _hub;
    public CheckoutController(StyleStoreIdentityDbContext context, IHubContext<NotificationHub> hub) { _context = context; _hub = hub; }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cart = await _context.UserCartItems.Include(item => item.Product)
            .Where(item => item.UserId == userId).ToListAsync();
        if (cart.Count == 0) return RedirectToAction("Index", "Cart");
        var user = await _context.Users.FindAsync(userId);
        return View(new CheckoutViewModel { RecipientName = user?.FullName ?? "", PhoneNumber = user?.PhoneNumber ?? "", Subtotal = cart.Sum(item => item.Product.Price * item.Quantity) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CheckoutViewModel model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cart = await _context.UserCartItems.Include(item => item.Product).ThenInclude(product => product.Category)
            .Where(item => item.UserId == userId).ToListAsync();
        model.Subtotal = cart.Sum(item => item.Product.Price * item.Quantity);
        if (cart.Count == 0) ModelState.AddModelError(string.Empty, "Your cart is empty.");
        if (!ModelState.IsValid) return View(model);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var order = new StoreOrder
        {
            UserId = userId, RecipientName = model.RecipientName.Trim(), PhoneNumber = model.PhoneNumber.Trim(),
            DeliveryAddress = model.DeliveryAddress.Trim(), City = model.City.Trim(), PostalCode = model.PostalCode?.Trim(),
            PaymentMethod = "Cash on delivery", Status = "Pending"
        };

        foreach (var item in cart)
        {
            if (!item.Product.IsActive || !item.Product.Category.IsActive || item.Quantity is < 1 or > 99)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, "A cart item is no longer available. Review your cart and try again.");
                return View(model);
            }

            var changed = await _context.Products.Where(product => product.Id == item.ProductId && product.IsActive && product.Category.IsActive && product.StockQuantity >= item.Quantity)
                .ExecuteUpdateAsync(update => update.SetProperty(product => product.StockQuantity, product => product.StockQuantity - item.Quantity));
            if (changed != 1)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"There is not enough stock for {item.Product.Name}. Review your cart.");
                return View(model);
            }

            var lineTotal = item.Product.Price * item.Quantity;
            order.Lines.Add(new StoreOrderLine { ProductId = item.ProductId, ProductName = item.Product.Name, UnitPrice = item.Product.Price, Quantity = item.Quantity, LineTotal = lineTotal });
            order.Total += lineTotal;
        }

        _context.Orders.Add(order);
        _context.UserCartItems.RemoveRange(cart);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _hub.Clients.Group("Admins").SendAsync("ReceiveNotification", $"New order #{order.Id} was placed.");
        return RedirectToAction(nameof(Confirmation), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var order = await _context.Orders.AsNoTracking().Include(item => item.Lines).FirstOrDefaultAsync(item => item.Id == id && item.UserId == userId);
        return order == null ? NotFound() : View(order);
    }
}
