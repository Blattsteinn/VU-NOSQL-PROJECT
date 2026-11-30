using Chess.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chess.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthSuccessDto>> Register(RegisterRequestDto req)
        => StatusCode(201, await _authService.RegisterAsync(req));

    [HttpPost("login")]
    public async Task<ActionResult<AuthSuccessDto>> Login(LoginRequestDto req)
    {
        var (token, user) = await _authService.LoginAsync(req);

        Response.Cookies.Append(SessionStore.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            MaxAge = TimeSpan.FromDays(30)
        });

        return Ok(user);
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (Request.Cookies.TryGetValue(SessionStore.CookieName, out var token))
            await _authService.LogoutAsync(token);

        Response.Cookies.Delete(SessionStore.CookieName, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps
        });

        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<AuthSuccessDto>> Me()
        => Ok(await _authService.GetUserAsync(User.GetUserId()));
}