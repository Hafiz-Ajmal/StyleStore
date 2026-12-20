using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StyleStore.Pages;

public class IndexModel : PageModel
{
    public IActionResult OnGet()
    {
        return RedirectToAction("Index", "Customer");
    }
}
