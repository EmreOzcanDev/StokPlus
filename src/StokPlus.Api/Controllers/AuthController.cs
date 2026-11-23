using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StokPlus.Api.Authorization;
using StokPlus.Application.Auth;
using MediatR;

namespace StokPlus.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;
    public AuthController(IMediator mediator) => _mediator = mediator;

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResultDto>> Login([FromBody] LoginCommand cmd) =>
        await _mediator.Send(cmd);

    // Clients arrive here with an expired access token; the handler validates the refresh token.
    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResultDto>> Refresh([FromBody] RefreshTokenCommand cmd) =>
        await _mediator.Send(cmd);

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me() =>
        // .NET 8 maps the "sub" claim to ClaimTypes.NameIdentifier.
        await _mediator.Send(new GetCurrentUserQuery(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value));

    // The caller chooses the new user's role, so only admins may register users.
    [Authorize(Policy = Policies.AdminOnly)]
    [HttpPost("register")]
    public async Task<ActionResult<UserDto>> Register([FromBody] RegisterUserCommand cmd) =>
        await _mediator.Send(cmd);
}
