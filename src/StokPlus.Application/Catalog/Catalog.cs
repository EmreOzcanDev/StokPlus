using MediatR;
using Microsoft.EntityFrameworkCore;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;

namespace StokPlus.Application.Catalog;

// ---------- Categories ----------
public record CreateCategoryCommand(string Name, string? Description) : IRequest<CategoryDto>;
public record GetCategoriesQuery() : IRequest<IReadOnlyList<CategoryDto>>;
public record CategoryDto(int Id, string Name, string? Description);

public class CreateCategoryHandler : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    private readonly AppDbContext _db;
    public CreateCategoryHandler(AppDbContext db) => _db = db;

    public async Task<CategoryDto> Handle(CreateCategoryCommand request, CancellationToken ct)
    {
        if (await _db.Categories.AnyAsync(c => c.Name == request.Name, ct))
            throw new InvalidOperationException($"Category '{request.Name}' already exists.");
        var c = new Category { Name = request.Name, Description = request.Description };
        _db.Categories.Add(c);
        await _db.SaveChangesAsync(ct);
        return new CategoryDto(c.Id, c.Name, c.Description);
    }
}

public class GetCategoriesHandler : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    private readonly AppDbContext _db;
    public GetCategoriesHandler(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken ct)
    {
        return await _db.Categories.OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description))
            .ToListAsync(ct);
    }
}

// ---------- Suppliers ----------
public record CreateSupplierCommand(string Name, string? Email, string? Phone, string? Address)
    : IRequest<SupplierDto>;
public record GetSuppliersQuery() : IRequest<IReadOnlyList<SupplierDto>>;
public record SupplierDto(int Id, string Name, string? ContactEmail, string? Phone);

public class CreateSupplierHandler : IRequestHandler<CreateSupplierCommand, SupplierDto>
{
    private readonly AppDbContext _db;
    public CreateSupplierHandler(AppDbContext db) => _db = db;

    public async Task<SupplierDto> Handle(CreateSupplierCommand request, CancellationToken ct)
    {
        var s = new Supplier
        {
            Name = request.Name,
            ContactEmail = request.Email,
            Phone = request.Phone,
            Address = request.Address
        };
        _db.Suppliers.Add(s);
        await _db.SaveChangesAsync(ct);
        return new SupplierDto(s.Id, s.Name, s.ContactEmail, s.Phone);
    }
}

public class GetSuppliersHandler : IRequestHandler<GetSuppliersQuery, IReadOnlyList<SupplierDto>>
{
    private readonly AppDbContext _db;
    public GetSuppliersHandler(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<SupplierDto>> Handle(GetSuppliersQuery request, CancellationToken ct)
    {
        return await _db.Suppliers.OrderBy(s => s.Name)
            .Select(s => new SupplierDto(s.Id, s.Name, s.ContactEmail, s.Phone))
            .ToListAsync(ct);
    }
}

// ---------- Warehouses ----------
public record CreateWarehouseCommand(string Name, string? Address) : IRequest<WarehouseDto>;
public record GetWarehousesQuery() : IRequest<IReadOnlyList<WarehouseDto>>;
public record WarehouseDto(int Id, string Name, string? Address);

public class CreateWarehouseHandler : IRequestHandler<CreateWarehouseCommand, WarehouseDto>
{
    private readonly AppDbContext _db;
    public CreateWarehouseHandler(AppDbContext db) => _db = db;

