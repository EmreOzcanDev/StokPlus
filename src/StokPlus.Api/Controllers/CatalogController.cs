using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StokPlus.Api.Authorization;
using StokPlus.Application.Catalog;

namespace StokPlus.Api.Controllers;

[ApiController]
[Route("api")]
public class CatalogController : ControllerBase
{
    private readonly IMediator _mediator;
    public CatalogController(IMediator mediator) => _mediator = mediator;

    // Categories
    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetCategories() =>
        Ok(await _mediator.Send(new GetCategoriesQuery()));

    [HttpPost("categories")]

    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<CategoryDto>> CreateCategory([FromBody] CreateCategoryCommand cmd) =>
        await _mediator.Send(cmd);

    // Suppliers
    [HttpGet("suppliers")]
    public async Task<ActionResult<IReadOnlyList<SupplierDto>>> GetSuppliers() =>
        Ok(await _mediator.Send(new GetSuppliersQuery()));

    [HttpPost("suppliers")]

    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<SupplierDto>> CreateSupplier([FromBody] CreateSupplierCommand cmd) =>
        await _mediator.Send(cmd);

    // Warehouses
    [HttpGet("warehouses")]
    public async Task<ActionResult<IReadOnlyList<WarehouseDto>>> GetWarehouses() =>
        Ok(await _mediator.Send(new GetWarehousesQuery()));

    [HttpPost("warehouses")]

    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<WarehouseDto>> CreateWarehouse([FromBody] CreateWarehouseCommand cmd) =>
        await _mediator.Send(cmd);

    // Products
    [HttpGet("products")]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetProducts([FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        await _mediator.Send(new GetProductsQuery(page, pageSize));

    [HttpPost("products")]

    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<ProductDto>> CreateProduct([FromBody] CreateProductCommand cmd) =>
        await _mediator.Send(cmd);

    [HttpPut("products/{id:int}")]

    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<ProductDto>> UpdateProduct(int id, [FromBody] UpdateProductCommand cmd) =>
        await _mediator.Send(cmd with { Id = id });
}
