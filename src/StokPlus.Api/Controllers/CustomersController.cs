using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StokPlus.Api.Authorization;
using StokPlus.Application.Catalog;

namespace StokPlus.Api.Controllers;

public record CustomerDto(int Id, string Name, string? Email, string? Phone);
public record CreateCustomerCommand(int Id, string Name, string? Email, string? Phone);

[ApiController]
[Route("api/customers")]
public class CustomersController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly StokPlus.Application.Abstractions.AppDbContext _db;

    public CustomersController(IMediator mediator, StokPlus.Application.Abstractions.AppDbContext db)
    {
        _mediator = mediator;
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CustomerDto>>> GetCustomers()
    {
        var list = await _db.Customers.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CustomerDto(c.Id, c.Name, c.Email, c.Phone))
            .ToListAsync();
        return Ok(list);
    }

    [HttpPost]
    [Authorize(Policy = Policies.ManagerOrAbove)]
    public async Task<ActionResult<CustomerDto>> Create([FromBody] CreateCustomerCommand cmd)
    {
        var c = new StokPlus.Domain.Entities.Customer
        {
            Name = cmd.Name,
            Email = cmd.Email,
            Phone = cmd.Phone
        };
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        return Ok(new CustomerDto(c.Id, c.Name, c.Email, c.Phone));
    }
}
