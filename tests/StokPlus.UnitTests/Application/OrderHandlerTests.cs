using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StokPlus.Infrastructure;
using StokPlus.Application.Orders;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using Xunit;

namespace StokPlus.UnitTests.Application;

public class OrderHandlerTests
{
    private static Task<T> act<T>(Func<Task<T>> a) => a();
    private static (StokDbContext db, Customer customer, Product product, int whA, int whB) Seed()
    {
        var db = TestDb.Create();
        var customer = new Customer { Name = "Cust" };
        var product = new Product { Name = "P", Sku = "S1", UnitPrice = 2m };
        var whA = new Warehouse { Name = "A" };
        var whB = new Warehouse { Name = "B" };
        db.AddRange(customer, product, whA, whB);
        db.SaveChanges();
        return (db, customer, product, whA.Id, whB.Id);
    }

    [Fact]
    public async Task CreateOrder_Success_SumsTotal()
    {
        var (db, customer, product, _, _) = Seed();
        var handler = new CreateOrderHandler(db);

        var dto = await handler.Handle(new CreateOrderCommand(customer.Id, new List<OrderItemInput> { new(1, 3) }, null), CancellationToken.None);

        dto.TotalAmount.Should().Be(6m);
        dto.Status.Should().Be(OrderStatus.Pending);
        dto.CustomerName.Should().Be("Cust");
    }

