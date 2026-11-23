using MediatR;
using Microsoft.EntityFrameworkCore;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Enums;

namespace StokPlus.Application.Reports;

public record SalesReportQuery(DateTime From, DateTime To) : IRequest<SalesReportDto>;

/// <summary>
/// Baseline implementation: loads every order + item in the window into memory
/// and aggregates in C#. Used as the performance baseline.
/// </summary>
public class SalesReportHandler : IRequestHandler<SalesReportQuery, SalesReportDto>
{
    private readonly AppDbContext _db;
    public SalesReportHandler(AppDbContext db) => _db = db;

    public async Task<SalesReportDto> Handle(SalesReportQuery request, CancellationToken ct)
    {
        var orders = await _db.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .Where(o => o.OrderDate >= request.From && o.OrderDate < request.To && o.Status != OrderStatus.Cancelled)
            .ToListAsync(ct);

        var byProduct = orders
            .SelectMany(o => o.Items)
            .GroupBy(i => i.Product!.Name)
            .Select(g => new ProductSalesDto(g.Key, g.Sum(x => x.Quantity), g.Sum(x => x.LineTotal)))
            .OrderByDescending(p => p.Revenue)
            .ToList();

        return new SalesReportDto(
            byProduct,
            orders.Sum(o => o.TotalAmount),
            orders.Count,
            byProduct.Count);
    }
}

public record OptimizedSalesReportQuery(DateTime From, DateTime To) : IRequest<SalesReportDto>;

/// <summary>
/// Optimized implementation: the aggregation runs in SQL Server.
///  - AsNoTracking + Select projections (no entity materialization)
///  - GroupBy(ProductId) with SUM pushed to MSSQL: one row per product comes back
///    instead of every order line in the window
///  - covered by indexes Orders(OrderDate) INCLUDE(Status, TotalAmount) and
///    OrderItems(OrderId) INCLUDE(ProductId, Quantity, UnitPrice)
/// </summary>
public class OptimizedSalesReportHandler : IRequestHandler<OptimizedSalesReportQuery, SalesReportDto>
{
    private readonly AppDbContext _db;
    public OptimizedSalesReportHandler(AppDbContext db) => _db = db;

    public async Task<SalesReportDto> Handle(OptimizedSalesReportQuery request, CancellationToken ct)
    {
        var scope = _db.Orders.AsNoTracking()
            .Where(o => o.OrderDate >= request.From && o.OrderDate < request.To && o.Status != OrderStatus.Cancelled);

        var totals = await scope
            .GroupBy(_ => 1)
            .Select(g => new { TotalRevenue = g.Sum(o => o.TotalAmount), OrderCount = g.Count() })
            .ToListAsync(ct);

        var perProductId = await _db.OrderItems.AsNoTracking()
            .Where(i => i.Order!.OrderDate >= request.From && i.Order.OrderDate < request.To && i.Order.Status != OrderStatus.Cancelled)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, UnitsSold = g.Sum(i => i.Quantity), Revenue = g.Sum(i => i.UnitPrice * i.Quantity) })
            .ToListAsync(ct);

        var productIds = perProductId.Select(r => r.ProductId).ToList();
        var names = await _db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name })
            .ToDictionaryAsync(p => p.Id, p => p.Name, ct);

        // Product names are not unique; merge by name to match the baseline report.
        var byProduct = perProductId
            .GroupBy(r => names[r.ProductId])
            .Select(g => new ProductSalesDto(g.Key, g.Sum(x => x.UnitsSold), g.Sum(x => x.Revenue)))
            .OrderByDescending(p => p.Revenue)
            .ToList();

        return new SalesReportDto(
            byProduct,
            totals.Sum(t => t.TotalRevenue),
            totals.Sum(t => t.OrderCount),
            byProduct.Count);
    }
}

public record ProductSalesDto(string ProductName, int UnitsSold, decimal Revenue);

public record SalesReportDto(
    List<ProductSalesDto> ByProduct,
    decimal TotalRevenue,
    int OrderCount,
    int ProductCount);
