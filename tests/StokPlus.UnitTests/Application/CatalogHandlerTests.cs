using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StokPlus.Infrastructure;
using StokPlus.Application.Catalog;
using Xunit;

namespace StokPlus.UnitTests.Application;

public class CatalogHandlerTests
{
    private static Task<T> act<T>(Func<Task<T>> a) => a();
    [Fact]
    public async Task CreateCategory_New_SavesAndReturnsDto()
    {
        using var db = TestDb.Create();
        var handler = new CreateCategoryHandler(db);

        var dto = await handler.Handle(new CreateCategoryCommand("Beverages", "Drinks"), CancellationToken.None);

        dto.Name.Should().Be("Beverages");
        dto.Id.Should().BePositive();
        (await db.Categories.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateCategory_Duplicate_Throws()
    {
        using var db = TestDb.Create();
        db.Categories.Add(new StokPlus.Domain.Entities.Category { Name = "Dup" });
        await db.SaveChangesAsync();

        var handler = new CreateCategoryHandler(db);

        var a = async () => await handler.Handle(new CreateCategoryCommand("Dup", null), CancellationToken.None);
        await a.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*already exists*");
    }

    [Fact]
    public async Task GetCategories_ReturnsOrdered()
    {
        using var db = TestDb.Create();
        db.Categories.AddRange(new StokPlus.Domain.Entities.Category { Name = "B" },
                               new StokPlus.Domain.Entities.Category { Name = "A" });
        await db.SaveChangesAsync();

        var handler = new GetCategoriesHandler(db);
        var result = await handler.Handle(new GetCategoriesQuery(), CancellationToken.None);

        result.Select(c => c.Name).Should().ContainInOrder("A", "B");
    }

    [Fact]
    public async Task CreateSupplier_SavesAndReturnsDto()
    {
        using var db = TestDb.Create();
        var handler = new CreateSupplierHandler(db);

        var dto = await handler.Handle(new CreateSupplierCommand("Acme", "a@b.c", "123", "Addr"), CancellationToken.None);

        dto.Name.Should().Be("Acme");
        dto.ContactEmail.Should().Be("a@b.c");
    }

    [Fact]
    public async Task GetSuppliers_ReturnsOrdered()
    {
        using var db = TestDb.Create();
        db.Suppliers.AddRange(new StokPlus.Domain.Entities.Supplier { Name = "B" },
                             new StokPlus.Domain.Entities.Supplier { Name = "A" });
        await db.SaveChangesAsync();

        var handler = new GetSuppliersHandler(db);
        (await handler.Handle(new GetSuppliersQuery(), CancellationToken.None)).Select(s => s.Name).Should().ContainInOrder("A", "B");
    }

    [Fact]
    public async Task CreateWarehouse_SavesAndReturnsDto()
    {
        using var db = TestDb.Create();
        var handler = new CreateWarehouseHandler(db);

        var dto = await handler.Handle(new CreateWarehouseCommand("WH-1", "Addr"), CancellationToken.None);

        dto.Name.Should().Be("WH-1");
    }

    [Fact]
    public async Task GetWarehouses_ReturnsOrdered()
    {
        using var db = TestDb.Create();
        db.Warehouses.AddRange(new StokPlus.Domain.Entities.Warehouse { Name = "B" },
                              new StokPlus.Domain.Entities.Warehouse { Name = "A" });
        await db.SaveChangesAsync();

        var handler = new GetWarehousesHandler(db);
        (await handler.Handle(new GetWarehousesQuery(), CancellationToken.None)).Select(w => w.Name).Should().ContainInOrder("A", "B");
    }

    private async Task<StokPlus.Domain.Entities.Category> SeedCategoryAsync()
    {
        using var db = TestDb.Create();
        var c = new StokPlus.Domain.Entities.Category { Name = "C1" };
        db.Categories.Add(c);
        await db.SaveChangesAsync();
        return c;
    }

    [Fact]
    public async Task CreateProduct_New_SavesAndReturnsDtoWithCategoryName()
    {
        using var db = TestDb.Create();
        var c = new StokPlus.Domain.Entities.Category { Name = "Cat" };
        db.Categories.Add(c);
        await db.SaveChangesAsync();

        var handler = new CreateProductHandler(db);
        var dto = await handler.Handle(new CreateProductCommand("P1", "SKU-1", null, 10m, c.Id, null), CancellationToken.None);

        dto.Name.Should().Be("P1");
        dto.CategoryName.Should().Be("Cat");
    }

    [Fact]
    public async Task CreateProduct_DuplicateSku_Throws()
    {
        using var db = TestDb.Create();
        db.Products.Add(new StokPlus.Domain.Entities.Product { Sku = "SKU-1", Name = "X" });
        await db.SaveChangesAsync();

        var handler = new CreateProductHandler(db);
        var a = async () => await handler.Handle(new CreateProductCommand("P", "SKU-1", null, 1m, 1, null), CancellationToken.None);
        await a.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already exists*");
    }

    [Fact]
    public async Task CreateProduct_UnknownCategory_Throws()
    {
        using var db = TestDb.Create();
        var handler = new CreateProductHandler(db);

        var a = async () => await handler.Handle(new CreateProductCommand("P", "SKU-1", null, 1m, 99, null), CancellationToken.None);
        await a.Should().ThrowAsync<InvalidOperationException>().WithMessage("*not found*");
    }

    [Fact]
    public async Task UpdateProduct_Partial_UpdatesOnlyProvidedFields()
    {
        using var db = TestDb.Create();
        var c = new StokPlus.Domain.Entities.Category { Name = "Cat" };
        db.Categories.Add(c);
        var p = new StokPlus.Domain.Entities.Product { Name = "Old", Sku = "S", UnitPrice = 1m, CategoryId = c.Id };
        db.Products.Add(p);
        await db.SaveChangesAsync();

        var handler = new UpdateProductHandler(db);
        var dto = await handler.Handle(new UpdateProductCommand(p.Id, "NewName", null, 5m, null), CancellationToken.None);

        dto.Name.Should().Be("NewName");
        dto.UnitPrice.Should().Be(5m);
        (db.Products.Local.Single()).Sku.Should().Be("S"); // untouched
    }

    [Fact]
    public async Task UpdateProduct_NotFound_Throws()
    {
        using var db = TestDb.Create();
        var handler = new UpdateProductHandler(db);

        var a = async () => await handler.Handle(new UpdateProductCommand(99, null, null, null, null), CancellationToken.None);
        await a.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetProducts_Paginates()
    {
        using var db = TestDb.Create();
        var c = new StokPlus.Domain.Entities.Category { Name = "Cat" };
        db.Categories.Add(c);
        for (var i = 1; i <= 5; i++)
            db.Products.Add(new StokPlus.Domain.Entities.Product { Name = $"P{i}", Sku = $"S{i}", CategoryId = c.Id });
        await db.SaveChangesAsync();

        var handler = new GetProductsHandler(db);
        var page1 = await handler.Handle(new GetProductsQuery(1, 2), CancellationToken.None);
        var page3 = await handler.Handle(new GetProductsQuery(3, 2), CancellationToken.None);

        page1.Total.Should().Be(5);
        page1.Items.Should().HaveCount(2);
        page3.Items.Should().HaveCount(1);
    }
}
