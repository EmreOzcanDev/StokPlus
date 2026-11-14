using FluentAssertions;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using Xunit;

namespace StokPlus.UnitTests.Domain;

public class StockItemTests
{
    [Fact]
    public void Debit_with_expected_quantity_updates_and_decrements()
    {
        var item = new StockItem { ProductId = 1, WarehouseId = 1, Quantity = 10, RowVersion = new byte[] { 1, 2, 3 } };

        item.Debit(4);

        item.Quantity.Should().Be(6);
        item.RowVersion.Should().NotBeNull();
    }

    [Fact]
    public void Debit_below_zero_throws_insufficient_stock()
    {
        var item = new StockItem { ProductId = 1, WarehouseId = 1, Quantity = 2 };

        var act = () => item.Debit(5);

        act.Should().Throw<InsufficientStockException>();
        item.Quantity.Should().Be(2);
    }

    [Fact]
    public void Debit_with_stale_rowversion_throws_concurrency_conflict()
    {
        var item = new StockItem { ProductId = 1, WarehouseId = 1, Quantity = 10, RowVersion = new byte[] { 1, 2, 3 } };

        var act = () => item.Debit(1, expectedQuantity: 9);

        act.Should().Throw<ConcurrencyConflictException>();
    }

    [Fact]
    public void Credit_increments_quantity()
    {
        var item = new StockItem { ProductId = 1, WarehouseId = 1, Quantity = 3 };

        item.Credit(7);

        item.Quantity.Should().Be(10);
    }
}
