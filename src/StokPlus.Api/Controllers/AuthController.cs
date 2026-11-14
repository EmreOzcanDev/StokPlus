using Microsoft.AspNetCore.Mvc;
using StokPlus.Application.Auth;
using MediatR;

namespace StokPlus.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;
    public AuthController(IMediator mediator) => _mediator = mediator;

    [HttpPost("login")]
    public async Task<ActionResult<AuthResultDto>> Login([FromBody] LoginCommand cmd) =>
        await _mediator.Send(cmd);

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResultDto>> Refresh([FromBody] RefreshTokenCommand cmd) =>
        await _mediator.Send(cmd);

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me() =>
        await _mediator.Send(new GetCurrentUserQuery());

    [HttpPost("register")]
    public async Task<ActionResult<UserDto>> Register([FromBody] RegisterUserCommand cmd) =>
        await _mediator.Send(cmd);
}
