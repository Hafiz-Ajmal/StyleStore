using System.ComponentModel.DataAnnotations;

namespace StyleStore.ViewModels;

public class ContactMessageViewModel
{
    [Required, StringLength(120)] public string Name { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = string.Empty;
    [Required, StringLength(160)] public string Subject { get; set; } = string.Empty;
    [Required, StringLength(4000, MinimumLength = 10)] public string Message { get; set; } = string.Empty;
}
