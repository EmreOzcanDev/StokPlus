using MediatR;
using Microsoft.EntityFrameworkCore;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;

namespace StokPlus.Application.Orders;

public record CreateOrderCommand(int CustomerId, List<OrderItemInput> Items, string? UserId) : IRequest<OrderDto>;
public record OrderItemInput(int ProductId, int Quantity);

public record ReserveOrderCommand(int OrderId, string? UserId) : IRequest<OrderDto>;
public record ShipOrderCommand(int OrderId) : IRequest<OrderDto>;
public record CompleteOrderCommand(int OrderId) : IRequest<OrderDto>;
public record CancelOrderCommand(int OrderId, string? UserId) : IRequest<OrderDto>;

public record GetOrdersQuery(int? CustomerId, OrderStatus? Status, int Page, int PageSize) : IRequest<Catalog.PagedResult<OrderDto>>;
public record GetOrderQuery(int OrderId) : IRequest<OrderDetailDto>;

public record OrderDto(int Id, int CustomerId, string CustomerName, OrderStatus Status, DateTime OrderDate, decimal TotalAmount);
public record OrderDetailDto(int Id, int CustomerId, string CustomerName, OrderStatus Status, DateTime OrderDate, DateTime? ShippedAt, decimal TotalAmount, List<OrderItemDetailDto> Items);
public record OrderItemDetailDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal);

public class OrderDtoMapper
{
    public static OrderDto Map(Order o, string customerName) =>
        new(o.Id, o.CustomerId, customerName, o.Status, o.OrderDate, o.TotalAmount);
}

public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, OrderDto>
{
    private readonly AppDbContext _db;
    public CreateOrderHandler(AppDbContext db) => _db = db;

    public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        var customer = await _db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId, ct)
            ?? throw new KeyNotFoundException($"Customer {request.CustomerId} not found.");

        var order = new Order { CustomerId = customer.Id };
        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToListAsync(ct);
        foreach (var input in request.Items)
        {
            var product = products.FirstOrDefault(p => p.Id == input.ProductId)
                ?? throw new KeyNotFoundException($"Product {input.ProductId} not found.");
            order.AddItem(product, input.Quantity);
        }
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(ct);
        return OrderDtoMapper.Map(order, customer.Name);
    }
}

public class ReserveOrderHandler : IRequestHandler<ReserveOrderCommand, OrderDto>
{
    private readonly AppDbContext _db;
    public ReserveOrderHandler(AppDbContext db) => _db = db;

    public async Task<OrderDto> Handle(ReserveOrderCommand request, CancellationToken ct)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, ct)
            ?? throw new KeyNotFoundException($"Order {request.OrderId} not found.");
        var customer = await _db.Customers.AsNoTracking().FirstAsync(c => c.Id == order.CustomerId, ct);

        // Reserve from the warehouse holding the most stock per product.
        var items = order.Items.ToList();
        var stockRows = await _db.StockItems
            .Where(s => items.Select(i => i.ProductId).Distinct().Contains(s.ProductId))
            .ToListAsync(ct);

        foreach (var item in items)
        {
            var candidates = stockRows
                .Where(s => s.ProductId == item.ProductId)
                .OrderByDescending(s => s.Quantity)
                .ToList();
            var found = false;
            foreach (var candidate in candidates)
            {
                if (candidate.Quantity >= item.Quantity)
                {
                    candidate.Debit(item.Quantity);
                    _db.StockMovements.Add(new StockMovement
                    {
                        ProductId = item.ProductId,
                        WarehouseId = candidate.WarehouseId,
                        Type = StockMovementType.Reserve,
                        Quantity = -item.Quantity,
                        Reason = $"Reserved for order {order.Id}",
                        ReferenceId = order.Id,
                        CreatedBy = request.UserId
                    });
                    found = true;
                    break;
                }
            }
            if (!found)
                throw new InsufficientStockException(item.ProductId, -1, 0, item.Quantity);
        }

        order.Reserve();
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException($"Order {order.Id} was modified concurrently; retry the reservation.");
        }
        return OrderDtoMapper.Map(order, customer.Name);
    }
}

public class ShipOrderHandler : IRequestHandler<ShipOrderCommand, OrderDto>
{
    private readonly AppDbContext _db;
    public ShipOrderHandler(AppDbContext db) => _db = db;

    public async Task<OrderDto> Handle(ShipOrderCommand request, CancellationToken ct) =>
        await OrderHandlerExtensions.ApplyAsync(_db, request.OrderId, o => o.Ship(), ct);
}

