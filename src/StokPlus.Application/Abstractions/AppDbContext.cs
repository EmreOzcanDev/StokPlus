using Microsoft.EntityFrameworkCore;
using StokPlus.Domain.Entities;

namespace StokPlus.Application.Abstractions;

/// <summary>
/// Persistence abstraction implemented by <c>StokPlus.Infrastructure.StokDbContext</c>.
/// Handlers depend on this so the Application layer stays free of EF packages.
/// </summary>
public abstract class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions options) : base(options) { }

    public DbSet<User> Users { get; set; } = null!;
    public DbSet<Category> Categories { get; set; } = null!;
    public DbSet<Supplier> Suppliers { get; set; } = null!;
    public DbSet<Warehouse> Warehouses { get; set; } = null!;
    public DbSet<Product> Products { get; set; } = null!;
    public DbSet<StockItem> StockItems { get; set; } = null!;
    public DbSet<StockMovement> StockMovements { get; set; } = null!;
    public DbSet<Customer> Customers { get; set; } = null!;
    public DbSet<Order> Orders { get; set; } = null!;
    public DbSet<OrderItem> OrderItems { get; set; } = null!;
}
