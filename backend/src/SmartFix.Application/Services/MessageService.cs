using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

public class MessageService
{
    public const int MaxLength = 2000;
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IRealtimeNotifier _realtime;
    private readonly NotificationService _notifications;

    public MessageService(IAppDbContext db, ICurrentUser user, IRealtimeNotifier realtime, NotificationService notifications)
    {
        _db = db;
        _user = user;
        _realtime = realtime;
        _notifications = notifications;
    }

    /// <summary>Object-level authorization: only the booking's customer, technician or an admin may access its chat.</summary>
    public async Task<Booking> AuthorizeBookingAsync(int bookingId, CancellationToken ct = default)
    {
        var b = await _db.Bookings.AsNoTracking().Include(x => x.Customer).Include(x => x.Technician).FirstOrDefaultAsync(x => x.Id == bookingId, ct)
                ?? throw new NotFoundException("Booking", bookingId);
        if (!BookingService.IsParty(b, _user)) throw new ForbiddenException();
        return b;
    }

    public async Task<IReadOnlyList<MessageDto>> ListAsync(int bookingId, int? beforeId, int take, CancellationToken ct = default)
    {
        var b = await AuthorizeBookingAsync(bookingId, ct);
        take = Math.Clamp(take, 1, 200);
        var q = _db.Messages.AsNoTracking().Where(m => m.BookingId == bookingId);
        if (beforeId is not null) q = q.Where(m => m.Id < beforeId);
        var list = await q.OrderByDescending(m => m.SentAt).ThenByDescending(m => m.Id).Take(take).ToListAsync(ct);
        list.Reverse();
        return list.Select(m => m.ToDto(SenderName(m, b))).ToList();
    }

    public async Task<MessageDto> SendAsync(int bookingId, string content, CancellationToken ct = default)
    {
        content = (content ?? string.Empty).Trim();
        if (content.Length == 0) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Message cannot be empty.");
        if (content.Length > MaxLength) throw new BusinessRuleException(ErrorCodes.ValidationFailed, $"Message cannot exceed {MaxLength} characters.");
        if (_user.Role == UserRole.Admin) throw new ForbiddenException("Administrators can read but not send booking messages.");

        var b = await AuthorizeBookingAsync(bookingId, ct);
        if (!BookingStateMachine.ChatStatuses.Contains(b.Status))
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Chat is available from acceptance until the booking is closed.");

        var m = new Message { BookingId = bookingId, SenderRole = _user.Role, SenderId = _user.Id, Content = content, SentAt = DateTime.UtcNow };
        _db.Messages.Add(m);
        await _db.SaveChangesAsync(ct);

        var dto = m.ToDto(SenderName(m, b));
        await _realtime.NotifyBookingGroupAsync(bookingId, "ReceiveMessage", dto, ct);
        var (role, id) = _user.Role == UserRole.Customer ? (UserRole.Technician, b.TechnicianId) : (UserRole.Customer, b.CustomerId);
        await _notifications.NotifyAsync(role, id, NotificationType.NewMessage, "Booking", bookingId, new { bookingId, preview = content.Length > 80 ? content[..80] : content }, ct);
        return dto;
    }

    public async Task MarkReadAsync(int bookingId, CancellationToken ct = default)
    {
        await AuthorizeBookingAsync(bookingId, ct);
        var unread = await _db.Messages.Where(m => m.BookingId == bookingId && m.ReadAt == null && m.SenderRole != _user.Role).ToListAsync(ct);
        foreach (var m in unread) m.ReadAt = DateTime.UtcNow;
        if (unread.Count > 0) await _db.SaveChangesAsync(ct);
    }

    private static string SenderName(Message m, Booking b) => m.SenderRole switch
    {
        UserRole.Customer => b.Customer.FullName,
        UserRole.Technician => b.Technician.FullName,
        _ => "Admin"
    };
}
