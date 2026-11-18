using SmartFix.Domain.Services;

namespace SmartFix.Application.Common.Models;

/// <summary>
/// Africa/Cairo conversions that work on Linux (IANA ids) and Windows (falls back to the Windows id, then to the
/// ICU-backed conversion). Everything is stored as UTC; this helper is used only to apply wall-clock business rules.
/// </summary>
public static class CairoTime
{
    private static readonly Lazy<TimeZoneInfo> Zone = new(Resolve);

    public static TimeZoneInfo TimeZone => Zone.Value;

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : utc, DateTimeKind.Utc), TimeZone);

    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeZone);

    public static DateTime NowLocal() => ToLocal(DateTime.UtcNow);

    /// <summary>Validates a UTC appointment against the Cairo schedule rules.</summary>
    public static void EnsureValidAppointmentUtc(DateTime requestedUtc, DateTime? nowUtc = null) =>
        SchedulingRules.EnsureValidAppointment(ToLocal(requestedUtc), ToLocal(nowUtc ?? DateTime.UtcNow));

    private static TimeZoneInfo Resolve()
    {
        foreach (var id in new[] { SchedulingRules.TimeZoneId, "Egypt Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(SchedulingRules.TimeZoneId, out var windowsId))
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(windowsId); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        // Last resort (container without tzdata): Egypt standard offset without DST. Logged by the health endpoint.
        return TimeZoneInfo.CreateCustomTimeZone("Africa/Cairo-fallback", TimeSpan.FromHours(2), "Africa/Cairo (fallback)", "Africa/Cairo (fallback)");
    }

    public static bool IsFallback => TimeZone.Id.EndsWith("-fallback", StringComparison.Ordinal);
}
