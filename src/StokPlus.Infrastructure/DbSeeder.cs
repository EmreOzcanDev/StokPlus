using Microsoft.EntityFrameworkCore;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;

namespace StokPlus.Infrastructure;

public static class DbSeeder
{
    /// <summary>Ensures a default admin user and a minimal demo dataset exist.</summary>
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher passwords, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(ct))
        {
            db.Users.Add(new User
            {
                Username = "admin",
                PasswordHash = passwords.Hash("Admin123!"),
                FullName = "Administrator",
                Role = Domain.Enums.UserRole.Admin
            });
            db.Users.Add(new User
            {
                Username = "manager",
                PasswordHash = passwords.Hash("Manager123!"),
                FullName = "Marge Manager",
                Role = Domain.Enums.UserRole.Manager
            });
            db.Users.Add(new User
            {
                Username = "staff",
                PasswordHash = passwords.Hash("Staff123!"),
                FullName = "Steve Staff",
                Role = Domain.Enums.UserRole.Staff
            });
        }

        if (!await db.Categories.AnyAsync(ct))
        {
            var c1 = new Category { Name = "Electronics", Description = "Consumer electronics" };
            var c2 = new Category { Name = "Office", Description = "Office supplies" };
            db.Categories.AddRange(c1, c2);
            await db.SaveChangesAsync(ct);
        }
        var categories = await db.Categories.OrderBy(c => c.Id).ToListAsync(ct);
        var electronics = categories.FirstOrDefault(c => c.Name == "Electronics") ?? categories[0];
        var office = categories.FirstOrDefault(c => c.Name == "Office") ?? categories[0];

        if (!await db.Warehouses.AnyAsync(ct))
        {
            db.Warehouses.Add(new Warehouse { Name = "Main Warehouse", Address = "1 Main St" });
            db.Warehouses.Add(new Warehouse { Name = "North Warehouse", Address = "2 North Ave" });
        }

        var supplier = await db.Suppliers.FirstOrDefaultAsync(ct);
        if (supplier is null)
        {
            supplier = db.Suppliers.Add(new Supplier { Name = "Acme Supplies", ContactEmail = "sales@acme.example" }).Entity;
            await db.SaveChangesAsync(ct);
        }

        if (!await db.Products.AnyAsync(ct))
        {
            db.Products.Add(new Product { Name = "USB-C Cable", Sku = "USB-001", UnitPrice = 9.99m, CategoryId = electronics.Id, SupplierId = supplier.Id });
            db.Products.Add(new Product { Name = "Mechanical Keyboard", Sku = "KB-001", UnitPrice = 89.99m, CategoryId = electronics.Id, SupplierId = supplier.Id });
            db.Products.Add(new Product { Name = "A4 Paper Pack", Sku = "PAP-001", UnitPrice = 12.50m, CategoryId = office.Id, SupplierId = supplier.Id });
        }

        if (!await db.Customers.AnyAsync(ct))
        {
            db.Customers.Add(new Customer { Name = "Ada Customer", Email = "ada@example.com" });
        }

        await db.SaveChangesAsync(ct);
    }
}
