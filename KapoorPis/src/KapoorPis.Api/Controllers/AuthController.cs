using KapoorPis.Api.Auth;
using KapoorPis.Application.Abstractions;
using KapoorPis.Application.Auth;
using KapoorPis.Domain.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KapoorPis.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IAuthService authService,
    JwtTokenService tokenService,
    IUserContext userContext) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var user = await authService.ValidateAsync(request, ct);
        if (user is null)
            return Unauthorized(new { message = "Invalid username or password." });

        return Ok(tokenService.CreateToken(user));
    }

    [HttpGet("me")]
    [Authorize]
    public ActionResult<UserContextModel> Me() => Ok(userContext.ToModel());
}
