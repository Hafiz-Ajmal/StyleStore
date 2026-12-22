using System.ComponentModel.DataAnnotations;

namespace StyleStore.Models;

public class AdminNotification
{
    public const string MigrationName = "AddAdminNotifications";
    public int Id { get; set; }
    public int OrderId { get; set; }
    public StoreOrder Order { get; set; } = null!;
    [Required, StringLength(120)] public string Title { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Message { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
