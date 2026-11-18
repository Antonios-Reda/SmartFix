using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class ReviewService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly NotificationService _notifications;

    public ReviewService(IAppDbContext db, ICurrentUser user, NotificationService notifications)
    {
        _db = db;
        _user = user;
        _notifications = notifications;
    }

    public async Task<ReviewDto> CreateAsync(int bookingId, CreateReviewRequest request, CancellationToken ct = default)
    {
        if (request.Rating is < 1 or > 5) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Rating must be between 1 and 5.");
        // Review + denormalized rating as one atomic unit, executed through the execution strategy (see TransactionExtensions).
        var (review, booking) = await _db.ExecuteInTransactionAsync(async token =>
        {
            var b = await _db.Bookings.Include(x => x.Technician).Include(x => x.Customer).FirstOrDefaultAsync(x => x.Id == bookingId, token) ?? throw new NotFoundException("Booking", bookingId);
            if (_user.Role != UserRole.Customer || b.CustomerId != _user.Id) throw new ForbiddenException();
            if (b.Status is not (BookingStatus.COMPLETED or BookingStatus.CLOSED))
                throw new BusinessRuleException(ErrorCodes.ReviewNotAllowedYet, "You can review the technician after the job is completed.");
            if (await _db.Reviews.AnyAsync(r => r.BookingId == bookingId, token))
                throw new ConflictException(ErrorCodes.ReviewAlreadyExists, "This booking has already been reviewed.");

            var created = new Review { BookingId = bookingId, CustomerId = b.CustomerId, TechnicianId = b.TechnicianId, Rating = request.Rating, Comment = Trim(request.Comment, 1000) };
            _db.Reviews.Add(created);

            // Keep the denormalized rating in sync inside the same transaction.
            var t = b.Technician;
            var newCount = t.RatingCount + 1;
            t.AverageRating = Math.Round((t.AverageRating * t.RatingCount + request.Rating) / newCount, 2, MidpointRounding.AwayFromZero);
            t.RatingCount = newCount;
            t.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync(token);
            }
            catch (DbUpdateException)
            {
                // Unique index REVIEWS(BookingId) rejected a concurrent duplicate.
                throw new ConflictException(ErrorCodes.ReviewAlreadyExists, "This booking has already been reviewed.");
            }
            return (created, b);
        }, ct);

        await _notifications.NotifyAsync(UserRole.Technician, booking.TechnicianId, NotificationType.ReviewReceived, "Booking", booking.Id, new { bookingId = booking.Id, rating = request.Rating }, ct);
        review.Booking = booking;
        review.Customer = booking.Customer;
        return review.ToDto();
    }

    public async Task<PagedResult<ReviewDto>> ListForTechnicianAsync(int technicianId, int page, int pageSize, CancellationToken ct = default)
    {
        var paged = await _db.Reviews.AsNoTracking().Include(r => r.Customer).Include(r => r.Booking)
            .Where(r => r.TechnicianId == technicianId).OrderByDescending(r => r.CreatedAt).ToPagedResultAsync(page, pageSize, ct);
        return new PagedResult<ReviewDto>(paged.Items.Select(r => r.ToDto()).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
    }

    private static string? Trim(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length <= max ? s.Trim() : s.Trim()[..max];
}
