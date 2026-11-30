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
}