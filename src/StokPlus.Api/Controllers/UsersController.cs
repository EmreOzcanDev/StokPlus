using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StokPlus.Api.Authorization;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Enums;

namespace StokPlus.Api.Controllers;

public record UserListItem(int Id, string Username, string FullName, string Role, bool IsActive);
public record UpdateUserRoleCommand(string Role);

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.AdminOnly)]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserListItem>>> GetUsers()
    {
        var list = await _db.Users.AsNoTracking()
            .OrderBy(u => u.Username)
            .Select(u => new UserListItem(u.Id, u.Username, u.FullName, u.Role.ToString(), u.IsActive))
            .ToListAsync();
        return Ok(list);
    }

    [HttpPatch("{id:int}/role")]
    public async Task<ActionResult<UserListItem>> UpdateRole(int id, [FromBody] UpdateUserRoleCommand cmd)
    {
        var u = await _db.Users.FindAsync(id) ?? throw new KeyNotFoundException($"User {id} not found");
        if (!Enum.TryParse<UserRole>(cmd.Role, out var role))
        {
            return BadRequest(new { error = $"Invalid role '{cmd.Role}'" });
        }
        u.Role = role;
        await _db.SaveChangesAsync();
        return Ok(new UserListItem(u.Id, u.Username, u.FullName, u.Role.ToString(), u.IsActive));
    }
}
