using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using StyleStore.ViewModels;

namespace StyleStore.Controllers;

public class CustomerController : Controller
{
    private readonly StyleStoreIdentityDbContext _context; //=StyleStoreIdentityDbContext(); //does not have paramtereless ctor
    private readonly UserManager<ApplicationUser> _userManager;

    public CustomerController(StyleStoreIdentityDbContext contxt, UserManager<ApplicationUser> userManager)
    {
        _context = contxt;
        _userManager = userManager;
    }
    public async Task<IActionResult> Index()
    {
        var categories = await _context.Categories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();
        var featuredProducts = await _context.Products.AsNoTracking().Include(p => p.Category)
            .Where(p => p.IsActive && p.StockQuantity > 0 && p.Category.IsActive)
            .OrderByDescending(p => p.Id).Take(4).ToListAsync();
        return View(new CustomerHomeViewModel { Categories = categories, FeaturedProducts = featuredProducts });
    }
    public IActionResult About()
    {
        return View();
    }

    public IActionResult Contact()
    {
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(ContactMessageViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        _context.ContactMessages.Add(new ContactMessage
        {
            Name = model.Name.Trim(), Email = model.Email.Trim(), Subject = model.Subject.Trim(), Message = model.Message.Trim()
        });
        await _context.SaveChangesAsync();
        TempData["ContactMessage"] = "Your message has been sent to the StyleStore team.";
        return RedirectToAction(nameof(Contact));
    }


    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        return View(new ProfileViewModel { FullName = user.FullName, Email = user.Email ?? "", PhoneNumber = user.PhoneNumber });
    }

    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!ModelState.IsValid) return View(model);
        user.FullName = model.FullName.Trim();
        user.PhoneNumber = model.PhoneNumber?.Trim();
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        TempData["ProfileMessage"] = "Your profile was updated.";
        return RedirectToAction(nameof(Profile));
    }
}
