namespace SmartFix.Api.Infrastructure;

/// <summary>
/// OWASP secure headers for API responses and for the SPA when it is served by the API (production container).
/// The CSP allows OpenStreetMap tile servers for Leaflet and nothing else beyond 'self'.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _csp;
    private readonly string _cspHttps;

    public SecurityHeadersMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        var extraConnect = configuration["Security:CspExtraConnectSrc"] ?? string.Empty;
        _csp = string.Join("; ",
            "default-src 'self'",
            "base-uri 'self'",
            "frame-ancestors 'none'",
            "form-action 'self'",
            "object-src 'none'",
            "img-src 'self' data: blob: https://*.tile.openstreetmap.org https://tile.openstreetmap.org https://unpkg.com",
            "style-src 'self' 'unsafe-inline'", // Emotion (MUI) injects runtime <style> tags; nonce support is not available for runtime CSS-in-JS.
            "font-src 'self' data:",
            "script-src 'self'",
            $"connect-src 'self' ws: wss: {extraConnect}".TrimEnd(),
            "worker-src 'self' blob:",
            "manifest-src 'self'");
        // Only ask browsers to upgrade sub-resources when the page itself was delivered over HTTPS;
        // on a plain-HTTP LAN/dev deployment the directive would break every same-origin request.
        _cspHttps = _csp + "; upgrade-insecure-requests";
    }

    public Task InvokeAsync(HttpContext context)
    {
        // Applied in OnStarting so the headers survive Response.Clear() performed by the exception handler.
        context.Response.OnStarting(static state =>
        {
            var (ctx, csp) = ((HttpContext, (string Plain, string Https)))state;
            var headers = ctx.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "geolocation=(self), camera=(), microphone=(), payment=(), usb=(), interest-cohort=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            headers["X-Permitted-Cross-Domain-Policies"] = "none";
            if (ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/api/files"))
                headers["Cache-Control"] = "no-store";
            if (!ctx.Request.Path.StartsWithSegments("/swagger"))
                headers["Content-Security-Policy"] = ctx.Request.IsHttps ? csp.Https : csp.Plain;
            if (ctx.Request.IsHttps)
                headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
            return Task.CompletedTask;
        }, (context, (_csp, _cspHttps)));
        return _next(context);
    }
}
