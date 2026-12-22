using System.ComponentModel.DataAnnotations;

namespace StyleStore.ViewModels;

public class CategoryFormViewModel
{
    public int? Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Url, StringLength(2048)]
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;
}
