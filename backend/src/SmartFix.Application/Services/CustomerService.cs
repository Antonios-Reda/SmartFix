using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

public class CustomerService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly BookingService _bookings;

    public CustomerService(IAppDbContext db, ICurrentUser user, BookingService bookings)
    {
        _db = db;
        _user = user;
        _bookings = bookings;
    }

    public async Task<CustomerProfileDto> GetProfileAsync(CancellationToken ct = default)
    {
        var c = await _db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == _user.Id, ct) ?? throw new NotFoundException("Customer");
        return new CustomerProfileDto(c.Id, c.FullName, c.Email, c.Phone, c.PreferredLanguage, c.GovernorateId, c.AreaId, c.Address, c.CreatedAt);
    }

    public async Task<CustomerProfileDto> UpdateProfileAsync(UpdateCustomerProfileRequest r, CancellationToken ct = default)
    {
        var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == _user.Id, ct) ?? throw new NotFoundException("Customer");
        if (r.AreaId is not null)
        {
            var area = await _db.Areas.FirstOrDefaultAsync(a => a.Id == r.AreaId, ct) ?? throw new NotFoundException("Area", r.AreaId);
            if (r.GovernorateId is not null && area.GovernorateId != r.GovernorateId) throw new BusinessRuleException(ErrorCodes.AreaMismatch, "Area does not belong to governorate.");
        }
        c.FullName = r.FullName.Trim();
        c.Phone = r.Phone?.Trim();
        c.PreferredLanguage = AuthService.NormalizeLanguage(r.PreferredLanguage);
        c.GovernorateId = r.GovernorateId;
        c.AreaId = r.AreaId;
        c.Address = r.Address?.Trim();
        c.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetProfileAsync(ct);
    }

    public async Task UpdateLanguageAsync(string language, CancellationToken ct = default)
    {
        var lang = AuthService.NormalizeLanguage(language);
        switch (_user.Role)
        {
            case UserRole.Customer:
                var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == _user.Id, ct) ?? throw new NotFoundException("Customer");
                c.PreferredLanguage = lang; c.UpdatedAt = DateTime.UtcNow; break;
            case UserRole.Technician:
                var t = await _db.Technicians.FirstOrDefaultAsync(x => x.Id == _user.Id, ct) ?? throw new NotFoundException("Technician");
                t.PreferredLanguage = lang; t.UpdatedAt = DateTime.UtcNow; break;
            default:
                return;
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CustomerDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var id = _user.Id;
        var openRequests = await _db.ServiceRequests.CountAsync(r => r.CustomerId == id && r.Status == ServiceRequestStatus.Open, ct);
        var active = await _db.Bookings.CountAsync(b => b.CustomerId == id && (b.Status == BookingStatus.REQUESTED || BookingStateMachine.ActiveStatuses.Contains(b.Status)), ct);
        var completed = await _db.Bookings.CountAsync(b => b.CustomerId == id && (b.Status == BookingStatus.COMPLETED || b.Status == BookingStatus.CLOSED), ct);
        var pendingPayments = await _db.Payments.CountAsync(p => p.Booking.CustomerId == id && (p.Status == PaymentStatus.PENDING_PAYMENT || p.Status == PaymentStatus.REJECTED)
                                                                 && (p.Booking.Status == BookingStatus.COMPLETED || p.Booking.Status == BookingStatus.IN_PROGRESS || p.Booking.Status == BookingStatus.ARRIVED || p.Booking.Status == BookingStatus.ON_THE_WAY || p.Booking.Status == BookingStatus.ACCEPTED), ct);
        var unread = await _db.Notifications.CountAsync(n => n.RecipientRole == UserRole.Customer && n.RecipientId == id && !n.IsRead, ct);
        var recent = await _bookings.ListAsync(null, null, null, null, false, 1, 5, ct);
        return new CustomerDashboardDto(openRequests, active, completed, pendingPayments, unread, recent.Items);
    }

    public Task<PagedResult<BookingSummaryDto>> GetHistoryAsync(int page, int pageSize, CancellationToken ct = default) =>
        _bookings.ListAsync(new[] { BookingStatus.COMPLETED, BookingStatus.CLOSED, BookingStatus.CANCELLED, BookingStatus.DECLINED }, null, null, null, false, page, pageSize, ct);
}