    [Fact]
    public async Task CreateOrder_UnknownCustomer_Throws()
    {
        var (db, _, product, _, _) = Seed();
        var handler = new CreateOrderHandler(db);

        var a = async () => await handler.Handle(new CreateOrderCommand(99, new List<OrderItemInput> { new(product.Id, 1) }, null), CancellationToken.None);
        await a.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task CreateOrder_UnknownProduct_Throws()
    {
        var (db, customer, _, _, _) = Seed();
        var handler = new CreateOrderHandler(db);

        var a = async () => await handler.Handle(new CreateOrderCommand(customer.Id, new List<OrderItemInput> { new(99, 1) }, null), CancellationToken.None);
        await a.Should().ThrowAsync<KeyNotFoundException>();
    }

    private async Task<Order> CreatePendingOrderAsync(StokDbContext db, Customer customer, Product product, int quantity)
    {
        var handler = new CreateOrderHandler(db);
        var dto = await handler.Handle(new CreateOrderCommand(customer.Id, new List<OrderItemInput> { new(product.Id, quantity) }, null), CancellationToken.None);
        return db.Orders.Single(o => o.Id == dto.Id);
    }

    [Fact]
    public async Task ReserveOrder_Success_DebitsLargestWarehouseAndWritesMovement()
    {
        var (db, customer, product, whA, whB) = Seed();
        db.StockItems.AddRange(
            new StockItem { ProductId = product.Id, WarehouseId = whA, Quantity = 2 },
            new StockItem { ProductId = product.Id, WarehouseId = whB, Quantity = 10 });
        db.SaveChanges();
        var order = await CreatePendingOrderAsync(db, customer, product, 3);

        var handler = new ReserveOrderHandler(db);
        var dto = await handler.Handle(new ReserveOrderCommand(order.Id, "u1"), CancellationToken.None);

        dto.Status.Should().Be(OrderStatus.Reserved);
        db.StockItems.Single(s => s.WarehouseId == whB).Quantity.Should().Be(7); // taken from largest
        db.StockItems.Single(s => s.WarehouseId == whA).Quantity.Should().Be(2);
        (await db.StockMovements.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task ReserveOrder_InsufficientStock_ThrowsAndDoesNotTransition()
    {
        var (db, customer, product, whA, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = product.Id, WarehouseId = whA, Quantity = 1 });
        db.SaveChanges();
        var order = await CreatePendingOrderAsync(db, customer, product, 5);

        var handler = new ReserveOrderHandler(db);
        var a = async () => await handler.Handle(new ReserveOrderCommand(order.Id, null), CancellationToken.None);
        await a.Should().ThrowAsync<InsufficientStockException>();

        db.Orders.Single(o => o.Id == order.Id).Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task ReserveOrder_NotFound_Throws()
    {
        var db = TestDb.Create();
        var handler = new ReserveOrderHandler(db);

        var a = async () => await handler.Handle(new ReserveOrderCommand(99, null), CancellationToken.None);
        await a.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task ShipOrder_FromPending_ThrowsInvalidTransition()
    {
        var (db, customer, product, _, _) = Seed();
        var order = await CreatePendingOrderAsync(db, customer, product, 1);

        var handler = new ShipOrderHandler(db);
        var a = async () => await handler.Handle(new ShipOrderCommand(order.Id), CancellationToken.None);
        await a.Should().ThrowAsync<InvalidOrderTransitionException>();
    }

    [Fact]
    public async Task ShipOrder_FromReserved_SetsShippedAt()
    {
        var (db, customer, product, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = product.Id, WarehouseId = wh, Quantity = 10 });
        db.SaveChanges();
        var order = await CreatePendingOrderAsync(db, customer, product, 1);
        order.Reserve();
        db.SaveChanges();

        var handler = new ShipOrderHandler(db);
        var dto = await handler.Handle(new ShipOrderCommand(order.Id), CancellationToken.None);

        dto.Status.Should().Be(OrderStatus.Shipped);
        db.Orders.Single(o => o.Id == order.Id).ShippedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task CompleteOrder_FromShipped_SetsCompletedAt()
    {
        var (db, customer, product, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = product.Id, WarehouseId = wh, Quantity = 10 });
        db.SaveChanges();
        var order = await CreatePendingOrderAsync(db, customer, product, 1);
        order.Reserve();
        order.Ship();
        db.SaveChanges();

        var handler = new CompleteOrderHandler(db);
        var dto = await handler.Handle(new CompleteOrderCommand(order.Id), CancellationToken.None);

        dto.Status.Should().Be(OrderStatus.Completed);
        db.Orders.Single(o => o.Id == order.Id).CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task CancelOrder_FromPending_DoesNotReleaseStock()
    {
        var (db, customer, product, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = product.Id, WarehouseId = wh, Quantity = 10 });
        db.SaveChanges();
        var order = await CreatePendingOrderAsync(db, customer, product, 1);

        var handler = new CancelOrderHandler(db);
        var dto = await handler.Handle(new CancelOrderCommand(order.Id, null), CancellationToken.None);

        dto.Status.Should().Be(OrderStatus.Cancelled);
        db.StockItems.Single(s => s.ProductId == product.Id).Quantity.Should().Be(10); // nothing was reserved
        (await db.StockMovements.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CancelOrder_FromReserved_ReleasesStock()
    {
        var (db, customer, product, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = product.Id, WarehouseId = wh, Quantity = 10 });
        db.SaveChanges();
        var order = await CreatePendingOrderAsync(db, customer, product, 4);
        await new ReserveOrderHandler(db).Handle(new ReserveOrderCommand(order.Id, null), CancellationToken.None);

        var handler = new CancelOrderHandler(db);
        var dto = await handler.Handle(new CancelOrderCommand(order.Id, "u1"), CancellationToken.None);

        dto.Status.Should().Be(OrderStatus.Cancelled);
        db.StockItems.Single(s => s.ProductId == product.Id).Quantity.Should().Be(10);
        (await db.StockMovements.CountAsync()).Should().Be(2); // reserve + release
    }

    [Fact]
    public async Task GetOrders_FiltersByCustomerAndStatus()
    {
        var (db, customer, product, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = product.Id, WarehouseId = wh, Quantity = 20 });
        db.SaveChanges();
        var order1 = await CreatePendingOrderAsync(db, customer, product, 1);
        order1.Reserve();
        db.SaveChanges();
        var otherCustomer = new Customer { Name = "Other" };
        db.Customers.Add(otherCustomer);
        db.SaveChanges();
        var order2 = await CreatePendingOrderAsync(db, otherCustomer, product, 1);

        var handler = new GetOrdersHandler(db);
        var all = await handler.Handle(new GetOrdersQuery(null, null, 1, 10), CancellationToken.None);
        var byCustomer = await handler.Handle(new GetOrdersQuery(customer.Id, null, 1, 10), CancellationToken.None);
        var reserved = await handler.Handle(new GetOrdersQuery(null, OrderStatus.Reserved, 1, 10), CancellationToken.None);

        all.Total.Should().Be(2);
        byCustomer.Items.Should().HaveCount(1);
        reserved.Items.Should().HaveCount(1);
        reserved.Items.Should().OnlyContain(o => o.Status == OrderStatus.Reserved);
    }

    [Fact]
    public async Task GetOrder_ReturnsDetailWithItems()
    {
        var (db, customer, product, _, _) = Seed();
        var order = await CreatePendingOrderAsync(db, customer, product, 3);

        var handler = new GetOrderHandler(db);
        var detail = await handler.Handle(new GetOrderQuery(order.Id), CancellationToken.None);

        detail.CustomerName.Should().Be("Cust");
        detail.Items.Should().HaveCount(1);
        detail.Items[0].ProductName.Should().Be("P");
        detail.Items[0].LineTotal.Should().Be(6m);
    }

    [Fact]
    public async Task GetOrder_NotFound_Throws()
    {
        var db = TestDb.Create();
        var handler = new GetOrderHandler(db);

        var a = async () => await handler.Handle(new GetOrderQuery(99), CancellationToken.None);
        await a.Should().ThrowAsync<KeyNotFoundException>();
    }
}
