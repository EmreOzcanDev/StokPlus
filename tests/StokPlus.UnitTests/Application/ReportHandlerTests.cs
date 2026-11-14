using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StokPlus.Infrastructure;
using StokPlus.Application.Reports;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using Xunit;

namespace StokPlus.UnitTests.Application;

public class ReportHandlerTests
{
    private static (StokDbContext db, Product a, Product b) Seed()
    {
        var db = TestDb.Create();
        var cat = new Category { Name = "C" };
        var a = new Product { Name = "Alpha", Sku = "A", UnitPrice = 10m, CategoryId = 1 };
        var b = new Product { Name = "Beta", Sku = "B", UnitPrice = 5m, CategoryId = 1 };
        var customer = new Customer { Name = "Cust" };
        db.AddRange(cat, a, b, customer);
        db.SaveChanges();
        a.Id = 1; b.Id = 2;
        return (db, a, b);
    }

    private static void AddOrder(StokDbContext db, Customer customer, OrderStatus status, DateTime date, decimal total,
        (Product product, int qty)[] lines)
    {
        var order = new Order
        {
            CustomerId = customer.Id,
            Status = status,
            OrderDate = date,
            TotalAmount = total,
        };
        foreach (var (product, qty) in lines)
            order.Items.Add(new OrderItem { ProductId = product.Id, Quantity = qty, UnitPrice = product.UnitPrice });
        db.Orders.Add(order);
    }

    [Fact]
    public async Task SalesReport_ExcludesCancelledAndAggregates()
    {
        var (db, a, b) = Seed();
        var customer = db.Customers.Single();
        var now = DateTime.UtcNow;
        AddOrder(db, customer, OrderStatus.Completed, now.AddDays(-5), 30m, [(a, 2), (b, 2)]);
        AddOrder(db, customer, OrderStatus.Cancelled, now.AddDays(-4), 10m, [(a, 1)]);
        db.SaveChanges();

        var handler = new SalesReportHandler(db);
        var report = await handler.Handle(new SalesReportQuery(now.AddDays(-7), now), CancellationToken.None);

        report.OrderCount.Should().Be(1);
        report.TotalRevenue.Should().Be(30m);
        report.ProductCount.Should().Be(2);
        report.ByProduct.Single(p => p.ProductName == "Alpha").UnitsSold.Should().Be(2);
        report.ByProduct.Single(p => p.ProductName == "Alpha").Revenue.Should().Be(20m);
    }

    [Fact]
    public async Task SalesReport_EmptyWindow_ReturnsZeroes()
    {
        var db = TestDb.Create();
        var handler = new SalesReportHandler(db);

        var report = await handler.Handle(new SalesReportQuery(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow), CancellationToken.None);

        report.OrderCount.Should().Be(0);
        report.TotalRevenue.Should().Be(0m);
        report.ByProduct.Should().BeEmpty();
    }

    [Fact]
    public async Task OptimizedSalesReport_MatchesBaselineAggregation()
    {
        var (db, a, b) = Seed();
        var customer = db.Customers.Single();
        var now = DateTime.UtcNow;
        AddOrder(db, customer, OrderStatus.Shipped, now.AddDays(-2), 25m, [(a, 1), (b, 3)]);
        AddOrder(db, customer, OrderStatus.Pending, now.AddDays(-1), 10m, [(a, 1)]);
        db.SaveChanges();

        var optimized = await new OptimizedSalesReportHandler(db)
            .Handle(new OptimizedSalesReportQuery(now.AddDays(-7), now), CancellationToken.None);

        optimized.OrderCount.Should().Be(2);
        optimized.TotalRevenue.Should().Be(35m);
        optimized.ByProduct.Single(p => p.ProductName == "Beta").Should().Be(new ProductSalesDto("Beta", 3, 15m));
        optimized.ByProduct.First().Should().Be(new ProductSalesDto("Alpha", 2, 20m)); // ordered by revenue desc
    }

    [Fact]
    public async Task OptimizedSalesReport_EmptyWindow_ReturnsZeroes()
    {
        var db = TestDb.Create();
        var handler = new OptimizedSalesReportHandler(db);

        var report = await handler.Handle(new OptimizedSalesReportQuery(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow), CancellationToken.None);

        report.OrderCount.Should().Be(0);
        report.TotalRevenue.Should().Be(0m);
    }
}
