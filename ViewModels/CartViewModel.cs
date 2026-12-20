namespace StyleStore.ViewModels;

public class CartViewModel
{
    public List<CartLineViewModel> Items { get; set; } = new();

    public decimal Subtotal { get; set; }

    public int TotalQuantity { get; set; }
}