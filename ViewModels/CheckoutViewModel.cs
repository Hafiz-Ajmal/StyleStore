using System.ComponentModel.DataAnnotations;

namespace StyleStore.ViewModels;

public class CheckoutViewModel
{
    [Required, StringLength(120)] public string RecipientName { get; set; } = string.Empty;
    [Required, Phone, StringLength(30)] public string PhoneNumber { get; set; } = string.Empty;
    [Required, StringLength(300)] public string DeliveryAddress { get; set; } = string.Empty;
    [Required, StringLength(100)] public string City { get; set; } = string.Empty;
    [StringLength(20)] public string? PostalCode { get; set; }
    public decimal Subtotal { get; set; }
}
