using System.ComponentModel.DataAnnotations;

namespace StyleStore.ViewModels;

public class CheckoutViewModel
{
    [Required, StringLength(120)] public string RecipientName { get; set; } = string.Empty;
    [Required, Phone, StringLength(30)] public string PhoneNumber { get; set; } = string.Empty;
    [Required, StringLength(300)] public string DeliveryAddress { get; set; } = string.Empty;
    [Required, StringLength(100)] public string City { get; set; } = string.Empty;
    [StringLength(20)] public string? PostalCode { get; set; }
    [Required]
    [RegularExpression("^Cash on delivery$", ErrorMessage = "Select an available payment method.")]
    [Display(Name = "Payment method")]
    public string PaymentMethod { get; set; } = "Cash on delivery";
    public decimal Subtotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    public decimal Total => Subtotal + DeliveryCharge;
    public IReadOnlyList<CheckoutLineViewModel> Items { get; set; } = [];
    public bool IsQuickCheckout { get; set; }
    public bool CanPlaceOrder { get; set; } = true;
    [Range(1, 99, ErrorMessage = "Quantity must be between 1 and 99.")]
    public int QuickQuantity { get; set; } = 1;
}

public class CheckoutLineViewModel
{
    public string Name { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public int Quantity { get; init; }
    public int StockQuantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal LineTotal => UnitPrice * Quantity;
}