public class CompleteOrderHandler : IRequestHandler<CompleteOrderCommand, OrderDto>
{
    private readonly AppDbContext _db;
    public CompleteOrderHandler(AppDbContext db) => _db = db;

    public async Task<OrderDto> Handle(CompleteOrderCommand request, CancellationToken ct) =>
        await OrderHandlerExtensions.ApplyAsync(_db, request.OrderId, o => o.Complete(), ct);
}

public class CancelOrderHandler : IRequestHandler<CancelOrderCommand, OrderDto>
{
    private readonly AppDbContext _db;
    public CancelOrderHandler(AppDbContext db) => _db = db;

    public async Task<OrderDto> Handle(CancelOrderCommand request, CancellationToken ct)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, ct)
            ?? throw new KeyNotFoundException($"Order {request.OrderId} not found.");
        var customer = await _db.Customers.AsNoTracking().FirstAsync(c => c.Id == order.CustomerId, ct);

        var wasPending = order.Status == OrderStatus.Pending;
        order.Cancel();
        // A Pending order was never reserved (stock is decremented on
        // Reserve/Ship), so cancelling one must NOT credit stock back —
        // doing so would double-count.
        if (!wasPending && order.Status == OrderStatus.Cancelled)
        {
            // Release reserved stock back.
            foreach (var item in order.Items)
            {
                var stock = await _db.StockItems
                    .Where(s => s.ProductId == item.ProductId)
                    .OrderByDescending(s => s.Quantity)
                    .FirstOrDefaultAsync(ct);
                if (stock is not null)
                {
                    stock.Credit(item.Quantity);
                    _db.StockMovements.Add(new StockMovement
                    {
                        ProductId = item.ProductId,
                        WarehouseId = stock.WarehouseId,
                        Type = StockMovementType.Release,
                        Quantity = item.Quantity,
                        Reason = $"Released by cancellation of order {order.Id}",
                        ReferenceId = order.Id,
                        CreatedBy = request.UserId
                    });
                }
            }
        }
        await _db.SaveChangesAsync(ct);
        return OrderDtoMapper.Map(order, customer.Name);
    }
}

public class GetOrdersHandler : IRequestHandler<GetOrdersQuery, Catalog.PagedResult<OrderDto>>
{
    private readonly AppDbContext _db;
    public GetOrdersHandler(AppDbContext db) => _db = db;

    public async Task<Catalog.PagedResult<OrderDto>> Handle(GetOrdersQuery request, CancellationToken ct)
    {
        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 100);
        IQueryable<Order> query = _db.Orders.AsNoTracking().Include(o => o.Customer);
        if (request.CustomerId is not null) query = query.Where(o => o.CustomerId == request.CustomerId);
        if (request.Status is not null) query = query.Where(o => o.Status == request.Status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(o => o.OrderDate)
            .Skip((page - 1) * size).Take(size)
            .Select(o => new OrderDto(o.Id, o.CustomerId, o.Customer!.Name, o.Status, o.OrderDate, o.TotalAmount))
            .ToListAsync(ct);
        return new Catalog.PagedResult<OrderDto>(items, page, size, total);
    }
}

public class GetOrderHandler : IRequestHandler<GetOrderQuery, OrderDetailDto>
{
    private readonly AppDbContext _db;
    public GetOrderHandler(AppDbContext db) => _db = db;

    public async Task<OrderDetailDto> Handle(GetOrderQuery request, CancellationToken ct)
    {
        var order = await _db.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, ct)
            ?? throw new KeyNotFoundException($"Order {request.OrderId} not found.");
        return new OrderDetailDto(
            order.Id, order.CustomerId, order.Customer!.Name, order.Status, order.OrderDate, order.ShippedAt,
            order.TotalAmount,
            order.Items.Select(i => new OrderItemDetailDto(i.ProductId, i.Product!.Name, i.Quantity, i.UnitPrice, i.LineTotal)).ToList());
    }
}

public static class OrderHandlerExtensions
{
    /// <summary>Shared load → mutate → save flow with concurrency mapping.</summary>
    public static async Task<OrderDto> ApplyAsync(
        this AppDbContext db, int orderId, Action<Order> mutate, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new KeyNotFoundException($"Order {orderId} not found.");
        var customer = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == order.CustomerId, ct);
        mutate(order);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException($"Order {order.Id} was modified concurrently; retry the operation.");
        }
        return OrderDtoMapper.Map(order, customer.Name);
    }
}
