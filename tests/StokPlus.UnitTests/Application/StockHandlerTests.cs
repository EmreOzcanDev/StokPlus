using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StokPlus.Infrastructure;
using StokPlus.Application.Stock;
using StokPlus.Domain.Entities;
using Xunit;

namespace StokPlus.UnitTests.Application;

public class StockHandlerTests
{
    private static Task<T> act<T>(Func<Task<T>> a) => a();
    private static (StokDbContext db, int productId, int whA, int whB) Seed()
    {
        var db = TestDb.Create();
        var product = new Product { Name = "P", Sku = "S1" };
        var whA = new Warehouse { Name = "A" };
        var whB = new Warehouse { Name = "B" };
        db.AddRange(product, whA, whB);
        db.SaveChanges();
        return (db, product.Id, whA.Id, whB.Id);
    }

    [Fact]
    public async Task AdjustStock_NewRow_CreatesAndCredits()
    {
        var (db, pid, wh, _) = Seed();
        var handler = new AdjustStockHandler(db);

        var dto = await handler.Handle(new AdjustStockCommand(pid, wh, 10, "Initial", "u1"), CancellationToken.None);

        dto.Quantity.Should().Be(10);
        dto.ProductName.Should().Be("P");
        (await db.StockMovements.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AdjustStock_Debit_ReducesQuantity()
    {
        var (db, pid, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = pid, WarehouseId = wh, Quantity = 5 });
        db.SaveChanges();

        var handler = new AdjustStockHandler(db);
        var dto = await handler.Handle(new AdjustStockCommand(pid, wh, -2, null, null), CancellationToken.None);

        dto.Quantity.Should().Be(3);
    }

    [Fact]
    public async Task AdjustStock_Insufficient_Throws()
    {
        var (db, pid, wh, _) = Seed();
        db.StockItems.Add(new StockItem { ProductId = pid, WarehouseId = wh, Quantity = 1 });
        db.SaveChanges();

        var handler = new AdjustStockHandler(db);
        var a = async () => await handler.Handle(new AdjustStockCommand(pid, wh, -5, null, null), CancellationToken.None);
        await a.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task AdjustStock_NegativeWithoutRow_Throws()
    {
        var (db, pid, wh, _) = Seed();
        var handler = new AdjustStockHandler(db);

        var a = async () => await handler.Handle(new AdjustStockCommand(pid, wh, -1, null, null), CancellationToken.None);
        await a.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task TransferStock_SameWarehouse_Throws()
    {
        var (db, pid, wh, _) = Seed();
        var handler = new TransferStockHandler(db);

        var a = async () => await handler.Handle(new TransferStockCommand(pid, wh, wh, 1, null), CancellationToken.None);
        await a.Should().ThrowAsync<InvalidOperationException>().WithMessage("*differ*");
    }

    [Fact]
    public async Task TransferStock_SourceEmpty_Throws()
    {
        var (db, pid, whA, whB) = Seed();
        var handler = new TransferStockHandler(db);

        var a = async () => await handler.Handle(new TransferStockCommand(pid, whA, whB, 1, null), CancellationToken.None);
        await a.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task TransferStock_Success_MovesQuantityAndWritesTwoMovements()
    {
        var (db, pid, whA, whB) = Seed();
        db.StockItems.Add(new StockItem { ProductId = pid, WarehouseId = whA, Quantity = 10 });
        db.SaveChanges();

        var handler = new TransferStockHandler(db);
        var result = await handler.Handle(new TransferStockCommand(pid, whA, whB, 4, "u1"), CancellationToken.None);

        result.Should().HaveCount(2);
        result.Single(s => s.WarehouseId == whA).Quantity.Should().Be(6);
        result.Single(s => s.WarehouseId == whB).Quantity.Should().Be(4);
        (await db.StockMovements.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task GetStock_FiltersByProductAndWarehouse()
    {
        var (db, pid, whA, whB) = Seed();
        var other = new Product { Name = "Q", Sku = "S2" };
        db.Products.Add(other);
        db.StockItems.AddRange(
            new StockItem { ProductId = pid, WarehouseId = whA, Quantity = 1 },
            new StockItem { ProductId = pid, WarehouseId = whB, Quantity = 2 },
            new StockItem { ProductId = other.Id, WarehouseId = whA, Quantity = 3 });
        db.SaveChanges();

        var handler = new GetStockHandler(db);
        var all = await handler.Handle(new GetStockQuery(null, null), CancellationToken.None);
        var byProduct = await handler.Handle(new GetStockQuery(pid, null), CancellationToken.None);
        var byWarehouse = await handler.Handle(new GetStockQuery(null, whB), CancellationToken.None);

        all.Should().HaveCount(3);
        byProduct.Should().HaveCount(2);
        byWarehouse.Should().HaveCount(1);
        byWarehouse.Should().OnlyContain(s => s.WarehouseId == whB);
    }

    [Fact]
    public async Task GetStockMovements_FiltersAndPaginates()
    {
        var (db, pid, wh, _) = Seed();
        for (var i = 0; i < 5; i++)
            db.StockMovements.Add(new StockMovement
            {
                ProductId = pid,
                WarehouseId = wh,
                Type = StokPlus.Domain.Enums.StockMovementType.In,
                Quantity = i,
                CreatedAt = DateTime.UtcNow.AddHours(i)
            });
        db.SaveChanges();

        var handler = new GetStockMovementsHandler(db);
        var page = await handler.Handle(new GetStockMovementsQuery(pid, 1, 2), CancellationToken.None);

        page.Should().HaveCount(2);
        page[0].Quantity.Should().Be(4); // newest first
    }
}
