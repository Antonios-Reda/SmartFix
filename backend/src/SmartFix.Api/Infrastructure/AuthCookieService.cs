using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Options;
using SmartFix.Application.DTOs;

namespace SmartFix.Api.Infrastructure;

/// <summary>
/// Writes/clears the HttpOnly auth cookies and the readable CSRF cookie.
///   sf_access  — JWT access token, HttpOnly, SameSite=Strict, Path=/            (15 min)
///   sf_refresh — opaque refresh token, HttpOnly, SameSite=Strict, Path=/api/auth (7 days)
///   XSRF-TOKEN — HMAC-signed CSRF token readable by JavaScript, echoed back in X-CSRF-Token.
/// Secure flag is set when the request is HTTPS or Security:ForceSecureCookies is true.
/// </summary>
public class AuthCookieService
{
    private readonly SecurityOptions _security;
    private readonly JwtOptions _jwt;
    private readonly byte[] _csrfKey;

    public AuthCookieService(IOptions<SecurityOptions> security, IOptions<JwtOptions> jwt)
    {
        _security = security.Value;
        _jwt = jwt.Value;
        _csrfKey = SHA256.HashData(Encoding.UTF8.GetBytes("csrf:" + _jwt.SigningKey));
    }

    public string AccessCookieName => _security.AccessCookieName;
    public string RefreshCookieName => _security.RefreshCookieName;
    public string CsrfCookieName => _security.CsrfCookieName;
    public string CsrfHeaderName => _security.CsrfHeaderName;

    public void WriteSession(HttpContext ctx, AuthSession session)
    {
        var secure = IsSecure(ctx);
        ctx.Response.Cookies.Append(AccessCookieName, session.AccessToken, new CookieOptions
        {
            HttpOnly = true, Secure = secure, SameSite = SameSiteMode.Strict, Path = "/", Expires = session.AccessTokenExpiresAt, IsEssential = true
        });
        ctx.Response.Cookies.Append(RefreshCookieName, session.RefreshToken, new CookieOptions
        {
            HttpOnly = true, Secure = secure, SameSite = SameSiteMode.Strict, Path = "/api/auth", Expires = session.RefreshTokenExpiresAt, IsEssential = true
        });
        IssueCsrfToken(ctx);
    }

    public void Clear(HttpContext ctx)
    {
        var secure = IsSecure(ctx);
        ctx.Response.Cookies.Delete(AccessCookieName, new CookieOptions { Path = "/", Secure = secure, SameSite = SameSiteMode.Strict, HttpOnly = true });
        ctx.Response.Cookies.Delete(RefreshCookieName, new CookieOptions { Path = "/api/auth", Secure = secure, SameSite = SameSiteMode.Strict, HttpOnly = true });
        ctx.Response.Cookies.Delete(CsrfCookieName, new CookieOptions { Path = "/", Secure = secure, SameSite = SameSiteMode.Strict });
    }

    public string IssueCsrfToken(HttpContext ctx)
    {
        var random = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var token = random + "." + Sign(random);
        ctx.Response.Cookies.Append(CsrfCookieName, token, new CookieOptions
        {
            HttpOnly = false, Secure = IsSecure(ctx), SameSite = SameSiteMode.Strict, Path = "/", Expires = DateTimeOffset.UtcNow.AddDays(_jwt.RefreshTokenDays), IsEssential = true
        });
        return token;
    }

    public bool ValidateCsrf(HttpContext ctx)
    {
        var cookie = ctx.Request.Cookies[CsrfCookieName];
        var header = ctx.Request.Headers[CsrfHeaderName].ToString();
        if (string.IsNullOrEmpty(cookie) || string.IsNullOrEmpty(header)) return false;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(cookie), Encoding.UTF8.GetBytes(header))) return false;
        var parts = cookie.Split('.');
        if (parts.Length != 2) return false;
        var expected = Sign(parts[0]);
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(parts[1]));
    }

    public string? ReadRefreshToken(HttpContext ctx) => ctx.Request.Cookies[RefreshCookieName];

    private string Sign(string value) => Convert.ToHexString(HMACSHA256.HashData(_csrfKey, Encoding.UTF8.GetBytes(value)));

    private bool IsSecure(HttpContext ctx) => ctx.Request.IsHttps || _security.ForceSecureCookies;
}
