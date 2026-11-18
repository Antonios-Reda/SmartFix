using SmartFix.Domain.Exceptions;

namespace SmartFix.Domain.Services;

/// <summary>
/// Booking schedule rules, evaluated in the platform's local time zone (Africa/Cairo) and stored as UTC.
/// Pure functions: callers convert UTC instants to Cairo wall-clock time first (see CairoTime in the application layer).
///
/// Rules (engineering decision, documented in the README):
///   - slot step 15 minutes (the same granularity as technician availability windows);
///   - service day 08:00–23:00 (last slot starts 22:45);
///   - no appointment in the past: same-day slots earlier than the current Cairo time are rejected;
///   - horizon 90 days; no minimum lead time beyond "not in the past".
/// </summary>
public static class SchedulingRules
{
    public const string TimeZoneId = "Africa/Cairo";
    public const int SlotMinutes = 15;
    public static readonly TimeSpan DayStart = TimeSpan.FromHours(8);
    public static readonly TimeSpan DayEnd = TimeSpan.FromHours(23);
    public const int HorizonDays = 90;

    public static bool IsAlignedToSlot(DateTime local) => local.Second == 0 && local.Millisecond == 0 && local.Minute % SlotMinutes == 0;

    public static bool IsWithinServiceDay(DateTime local) => local.TimeOfDay >= DayStart && local.TimeOfDay + TimeSpan.FromMinutes(SlotMinutes) <= DayEnd;

    /// <summary>Earliest selectable slot at or after <paramref name="nowLocal"/>, rolled to the next service day when needed.</summary>
    public static DateTime NextAvailableSlot(DateTime nowLocal)
    {
        var minutes = (int)Math.Ceiling(nowLocal.TimeOfDay.TotalMinutes / SlotMinutes) * SlotMinutes;
        var candidate = nowLocal.Date.AddMinutes(minutes);
        if (candidate.TimeOfDay < DayStart) candidate = candidate.Date + DayStart;
        if (!IsWithinServiceDay(candidate)) candidate = candidate.Date.AddDays(1) + DayStart;
        return candidate;
    }

    /// <summary>
    /// Validates a requested appointment (both arguments in Cairo wall-clock time). Throws INVALID_SCHEDULE with a
    /// stable <c>reason</c> in the details: PAST, OUTSIDE_HOURS, NOT_ALIGNED or TOO_FAR.
    /// </summary>
    public static void EnsureValidAppointment(DateTime requestedLocal, DateTime nowLocal)
    {
        var truncated = new DateTime(requestedLocal.Year, requestedLocal.Month, requestedLocal.Day, requestedLocal.Hour, requestedLocal.Minute, 0, requestedLocal.Kind);
        if (!IsAlignedToSlot(truncated))
            throw Invalid("NOT_ALIGNED", $"Appointments start every {SlotMinutes} minutes.", requestedLocal, nowLocal);
        if (!IsWithinServiceDay(truncated))
            throw Invalid("OUTSIDE_HOURS", $"Appointments are available between {DayStart:hh\\:mm} and {DayEnd:hh\\:mm} (Cairo time).", requestedLocal, nowLocal);
        if (truncated < nowLocal)
            throw Invalid("PAST", "The selected date and time has already passed (Cairo time).", requestedLocal, nowLocal);
        if (truncated > nowLocal.AddDays(HorizonDays))
            throw Invalid("TOO_FAR", $"Appointments can be booked up to {HorizonDays} days ahead.", requestedLocal, nowLocal);
    }

    private static BusinessRuleException Invalid(string reason, string message, DateTime requestedLocal, DateTime nowLocal) =>
        new(ErrorCodes.InvalidSchedule, message, new { reason, requestedLocal = requestedLocal.ToString("yyyy-MM-dd'T'HH:mm"), nowLocal = nowLocal.ToString("yyyy-MM-dd'T'HH:mm"), nextAvailable = NextAvailableSlot(nowLocal).ToString("yyyy-MM-dd'T'HH:mm") });
}
