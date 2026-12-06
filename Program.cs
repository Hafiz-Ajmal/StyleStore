using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StyleStore.Areas.Identity.Data;
using StyleStore.Models;
using StyleStore.Repositories;
using StyleStore.Repositories.Interfaces;
using StyleStore.Hubs;
var builder = WebApplication.CreateBuilder(args);



var connectionString = builder.Configuration.GetConnectionString("StyleStoreIdentityDbContextConnection") ?? throw new InvalidOperationException("Connection string 'StyleStoreIdentityDbContextConnection' not found.");

builder.Services.AddDbContext<StyleStoreIdentityDbContext>(
    options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<IProductRepository, ProductRepository>();

builder.Services.AddScoped(
    typeof(IRepository<>),
    typeof(Repository<>)
);

builder.Services.AddDefaultIdentity<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false).AddEntityFrameworkStores<StyleStoreIdentityDbContext>();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
// Add services to the container.
builder.Services.AddRazorPages();

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();
builder.Services.AddMemoryCache();

var app = builder.Build();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Customer}/{action=Index}/{id?}");

app.MapHub<NotificationHub>("/notificationHub");


//redundant 

// app.MapControllerRoute(
//     name: "Admin Home Page",
//     pattern: "{controller=Admin}/{action=Index}/{id?}");

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();







app.Run();
