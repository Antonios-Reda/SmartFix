using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Hubs;

public static class HubGroups
{
    public static string User(UserRole role, int id) => $"user:{role}:{id}";
    public static string Booking(int bookingId) => $"booking:{bookingId}";
    public static string Tracking(int bookingId) => $"tracking:{bookingId}";
}

/// <summary>Base hub: authenticated, rejects blocked/deleted accounts and joins the caller's personal group.</summary>
[Authorize]
public abstract class SecureHub : Hub
{
    protected readonly ICurrentUser User;
    private readonly IAccountStatusChecker _status;

    protected SecureHub(ICurrentUser user, IAccountStatusChecker status)
    {
        User = user;
        _status = status;
    }

    public override async Task OnConnectedAsync()
    {
        if (!User.IsAuthenticated || await _status.GetRejectionCodeAsync(User.Role, User.Id) is not null)
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.User(User.Role, User.Id));
        await base.OnConnectedAsync();
    }

    protected static HubException ToHubException(Exception ex) => ex switch
    {
        DomainException d => new HubException($"{d.Code}: {d.Message}"),
        _ => new HubException("SERVER_ERROR: The operation failed.")
    };
}

/// <summary>Persisted real-time chat per booking. Messages are stored first, then broadcast to the booking group.</summary>
public class ChatHub : SecureHub
{
    private readonly MessageService _messages;
    public ChatHub(ICurrentUser user, IAccountStatusChecker status, MessageService messages) : base(user, status) => _messages = messages;

    public async Task JoinBooking(int bookingId)
    {
        try
        {
            await _messages.AuthorizeBookingAsync(bookingId, Context.ConnectionAborted);
            await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Booking(bookingId));
        }
        catch (Exception ex) { throw ToHubException(ex); }
    }

    public Task LeaveBooking(int bookingId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroups.Booking(bookingId));

    public async Task<object> SendMessage(int bookingId, string content)
    {
        try
        {
            // MessageService persists, authorizes and broadcasts (ReceiveMessage) through IRealtimeNotifier.
            return await _messages.SendAsync(bookingId, content, Context.ConnectionAborted);
        }
        catch (Exception ex) { throw ToHubException(ex); }
    }

    public async Task MarkRead(int bookingId)
    {
        try { await _messages.MarkReadAsync(bookingId, Context.ConnectionAborted); }
        catch (Exception ex) { throw ToHubException(ex); }
    }
}

/// <summary>Live GPS tracking. Technicians call UpdateLocation; customers/admins join the tracking group to receive LocationUpdated.</summary>
public class TrackingHub : SecureHub
{
    private readonly TrackingService _tracking;
    public TrackingHub(ICurrentUser user, IAccountStatusChecker status, TrackingService tracking) : base(user, status) => _tracking = tracking;

    public async Task JoinTracking(int bookingId)
    {
        try
        {
            await _tracking.AuthorizeViewerAsync(bookingId, Context.ConnectionAborted);
            await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Tracking(bookingId));
        }
        catch (Exception ex) { throw ToHubException(ex); }
    }

    public Task LeaveTracking(int bookingId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroups.Tracking(bookingId));

    /// <summary>Called by the technician device (throttled client-side to 5 s / 20 m); validated and logged server-side.</summary>
    public async Task<object> UpdateLocation(int bookingId, double latitude, double longitude, double? accuracyMeters)
    {
        try { return await _tracking.UpdateLocationAsync(bookingId, latitude, longitude, accuracyMeters, Context.ConnectionAborted); }
        catch (Exception ex) { throw ToHubException(ex); }
    }
}

/// <summary>Per-user notification stream (NotificationCreated, BookingUpdated, ...).</summary>
public class NotificationsHub : SecureHub
{
    public NotificationsHub(ICurrentUser user, IAccountStatusChecker status) : base(user, status) { }
}

/// <summary>IRealtimeNotifier implementation that fans events out to the three hubs.</summary>
public class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<NotificationsHub> _notifications;
    private readonly IHubContext<ChatHub> _chat;
    private readonly IHubContext<TrackingHub> _tracking;

    public SignalRRealtimeNotifier(IHubContext<NotificationsHub> notifications, IHubContext<ChatHub> chat, IHubContext<TrackingHub> tracking)
    {
        _notifications = notifications;
        _chat = chat;
        _tracking = tracking;
    }

    public Task NotifyUserAsync(UserRole role, int accountId, string eventName, object payload, CancellationToken ct = default)
        => Task.WhenAll(
            _notifications.Clients.Group(HubGroups.User(role, accountId)).SendAsync(eventName, payload, ct),
            _chat.Clients.Group(HubGroups.User(role, accountId)).SendAsync(eventName, payload, ct));

    public Task NotifyBookingGroupAsync(int bookingId, string eventName, object payload, CancellationToken ct = default)
        => _chat.Clients.Group(HubGroups.Booking(bookingId)).SendAsync(eventName, payload, ct);

    public Task NotifyTrackingGroupAsync(int bookingId, string eventName, object payload, CancellationToken ct = default)
        => _tracking.Clients.Group(HubGroups.Tracking(bookingId)).SendAsync(eventName, payload, ct);
}
