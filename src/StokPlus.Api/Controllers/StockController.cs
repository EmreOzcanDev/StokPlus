using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StokPlus.Api.Authorization;
using StokPlus.Application.Stock;

namespace StokPlus.Api.Controllers;

[ApiController]
[Route("api/stock")]
public class StockController : ControllerBase
{
    private readonly IMediator _mediator;
    public StockController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StockItemDto>>> GetStock([FromQuery] int? productId, [FromQuery] int? warehouseId) =>
        Ok(await _mediator.Send(new GetStockQuery(productId, warehouseId)));

    [HttpGet("movements")]
    public async Task<ActionResult<IReadOnlyList<StockMovementDto>>> GetMovements([FromQuery] int? productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Ok(await _mediator.Send(new GetStockMovementsQuery(productId, page, pageSize)));

    [HttpPost("adjust")]
    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<StockItemDto>> Adjust([FromBody] AdjustStockCommand cmd) =>
        await _mediator.Send(cmd with { UserId = User.Identity?.Name });

    [HttpPost("transfer")]
    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<IReadOnlyList<StockItemDto>>> Transfer([FromBody] TransferStockCommand cmd) =>
        Ok(await _mediator.Send(cmd with { UserId = User.Identity?.Name }));
}
