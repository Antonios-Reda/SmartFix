using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Infrastructure;

/// <summary>
/// Double-submit CSRF protection for cookie-authenticated unsafe requests (POST/PUT/PATCH/DELETE under /api).
/// Requests that carry no auth cookie (login, registration, password reset) cannot act on behalf of a user and are
/// exempt; SameSite=Strict cookies provide a second, independent layer.
/// </summary>
public class CsrfMiddleware
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS", "TRACE" };
    private readonly RequestDelegate _next;
    public CsrfMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, AuthCookieService cookies)
    {
        if (!SafeMethods.Contains(context.Request.Method) && context.Request.Path.StartsWithSegments("/api"))
        {
            var hasAuthCookie = context.Request.Cookies.ContainsKey(cookies.AccessCookieName) || context.Request.Cookies.ContainsKey(cookies.RefreshCookieName);
            if (hasAuthCookie && !cookies.ValidateCsrf(context))
                throw new DomainException(ErrorCodes.CsrfValidationFailed, "CSRF token is missing or invalid.", 403);
        }
        await _next(context);
    }
}
