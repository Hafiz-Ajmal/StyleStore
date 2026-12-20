using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;

namespace StyleStore.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private readonly StyleStoreIdentityDbContext _context;
    public OrdersController(StyleStoreIdentityDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var orders = await _context.Orders.AsNoTracking().Where(order => order.UserId == userId)
            .OrderByDescending(order => order.CreatedAtUtc).ToListAsync();
        return View(orders);
    }

    public async Task<IActionResult> Details(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var order = await _context.Orders.AsNoTracking().Include(item => item.Lines)
            .FirstOrDefaultAsync(item => item.Id == id && item.UserId == userId);
        return order == null ? NotFound() : View(order);
    }
}
