using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Api.Infrastructure;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;

namespace SmartFix.Api.Controllers;

[Route("api/auth")]
public class AuthController : ApiControllerBase
{
    private readonly AuthService _auth;
    private readonly AuthCookieService _cookies;

    public AuthController(AuthService auth, AuthCookieService cookies)
    {
        _auth = auth;
        _cookies = cookies;
    }

    /// <summary>Issues (or refreshes) the readable CSRF cookie. Safe to call anonymously.</summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf()
    {
        var token = _cookies.IssueCsrfToken(HttpContext);
        return Ok(new { token, headerName = _cookies.CsrfHeaderName });
    }

    [HttpPost("register/customer")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthUserDto>> RegisterCustomer([FromBody] RegisterCustomerRequest request, CancellationToken ct)
    {
        var session = await _auth.RegisterCustomerAsync(request, ct);
        _cookies.WriteSession(HttpContext, session);
        return StatusCode(201, session.User);
    }

    [HttpPost("register/technician")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthUserDto>> RegisterTechnician([FromBody] RegisterTechnicianRequest request, CancellationToken ct)
    {
        var session = await _auth.RegisterTechnicianAsync(request, ct);
        _cookies.WriteSession(HttpContext, session);
        return StatusCode(201, session.User);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthUserDto>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var session = await _auth.LoginAsync(request, ct);
        _cookies.WriteSession(HttpContext, session);
        return Ok(session.User);
    }

    /// <summary>Rotates the refresh token (reuse of a rotated token revokes the whole family).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthUserDto>> Refresh(CancellationToken ct)
    {
        try
        {
            var session = await _auth.RefreshAsync(_cookies.ReadRefreshToken(HttpContext), ct);
            _cookies.WriteSession(HttpContext, session);
            return Ok(session.User);
        }
        catch
        {
            _cookies.Clear(HttpContext);
            throw;
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _auth.LogoutAsync(_cookies.ReadRefreshToken(HttpContext), ct);
        _cookies.Clear(HttpContext);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken ct) => Ok(await _auth.GetCurrentUserAsync(ct));

    /// <summary>Always returns 202 to avoid account enumeration. In Development the token is returned for manual testing.</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        var issued = await _auth.ForgotPasswordAsync(request, ct);
        return Accepted(new { message = "If the email exists, reset instructions have been sent.", developmentToken = issued.TokenForDevelopmentOnly });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        await _auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        await _auth.ChangePasswordAsync(request, ct);
        _cookies.Clear(HttpContext); // all sessions were revoked; the client must sign in again
        return NoContent();
    }
}
