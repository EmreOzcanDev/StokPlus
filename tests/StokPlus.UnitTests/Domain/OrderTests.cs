using FluentAssertions;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using Xunit;

namespace StokPlus.UnitTests.Domain;

public class OrderTests
{
    private static Order NewOrder() => new() { CustomerId = 1 };

    [Fact]
    public void New_order_starts_pending()
    {
        NewOrder().Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public void Full_happy_path_transitions()
    {
        var o = NewOrder();
        o.Reserve();
        o.Ship();
        o.Complete();

        o.Status.Should().Be(OrderStatus.Completed);
        o.ShippedAt.Should().NotBeNull();
        o.CompletedAt.Should().NotBeNull();
    }

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Reserved)]
    [InlineData(OrderStatus.Completed, OrderStatus.Cancelled)]
    public void Invalid_transition_throws(OrderStatus from, OrderStatus to)
    {
        var o = NewOrder();
        o.Status = from;

        Action act = to switch
        {
            OrderStatus.Shipped => () => o.Ship(),
            OrderStatus.Reserved => () => o.Reserve(),
            OrderStatus.Cancelled => () => o.Cancel(),
            _ => () => { }
        };

        act.Should().Throw<InvalidOrderTransitionException>();
    }

    [Fact]
    public void Cancel_from_reserved_is_allowed()
    {
        var o = NewOrder();
        o.Reserve();
        o.Cancel();

        o.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void AddItem_computes_line_total_and_order_total()
    {
        var o = NewOrder();
        var product = new Product { Id = 1, Name = "X", Sku = "X", UnitPrice = 10m };

        o.AddItem(product, 3);

        o.Items.Should().HaveCount(1);
        o.Items.First().LineTotal.Should().Be(30m);
        o.TotalAmount.Should().Be(30m);
    }
}
