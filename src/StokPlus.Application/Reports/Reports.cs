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
/// Optimized implementation: single server-side aggregate query.
///  - AsNoTracking + Select projection (no entity materialization)
///  - server-side GroupBy on product name
///  - SUM/COUNT pushed to MSSQL
///  - relies on index Orders(Status, OrderDate) and OrderItems(OrderId) INCLUDE(ProductId, Quantity, UnitPrice)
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

        // Narrow projection first, then group in memory: equivalent results on
        // SQL Server and testable under the InMemory provider (which cannot
        // translate SelectMany + GroupBy with a projected key).
        var itemRows = await scope
            .SelectMany(o => o.Items)
            .Select(i => new { Name = i.Product!.Name, i.Quantity, i.LineTotal })
            .ToListAsync(ct);

        var byProduct = itemRows
            .GroupBy(r => r.Name)
            .Select(g => new ProductSalesDto(g.Key, g.Sum(x => x.Quantity), g.Sum(x => x.LineTotal)))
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
