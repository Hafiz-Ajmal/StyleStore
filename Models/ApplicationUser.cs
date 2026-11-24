using Microsoft.AspNetCore.Identity;

namespace StyleStore.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
}