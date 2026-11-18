using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Domain.Services;

/// <summary>
/// Centralized booking workflow. Every status change in the application MUST go through this class.
/// REQUESTED → ACCEPTED → ON_THE_WAY → ARRIVED → IN_PROGRESS → COMPLETED → CLOSED (admin only)
/// REQUESTED → DECLINED (technician) / CANCELLED (customer); ACCEPTED → CANCELLED (customer).
/// </summary>
public static class BookingStateMachine
{
    private static readonly IReadOnlyDictionary<BookingStatus, (BookingStatus Target, UserRole Actor)[]> Transitions =
        new Dictionary<BookingStatus, (BookingStatus, UserRole)[]>
        {
            [BookingStatus.REQUESTED] = new[]
            {
                (BookingStatus.ACCEPTED, UserRole.Technician),
                (BookingStatus.DECLINED, UserRole.Technician),
                (BookingStatus.CANCELLED, UserRole.Customer)
            },
            [BookingStatus.ACCEPTED] = new[]
            {
                (BookingStatus.ON_THE_WAY, UserRole.Technician),
                (BookingStatus.CANCELLED, UserRole.Customer)
            },
            [BookingStatus.ON_THE_WAY] = new[] { (BookingStatus.ARRIVED, UserRole.Technician) },
            [BookingStatus.ARRIVED] = new[] { (BookingStatus.IN_PROGRESS, UserRole.Technician) },
            [BookingStatus.IN_PROGRESS] = new[] { (BookingStatus.COMPLETED, UserRole.Technician) },
            [BookingStatus.COMPLETED] = new[] { (BookingStatus.CLOSED, UserRole.Admin) },
        };

    /// <summary>Statuses that count towards a technician's active-booking limit.</summary>
    public static readonly BookingStatus[] ActiveStatuses =
    {
        BookingStatus.ACCEPTED, BookingStatus.ON_THE_WAY, BookingStatus.ARRIVED, BookingStatus.IN_PROGRESS
    };

    /// <summary>Statuses during which GPS tracking is permitted.</summary>
    public static readonly BookingStatus[] TrackingStatuses = { BookingStatus.ON_THE_WAY };

    /// <summary>Statuses in which new chat messages can be sent (history stays readable after the booking is closed).</summary>
    public static readonly BookingStatus[] ChatStatuses =
    {
        BookingStatus.ACCEPTED, BookingStatus.ON_THE_WAY, BookingStatus.ARRIVED, BookingStatus.IN_PROGRESS,
        BookingStatus.COMPLETED
    };

    /// <summary>Statuses in which the technician's full name is visible to the customer.</summary>
    public static bool RevealsTechnicianFullName(BookingStatus status) =>
        status is BookingStatus.ACCEPTED or BookingStatus.ON_THE_WAY or BookingStatus.ARRIVED
            or BookingStatus.IN_PROGRESS or BookingStatus.COMPLETED or BookingStatus.CLOSED;

    public static bool IsTerminal(BookingStatus status) =>
        status is BookingStatus.DECLINED or BookingStatus.CANCELLED or BookingStatus.CLOSED;

    public static bool CanTransition(BookingStatus from, BookingStatus to, UserRole actor) =>
        Transitions.TryGetValue(from, out var allowed) && allowed.Any(t => t.Target == to && t.Actor == actor);

    public static IEnumerable<BookingStatus> AllowedTargets(BookingStatus from, UserRole actor) =>
        Transitions.TryGetValue(from, out var allowed)
            ? allowed.Where(t => t.Actor == actor).Select(t => t.Target)
            : Enumerable.Empty<BookingStatus>();

    /// <summary>
    /// Validates a transition including the photo requirements. Throws a <see cref="BusinessRuleException"/>
    /// with a stable error code when the transition is not permitted.
    /// </summary>
    public static void EnsureTransition(BookingStatus from, BookingStatus to, UserRole actor, bool hasBeforePhotos, bool hasAfterPhotos)
    {
        if (!CanTransition(from, to, actor))
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition,
                $"Cannot change booking from {from} to {to} as {actor}.", new { from = from.ToString(), to = to.ToString() });

        if (to == BookingStatus.IN_PROGRESS && !hasBeforePhotos)
            throw new BusinessRuleException(ErrorCodes.BeforePhotosRequired, "Upload before-work photos before starting the job.");

        if (to == BookingStatus.COMPLETED && !hasAfterPhotos)
            throw new BusinessRuleException(ErrorCodes.AfterPhotosRequired, "Upload after-work photos before completing the job.");
    }
}
