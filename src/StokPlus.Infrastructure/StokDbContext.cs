using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;

namespace StokPlus.Infrastructure;

public class StokDbContext : AppDbContext
{
    public StokDbContext(DbContextOptions<StokDbContext> options) : base(options) { }
    protected StokDbContext(DbContextOptions options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);

        mb.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.Username).HasMaxLength(100).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.RefreshToken).HasMaxLength(512);
        });

        mb.Entity<Category>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
        });

        mb.Entity<Supplier>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ContactEmail).HasMaxLength(254);
            e.Property(x => x.Phone).HasMaxLength(32);
            e.Property(x => x.Address).HasMaxLength(500);
        });

        mb.Entity<Warehouse>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Address).HasMaxLength(500);
        });

        mb.Entity<Product>(e =>
        {
            e.HasIndex(x => x.Sku).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Sku).HasMaxLength(64).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.HasOne(p => p.Category).WithMany(c => c.Products).HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Supplier).WithMany(s => s.Products).HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.SetNull);
        });

        mb.Entity<StockItem>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.WarehouseId }).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(s => s.Product).WithMany().HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.Warehouse).WithMany(w => w.StockItems).HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<StockMovement>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.CreatedAt });
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
        });

        mb.Entity<Customer>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Phone).HasMaxLength(32);
            e.Property(x => x.Address).HasMaxLength(500);
        });

        mb.Entity<Order>(e =>
        {
            // Sales report: date-range seek, covered (no key lookups for Status / TotalAmount).
            // Status is an include, not a key: the report filters with Status != Cancelled.
            e.HasIndex(x => x.OrderDate).HasDatabaseName("IX_Orders_OrderDate_Included")
                .IncludeProperties(x => new { x.Status, x.TotalAmount });
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.TotalAmount).HasPrecision(18, 4);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(o => o.Customer).WithMany(c => c.Orders).HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<OrderItem>(e =>
        {
            // Covering index so the report aggregate never touches the heap.
            e.HasIndex(x => x.OrderId).HasDatabaseName("IX_OrderItems_OrderId_Included")
                .IsClustered(false)
                .IncludeProperties(x => new { x.ProductId, x.Quantity, x.UnitPrice });
            e.Property(x => x.Quantity).IsRequired();
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.HasOne(i => i.Order).WithMany(o => o.Items).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
