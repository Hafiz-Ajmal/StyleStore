using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;
using StyleStore.Repositories;
using StyleStore.Repositories.Interfaces;
using StyleStore.Hubs;
using StyleStore.Middleware;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString(
        "StyleStoreIdentityDbContextConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'StyleStoreIdentityDbContextConnection' not found."
    );

// Database
builder.Services.AddDbContext<StyleStoreIdentityDbContext>(
    options => options.UseNpgsql(connectionString)
);

// Repositories
builder.Services.AddScoped<IProductRepository, ProductRepository>();

builder.Services.AddScoped(
    typeof(IRepository<>),
    typeof(Repository<>)
);

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Identity
builder.Services.AddDefaultIdentity<ApplicationUser>(
    options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    }
)
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<StyleStoreIdentityDbContext>();

// Session
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// MVC and Razor Pages
builder.Services.AddRazorPages();
builder.Services.AddControllersWithViews();

// SignalR
builder.Services.AddSignalR();

// In-memory cache
builder.Services.AddMemoryCache();

// Policy-based authorization
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminPortalAccess", policy =>
    {
        policy.RequireAuthenticatedUser();

        policy.RequireRole("Admin");

        policy.RequireClaim(
            "Permission",
            "ManageAdminPortal"
        );
    });
});


// Build application
var app = builder.Build();


// Create roles and configure Admin account
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var roleManager =
        services.GetRequiredService<RoleManager<IdentityRole>>();

    var userManager =
        services.GetRequiredService<UserManager<ApplicationUser>>();

    // Create roles if they don't exist
    string[] roles = { "Admin", "Customer" };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var result = await roleManager.CreateAsync(
                new IdentityRole(role)
            );

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to create role: {role}"
                );
            }
        }
    }

    // Find configured Admin account
    var adminEmail = app.Configuration["SeedAdmin:Email"];

    if (!string.IsNullOrWhiteSpace(adminEmail))
    {
        var adminUser =
            await userManager.FindByEmailAsync(adminEmail);

        if (adminUser == null)
        {
            app.Logger.LogWarning(
                "Configured admin account {AdminEmail} was not found; admin role provisioning was skipped.",
                adminEmail);
        }
        else
        {

        // Assign Admin role
        if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
        {
            var roleResult = await userManager.AddToRoleAsync(
                adminUser,
                "Admin"
            );

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Failed to assign Admin role."
                );
            }
        }

        // Assign Admin permission claim
        var adminClaims = await userManager.GetClaimsAsync(adminUser);

        if (!adminClaims.Any(c =>
            c.Type == "Permission" &&
            c.Value == "ManageAdminPortal"))
        {
            var claimResult = await userManager.AddClaimAsync(
                adminUser,
                new Claim("Permission", "ManageAdminPortal")
            );

            if (!claimResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Failed to assign Admin permission claim."
                );
            }
        }
        }
    }
}


// Routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Customer}/{action=Index}/{id?}"
);

app.MapHub<NotificationHub>("/notificationHub");


// Middleware pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseMiddleware<RequestCorrelationMiddleware>();
app.UseHttpsRedirection();

app.UseRouting();

app.UseSession();

app.UseAuthentication();

app.UseAuthorization();


// Static files and Razor Pages
app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
