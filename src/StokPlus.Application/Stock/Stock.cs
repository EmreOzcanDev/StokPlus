using MediatR;
using Microsoft.EntityFrameworkCore;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;

namespace StokPlus.Application.Stock;

public record AdjustStockCommand(int ProductId, int WarehouseId, int QuantityDelta, string? Reason, string? UserId)
    : IRequest<StockItemDto>;

public record TransferStockCommand(int ProductId, int FromWarehouseId, int ToWarehouseId, int Quantity, string? UserId)
    : IRequest<IReadOnlyList<StockItemDto>>;

public record GetStockQuery(int? ProductId, int? WarehouseId) : IRequest<IReadOnlyList<StockItemDto>>;

public record GetStockMovementsQuery(int? ProductId, int Page, int PageSize) : IRequest<IReadOnlyList<StockMovementDto>>;

public record StockItemDto(int Id, int ProductId, string ProductName, int WarehouseId, string WarehouseName, int Quantity);

public record StockMovementDto(long Id, int ProductId, int WarehouseId, string Type, int Quantity, string? Reason, string? CreatedBy, DateTime CreatedAt);

public class AdjustStockHandler : IRequestHandler<AdjustStockCommand, StockItemDto>
{
    private readonly AppDbContext _db;
    public AdjustStockHandler(AppDbContext db) => _db = db;

    public async Task<StockItemDto> Handle(AdjustStockCommand request, CancellationToken ct)
    {
        var item = await _db.StockItems
            .FirstOrDefaultAsync(s => s.ProductId == request.ProductId && s.WarehouseId == request.WarehouseId, ct);

        if (item is null)
        {
            if (request.QuantityDelta < 0)
                throw new Domain.Entities.InsufficientStockException(request.ProductId, request.WarehouseId, 0, -request.QuantityDelta);
            item = new StockItem { ProductId = request.ProductId, WarehouseId = request.WarehouseId, Quantity = 0 };
            _db.StockItems.Add(item);
        }

        if (request.QuantityDelta > 0) item.Credit(request.QuantityDelta);
        else if (request.QuantityDelta < 0) item.Debit(-request.QuantityDelta);

        _db.StockMovements.Add(new StockMovement
        {
            ProductId = request.ProductId,
            WarehouseId = request.WarehouseId,
            Type = request.QuantityDelta >= 0 ? StockMovementType.In : StockMovementType.Out,
            Quantity = request.QuantityDelta,
            Reason = request.Reason,
            CreatedBy = request.UserId
        });
        await _db.SaveChangesAsync(ct);
        return await MapAsync(item, ct);
    }

    private async Task<StockItemDto> MapAsync(StockItem item, CancellationToken ct)
    {
        var p = await _db.Products.AsNoTracking().Where(x => x.Id == item.ProductId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        var w = await _db.Warehouses.AsNoTracking().Where(x => x.Id == item.WarehouseId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        return new StockItemDto(item.Id, item.ProductId, p!, item.WarehouseId, w!, item.Quantity);
    }
}

public class TransferStockHandler : IRequestHandler<TransferStockCommand, IReadOnlyList<StockItemDto>>
{
    private readonly AppDbContext _db;
    public TransferStockHandler(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<StockItemDto>> Handle(TransferStockCommand request, CancellationToken ct)
    {
        if (request.FromWarehouseId == request.ToWarehouseId)
            throw new InvalidOperationException("Source and destination warehouses must differ.");

        var from = await _db.StockItems
            .FirstOrDefaultAsync(s => s.ProductId == request.ProductId && s.WarehouseId == request.FromWarehouseId, ct)
            ?? throw new Domain.Entities.InsufficientStockException(request.ProductId, request.FromWarehouseId, 0, request.Quantity);
        from.Debit(request.Quantity);

        var to = await _db.StockItems
            .FirstOrDefaultAsync(s => s.ProductId == request.ProductId && s.WarehouseId == request.ToWarehouseId, ct);
        if (to is null)
        {
            to = new StockItem { ProductId = request.ProductId, WarehouseId = request.ToWarehouseId, Quantity = 0 };
            _db.StockItems.Add(to);
        }
        to.Credit(request.Quantity);

        _db.StockMovements.Add(new StockMovement
        {
            ProductId = request.ProductId,
            WarehouseId = request.FromWarehouseId,
            Type = StockMovementType.TransferOut,
            Quantity = -request.Quantity,
            Reason = $"Transfer to warehouse {request.ToWarehouseId}",
            CreatedBy = request.UserId
        });
        _db.StockMovements.Add(new StockMovement
        {
            ProductId = request.ProductId,
            WarehouseId = request.ToWarehouseId,
            Type = StockMovementType.TransferIn,
            Quantity = request.Quantity,
            Reason = $"Transfer from warehouse {request.FromWarehouseId}",
            CreatedBy = request.UserId
        });

        await _db.SaveChangesAsync(ct);

        var product = await _db.Products.AsNoTracking().Where(x => x.Id == request.ProductId).Select(x => x.Name).FirstAsync(ct);
        var fromName = await _db.Warehouses.AsNoTracking().Where(x => x.Id == request.FromWarehouseId).Select(x => x.Name).FirstAsync(ct);
        var toName = await _db.Warehouses.AsNoTracking().Where(x => x.Id == request.ToWarehouseId).Select(x => x.Name).FirstAsync(ct);
        return new[]
        {
            new StockItemDto(from.Id, from.ProductId, product, from.WarehouseId, fromName, from.Quantity),
            new StockItemDto(to.Id, to.ProductId, product, to.WarehouseId, toName, to.Quantity)
        };
    }
}

public class GetStockHandler : IRequestHandler<GetStockQuery, IReadOnlyList<StockItemDto>>
{
    private readonly AppDbContext _db;
    public GetStockHandler(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<StockItemDto>> Handle(GetStockQuery request, CancellationToken ct)
    {
        IQueryable<StockItem> query = _db.StockItems.AsNoTracking()
            .Include(s => s.Product).Include(s => s.Warehouse);
        if (request.ProductId is not null) query = query.Where(s => s.ProductId == request.ProductId);
        if (request.WarehouseId is not null) query = query.Where(s => s.WarehouseId == request.WarehouseId);
        return await query
            .OrderBy(s => s.ProductId).ThenBy(s => s.WarehouseId)
            .Select(s => new StockItemDto(s.Id, s.ProductId, s.Product!.Name, s.WarehouseId, s.Warehouse!.Name, s.Quantity))
            .ToListAsync(ct);
    }
}

public class GetStockMovementsHandler : IRequestHandler<GetStockMovementsQuery, IReadOnlyList<StockMovementDto>>
{
    private readonly AppDbContext _db;
    public GetStockMovementsHandler(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<StockMovementDto>> Handle(GetStockMovementsQuery request, CancellationToken ct)
    {
        var query = _db.StockMovements.AsNoTracking();
        if (request.ProductId is not null) query = query.Where(m => m.ProductId == request.ProductId);
        return await query.OrderByDescending(m => m.CreatedAt)
            .Skip((Math.Max(1, request.Page) - 1) * Math.Clamp(request.PageSize, 1, 100))
            .Take(Math.Clamp(request.PageSize, 1, 100))
            .Select(m => new StockMovementDto(m.Id, m.ProductId, m.WarehouseId, m.Type.ToString(), m.Quantity, m.Reason, m.CreatedBy, m.CreatedAt))
            .ToListAsync(ct);
    }
}
