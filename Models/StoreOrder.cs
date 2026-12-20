using System.ComponentModel.DataAnnotations;

namespace StyleStore.Models;

public class StoreOrder
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    [Required, StringLength(120)] public string RecipientName { get; set; } = string.Empty;
    [Required, Phone, StringLength(30)] public string PhoneNumber { get; set; } = string.Empty;
    [Required, StringLength(300)] public string DeliveryAddress { get; set; } = string.Empty;
    [Required, StringLength(100)] public string City { get; set; } = string.Empty;
    [StringLength(20)] public string? PostalCode { get; set; }
    [Required, StringLength(40)] public string PaymentMethod { get; set; } = "Cash on delivery";
    [Required, StringLength(30)] public string Status { get; set; } = "Pending";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public decimal Total { get; set; }
    public List<StoreOrderLine> Lines { get; set; } = new();
}

public class StoreOrderLine
{
    public int Id { get; set; }
    public int StoreOrderId { get; set; }
    public StoreOrder StoreOrder { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [Required, StringLength(160)] public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}
