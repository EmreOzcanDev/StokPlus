namespace StokPlus.Domain.Entities;

public class Warehouse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public ICollection<StockItem> StockItems { get; set; } = new List<StockItem>();
}
