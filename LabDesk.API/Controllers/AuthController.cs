using LabDesk.API.Contracts;
using LabDesk.Application.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController(
    RegisterCommandHandler registerHandler,
    LoginCommandHandler loginHandler,
    RefreshCommandHandler refreshHandler,
    LogoutCommandHandler logoutHandler) : ControllerBase
{
    private const string InvalidCredentialsMessage = "Email hoặc mật khẩu không đúng.";

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await registerHandler.HandleAsync(
            new RegisterCommand(request.Email, request.Password, request.FullName), cancellationToken).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, new { user.Id, user.Email, user.Role });
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthTokenPair), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var tokens = await loginHandler.HandleAsync(new LoginCommand(request.Email, request.Password), cancellationToken)
            .ConfigureAwait(false);
        return tokens is null
            ? Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = InvalidCredentialsMessage })
            : Ok(tokens);
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(AuthTokenPair), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        var tokens = await refreshHandler.HandleAsync(new RefreshCommand(request.RefreshToken), cancellationToken)
            .ConfigureAwait(false);
        return tokens is null
            ? Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = InvalidCredentialsMessage })
            : Ok(tokens);
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request, CancellationToken cancellationToken)
    {
        await logoutHandler.HandleAsync(new LogoutCommand(request?.RefreshToken), cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}
