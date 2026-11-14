using MediatR;
using Microsoft.AspNetCore.Mvc;
using StokPlus.Application.Reports;

namespace StokPlus.Api.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ReportsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("sales")]
    public async Task<ActionResult<SalesReportDto>> Sales(
        [FromQuery] DateTime from, [FromQuery] DateTime to) =>
        await _mediator.Send(new SalesReportQuery(from, to));

    [HttpGet("sales/optimized")]
    public async Task<ActionResult<SalesReportDto>> SalesOptimized(
        [FromQuery] DateTime from, [FromQuery] DateTime to) =>
        await _mediator.Send(new OptimizedSalesReportQuery(from, to));
}
