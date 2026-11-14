namespace StokPlus.Domain.Entities;

public class StockItem
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public int Quantity { get; set; }
    /// <summary>Row-version concurrency token (MSSQL rowversion).</summary>
    public byte[]? RowVersion { get; set; }

    public void Debit(int quantity, int? expectedQuantity = null)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (expectedQuantity is not null && expectedQuantity != Quantity)
            throw new ConcurrencyConflictException($"Stock for product {ProductId} changed concurrently.");
        if (Quantity < quantity)
            throw new InsufficientStockException(ProductId, WarehouseId, Quantity, quantity);
        Quantity -= quantity;
    }

    public void Credit(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        Quantity += quantity;
    }
}

public sealed class InsufficientStockException : Exception
{
    public InsufficientStockException(int productId, int warehouseId, int available, int requested)
        : base($"Insufficient stock for product {productId} in warehouse {warehouseId}: available {available}, requested {requested}.")
    {
        ProductId = productId;
        WarehouseId = warehouseId;
        Available = available;
        Requested = requested;
    }

    public int ProductId { get; }
    public int WarehouseId { get; }
    public int Available { get; }
    public int Requested { get; }
}

public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}
