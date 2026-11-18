using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Filters;

/// <summary>
/// Runs the FluentValidation validator registered for each bound action argument. Failures are surfaced as the
/// standard envelope with details = { propertyName: [errorCode, ...] } so the frontend can translate them.
/// </summary>
public class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var (_, value) in context.ActionArguments)
        {
            if (value is null) continue;
            var type = value.GetType();
            if (type.IsPrimitive || type == typeof(string) || type.IsEnum) continue;
            if (context.HttpContext.RequestServices.GetService(typeof(IValidator<>).MakeGenericType(type)) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(value), context.HttpContext.RequestAborted);
            if (result.IsValid) continue;

            var errors = result.Errors
                .GroupBy(e => ToCamelCase(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => string.IsNullOrEmpty(e.ErrorCode) || e.ErrorCode.EndsWith("Validator") ? "INVALID" : e.ErrorCode).Distinct().ToArray());
            throw new ValidationFailedException(errors);
        }
        await next();
    }

    private static string ToCamelCase(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        var parts = name.Split('.');
        for (var i = 0; i < parts.Length; i++)
            if (parts[i].Length > 0) parts[i] = char.ToLowerInvariant(parts[i][0]) + parts[i][1..];
        return string.Join('.', parts);
    }
}
