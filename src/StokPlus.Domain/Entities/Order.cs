using StokPlus.Domain.Enums;

namespace StokPlus.Domain.Entities;

public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;
    public DateTime? ShippedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public byte[]? RowVersion { get; set; }
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    public void AddItem(Product product, int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        var item = new OrderItem
        {
            ProductId = product.Id,
            Quantity = quantity,
            UnitPrice = product.UnitPrice
        };
        Items.Add(item);
        TotalAmount = Items.Sum(i => i.UnitPrice * i.Quantity);
    }

    /// <summary>
    /// State machine: Pending → Reserved → Shipped → Completed;
    /// Pending/Reserved → Cancelled. No other transitions are allowed.
    /// </summary>
    public void Reserve()
    {
        TransitionTo(OrderStatus.Reserved);
    }

    public void Ship()
    {
        TransitionTo(OrderStatus.Shipped);
        ShippedAt ??= DateTime.UtcNow;
    }

    public void Complete()
    {
        TransitionTo(OrderStatus.Completed);
        CompletedAt = DateTime.UtcNow;
    }

    public void Cancel()
    {
        TransitionTo(OrderStatus.Cancelled);
    }

    private void TransitionTo(OrderStatus next)
    {
        var allowed = (Status, next) switch
        {
            (OrderStatus.Pending, OrderStatus.Reserved) => true,
            (OrderStatus.Reserved, OrderStatus.Shipped) => true,
            (OrderStatus.Shipped, OrderStatus.Completed) => true,
            (OrderStatus.Pending, OrderStatus.Cancelled) => true,
            (OrderStatus.Reserved, OrderStatus.Cancelled) => true,
            _ => false
        };
        if (!allowed)
            throw new InvalidOrderTransitionException(Status, next);
        Status = next;
    }
}

public sealed class InvalidOrderTransitionException : Exception
{
    public InvalidOrderTransitionException(OrderStatus from, OrderStatus to)
        : base($"Invalid order transition {from} → {to}.")
    {
        From = from;
        To = to;
    }

    public OrderStatus From { get; }
    public OrderStatus To { get; }
}
