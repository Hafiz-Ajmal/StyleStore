using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

using Microsoft.EntityFrameworkCore;
using StyleStore.Models;              //just namespace

namespace StyleStore.Areas.Identity.Data;

public class StyleStoreIdentityDbContext : IdentityDbContext<ApplicationUser>
{
    public DbSet<Category> Categories { get; set; } = null!;
    public DbSet<Product> Products { get; set; } = null!;
    public DbSet<UserCartItem> UserCartItems { get; set; } = null!;
    public DbSet<StoreOrder> Orders { get; set; } = null!;
    public DbSet<StoreOrderLine> OrderLines { get; set; } = null!;
    public DbSet<ContactMessage> ContactMessages { get; set; } = null!;
    public DbSet<AdminNotification> AdminNotifications { get; set; } = null!;
    public StyleStoreIdentityDbContext(DbContextOptions<StyleStoreIdentityDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<UserCartItem>()
    .HasIndex(x => new { x.UserId, x.ProductId })
    .IsUnique();

        builder.Entity<UserCartItem>()
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<StoreOrder>()
            .HasOne(order => order.User)
            .WithMany()
            .HasForeignKey(order => order.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<StoreOrderLine>()
            .HasOne(line => line.StoreOrder)
            .WithMany(order => order.Lines)
            .HasForeignKey(line => line.StoreOrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<StoreOrderLine>()
            .HasOne(line => line.Product)
            .WithMany()
            .HasForeignKey(line => line.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<StoreOrder>().HasIndex(order => new { order.UserId, order.CreatedAtUtc });
        builder.Entity<AdminNotification>()
            .HasOne(notification => notification.Order)
            .WithMany()
            .HasForeignKey(notification => notification.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<AdminNotification>().HasIndex(notification => notification.OrderId).IsUnique();
        builder.Entity<AdminNotification>().HasIndex(notification => new { notification.IsRead, notification.CreatedAtUtc });

        builder.Entity<UserCartItem>()
            .HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
        // Customize the ASP.NET Identity model and override the defaults if needed.
        // For example, you can rename the ASP.NET Identity table names and more.
        // Add your customizations after calling base.OnModelCreating(builder);
    }
};
