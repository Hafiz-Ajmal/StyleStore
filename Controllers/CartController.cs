using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using StyleStore.Models;
using StyleStore.Repositories.Interfaces;

namespace StyleStore.Controllers;

public class CartController : Controller
{
    private const string CartSessionKey = "ShoppingCart";

    private readonly IRepository<Product> _products;

    public CartController(IRepository<Product> products)
    {
        _products = products;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int productId)
    {
        // Check whether the product exists in the database.
        var product = await _products.GetByIdAsync(productId);

        if (product == null)
            return NotFound();

        // Retrieve existing cart from Session.
        var cartItems = GetCartItems();

        // Check whether this product is already in the cart.
        var existingItem = cartItems.FirstOrDefault(
            item => item.ProductId == productId
        );

        if (existingItem == null)
        {
            cartItems.Add(new CartItem
            {
                ProductId = productId,
                Quantity = 1
            });
        }
        else
        {
            existingItem.Quantity++;
        }

        // Save updated cart back into Session.
        HttpContext.Session.SetString(
            CartSessionKey,
            JsonSerializer.Serialize(cartItems)
        );

        return RedirectToAction("Index", "Product");
    }

    private List<CartItem> GetCartItems()
    {
        var json = HttpContext.Session.GetString(CartSessionKey);

        if (string.IsNullOrEmpty(json))
            return new List<CartItem>();

        return JsonSerializer.Deserialize<List<CartItem>>(json)
               ?? new List<CartItem>();
    }

    [HttpGet]
    public IActionResult CheckSession()
    {
        var cartItems = GetCartItems();

        return Json(cartItems);
    }
}