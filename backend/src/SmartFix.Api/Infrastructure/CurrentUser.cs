using System.Security.Claims;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Domain.Enums;

namespace SmartFix.Api.Infrastructure;

/// <summary>ICurrentUser backed by the validated JWT principal of the current HTTP request (or SignalR connection).</summary>
public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;
    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true && Id > 0;

    public int Id => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Principal?.FindFirstValue("sub"), out var id) ? id : 0;

    public UserRole Role => Enum.TryParse<UserRole>(Principal?.FindFirstValue(ClaimTypes.Role) ?? Principal?.FindFirstValue("role"), out var r) ? r : default;

    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email) ?? Principal?.FindFirstValue("email");

    public string Language
    {
        get
        {
            var ctx = _accessor.HttpContext;
            var header = ctx?.Request.Headers.AcceptLanguage.ToString();
            if (!string.IsNullOrEmpty(header))
            {
                var first = header.Split(',')[0].Trim().ToLowerInvariant();
                if (first.StartsWith("ar")) return "ar";
                if (first.StartsWith("en")) return "en";
            }
            var claim = Principal?.FindFirstValue("lang");
            return claim == "en" ? "en" : "ar";
        }
    }

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? CorrelationId => _accessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] as string;
}
