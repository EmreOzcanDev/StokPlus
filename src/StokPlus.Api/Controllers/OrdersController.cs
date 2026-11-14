using MediatR;
using Microsoft.AspNetCore.Mvc;
using StokPlus.Application.Catalog;
using StokPlus.Application.Orders;
using StokPlus.Domain.Enums;

namespace StokPlus.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly IMediator _mediator;
    public OrdersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetOrders(
        [FromQuery] int? customerId, [FromQuery] OrderStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        await _mediator.Send(new GetOrdersQuery(customerId, status, page, pageSize));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDetailDto>> GetOrder(int id) =>
        await _mediator.Send(new GetOrderQuery(id));

    [HttpPost]
    public async Task<ActionResult<OrderDto>> Create([FromBody] CreateOrderCommand cmd) =>
        await _mediator.Send(cmd with { UserId = User.Identity?.Name });

    [HttpPost("{id:int}/reserve")]
    public async Task<ActionResult<OrderDto>> Reserve(int id) =>
        await _mediator.Send(new ReserveOrderCommand(id, User.Identity?.Name));

    [HttpPost("{id:int}/ship")]
    public async Task<ActionResult<OrderDto>> Ship(int id) =>
        await _mediator.Send(new ShipOrderCommand(id));

    [HttpPost("{id:int}/complete")]
    public async Task<ActionResult<OrderDto>> Complete(int id) =>
        await _mediator.Send(new CompleteOrderCommand(id));

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<OrderDto>> Cancel(int id) =>
        await _mediator.Send(new CancelOrderCommand(id, User.Identity?.Name));
}