    public async Task<WarehouseDto> Handle(CreateWarehouseCommand request, CancellationToken ct)
    {
        var w = new Warehouse { Name = request.Name, Address = request.Address };
        _db.Warehouses.Add(w);
        await _db.SaveChangesAsync(ct);
        return new WarehouseDto(w.Id, w.Name, w.Address);
    }
}

public class GetWarehousesHandler : IRequestHandler<GetWarehousesQuery, IReadOnlyList<WarehouseDto>>
{
    private readonly AppDbContext _db;
    public GetWarehousesHandler(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<WarehouseDto>> Handle(GetWarehousesQuery request, CancellationToken ct)
    {
        return await _db.Warehouses.OrderBy(w => w.Name)
            .Select(w => new WarehouseDto(w.Id, w.Name, w.Address))
            .ToListAsync(ct);
    }
}

// ---------- Products ----------
public record CreateProductCommand(string Name, string Sku, string? Description, decimal UnitPrice, int CategoryId, int? SupplierId)
    : IRequest<ProductDto>;

public record UpdateProductCommand(int Id, string? Name, string? Description, decimal? UnitPrice, bool? IsActive)
    : IRequest<ProductDto>;

public record GetProductsQuery(int Page, int PageSize) : IRequest<PagedResult<ProductDto>>;

public record ProductDto(int Id, string Name, string Sku, string? Description, decimal UnitPrice, int CategoryId, string? CategoryName, bool IsActive);

public class PagedResult<T>
{
    public PagedResult(IReadOnlyList<T> items, int page, int pageSize, int total)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        Total = total;
    }
    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int Total { get; }
}

public class CreateProductHandler : IRequestHandler<CreateProductCommand, ProductDto>
{
    private readonly AppDbContext _db;
    public CreateProductHandler(AppDbContext db) => _db = db;

    public async Task<ProductDto> Handle(CreateProductCommand request, CancellationToken ct)
    {
        if (await _db.Products.AnyAsync(p => p.Sku == request.Sku, ct))
            throw new InvalidOperationException($"SKU '{request.Sku}' already exists.");
        if (!await _db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct))
            throw new InvalidOperationException($"Category {request.CategoryId} not found.");

        var p = new Product
        {
            Name = request.Name,
            Sku = request.Sku,
            Description = request.Description,
            UnitPrice = request.UnitPrice,
            CategoryId = request.CategoryId,
            SupplierId = request.SupplierId
        };
        _db.Products.Add(p);
        await _db.SaveChangesAsync(ct);
        var category = await _db.Categories.AsNoTracking().Where(c => c.Id == p.CategoryId).Select(c => c.Name).FirstOrDefaultAsync(ct);
        return Map(p, category);
    }

    internal static ProductDto Map(Product p, string? category) =>
        new(p.Id, p.Name, p.Sku, p.Description, p.UnitPrice, p.CategoryId, category, p.IsActive);
}

public class UpdateProductHandler : IRequestHandler<UpdateProductCommand, ProductDto>
{
    private readonly AppDbContext _db;
    public UpdateProductHandler(AppDbContext db) => _db = db;

    public async Task<ProductDto> Handle(UpdateProductCommand request, CancellationToken ct)
    {
        var p = await _db.Products.FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new KeyNotFoundException($"Product {request.Id} not found.");
        if (request.Name is not null) p.Name = request.Name;
        if (request.Description is not null) p.Description = request.Description;
        if (request.UnitPrice is not null) p.UnitPrice = request.UnitPrice.Value;
        if (request.IsActive is not null) p.IsActive = request.IsActive.Value;
        await _db.SaveChangesAsync(ct);
        var category = await _db.Categories.Where(c => c.Id == p.CategoryId).Select(c => c.Name).FirstOrDefaultAsync(ct);
        return CreateProductHandler.Map(p, category);
    }
}

public class GetProductsHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    private readonly AppDbContext _db;
    public GetProductsHandler(AppDbContext db) => _db = db;

    public async Task<PagedResult<ProductDto>> Handle(GetProductsQuery request, CancellationToken ct)
    {
        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 100);
        var query = _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .OrderBy(p => p.Name);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * size).Take(size)
            .Select(p => new ProductDto(p.Id, p.Name, p.Sku, p.Description, p.UnitPrice, p.CategoryId, p.Category.Name, p.IsActive))
            .ToListAsync(ct);
        return new PagedResult<ProductDto>(items, page, size, total);
    }
}
