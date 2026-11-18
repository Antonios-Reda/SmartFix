using SmartFix.Application.Common.Interfaces;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Infrastructure;

/// <summary>
/// Runs after authentication for every request: blocked or soft-deleted accounts are rejected even if their JWT is
/// still valid. Also used by the SignalR hubs through <see cref="IAccountStatusChecker"/>.
/// </summary>
public class AccountStatusMiddleware
{
    private readonly RequestDelegate _next;
    public AccountStatusMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, ICurrentUser user, AuthCookieService cookies)
    {
        if (user.IsAuthenticated)
        {
            // Resolved lazily so anonymous requests never touch the database.
            var checker = context.RequestServices.GetRequiredService<IAccountStatusChecker>();
            var rejection = await checker.GetRejectionCodeAsync(user.Role, user.Id, context.RequestAborted);
            if (rejection is not null)
            {
                cookies.Clear(context);
                var status = rejection == ErrorCodes.AccountBlocked ? 403 : 401;
                throw new DomainException(rejection, rejection == ErrorCodes.AccountBlocked ? "This account has been blocked." : "This account is no longer available.", status);
            }
        }
        await _next(context);
    }
}
