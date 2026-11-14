using Bogus;
using Microsoft.EntityFrameworkCore;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using StokPlus.Infrastructure;

// Usage: dotnet run --project tools/StokPlus.SeedTool -- [connectionString] [orderCount]
var conn = args.Length > 0 ? args[0]
    : "Server=localhost,14330;Database=StokPlus;User Id=sa;Password=StokPlus!2026;TrustServerCertificate=True";
var orderCount = args.Length > 1 ? int.Parse(args[1]) : 120_000; // ~10 items/order -> ~1.2M items

var options = new DbContextOptionsBuilder<StokDbContext>()
    .UseSqlServer(conn)
    .Options;

using var db = new StokDbContext(options);
db.Database.EnsureCreated();

if (await db.Orders.CountAsync() > 0)
{
    Console.WriteLine($"Database already has {await db.Orders.CountAsync()} orders. Aborting to avoid duplicates.");
    return;
}

Console.WriteLine("Seeding reference data...");
var rng = new Random(2026);

var categories = new List<Category>();
foreach (var name in new[] { "Beverages", "Dairy", "Grocery", "Electronics", "Stationery" })
    categories.Add(new Category { Name = name });
db.Categories.AddRange(categories);
await db.SaveChangesAsync();

var products = new List<Product>();
for (var i = 1; i <= 50; i++)
{
    products.Add(new Product
    {
        Name = $"Product {i}",
        Sku = $"SKU-{i:D5}",
        UnitPrice = Math.Round((decimal)(rng.NextDouble() * 49 + 1), 2),
        CategoryId = categories[rng.Next(categories.Count)].Id,
        IsActive = true,
    });
}
db.Products.AddRange(products);
await db.SaveChangesAsync();

var warehouses = new List<Warehouse>();
for (var i = 1; i <= 3; i++)
    warehouses.Add(new Warehouse { Name = $"WH-{i}" });
db.Warehouses.AddRange(warehouses);
await db.SaveChangesAsync();

var customerNames = new Faker<Person>().Generate(200).Select(p => $"{p.FirstName} {p.LastName}").ToList();
var customers = new List<Customer>();
for (var i = 1; i <= 200; i++)
    customers.Add(new Customer { Name = customerNames[rng.Next(customerNames.Count)], Email = $"customer{i}@example.com" });
db.Customers.AddRange(customers);
await db.SaveChangesAsync();

Console.WriteLine($"Seeding {orderCount} orders (~{orderCount * 10} order items)...");
var batch = 10_000;
var done = 0;
var now = DateTime.UtcNow;
while (done < orderCount)
{
    var chunk = Math.Min(batch, orderCount - done);
    var orders = new List<Order>(chunk);
    var items = new List<OrderItem>(chunk * 12);
    for (var i = 0; i < chunk; i++)
    {
        var orderDate = now.AddDays(-(double)rng.Next(365));
        var status = rng.Next(100) switch
        {
            < 80 => OrderStatus.Completed,
            < 88 => OrderStatus.Shipped,
            < 95 => OrderStatus.Reserved,
            _ => OrderStatus.Cancelled,
        };
        var order = new Order
        {
            CustomerId = customers[rng.Next(customers.Count)].Id,
            Status = status,
            OrderDate = orderDate,
            TotalAmount = 0m,
        };
        if (status is OrderStatus.Shipped or OrderStatus.Completed)
            order.ShippedAt = orderDate.AddDays(1);
        if (status == OrderStatus.Completed)
            order.CompletedAt = orderDate.AddDays(2);
        orders.Add(order);
    }
    // Save first so order IDs are assigned on the same tracked instances
    db.Orders.AddRange(orders);
    await db.SaveChangesAsync();

    foreach (var order in orders)
    {
        var lineCount = 8 + rng.Next(5); // 8-12 items
        var subtotal = 0m;
        for (var l = 0; l < lineCount; l++)
        {
            var product = products[rng.Next(products.Count)];
            var qty = 1 + rng.Next(10);
            var item = new OrderItem
            {
                OrderId = order.Id,
                ProductId = product.Id,
                Quantity = qty,
                UnitPrice = product.UnitPrice,
            };
            items.Add(item);
            subtotal += item.LineTotal;
        }
        order.TotalAmount = subtotal;
    }
    db.UpdateRange(orders);
    db.OrderItems.AddRange(items);
    await db.SaveChangesAsync();
    done += chunk;
    Console.WriteLine($"  {done}/{orderCount} orders");
}

Console.WriteLine($"Done: {await db.Orders.CountAsync()} orders, {await db.OrderItems.CountAsync()} order items.");
