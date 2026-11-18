using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SmartFix.Domain.Entities;

namespace SmartFix.Application.Common.Interfaces;

/// <summary>Persistence abstraction consumed by application services (implemented by EF Core in Infrastructure).</summary>
public interface IAppDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<Technician> Technicians { get; }
    DbSet<Admin> Admins { get; }
    DbSet<EmailRegistryEntry> EmailRegistry { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<IdempotencyRecord> IdempotencyKeys { get; }
    DbSet<Governorate> Governorates { get; }
    DbSet<Area> Areas { get; }
    DbSet<ServiceCategory> ServiceCategories { get; }
    DbSet<Service> Services { get; }
    DbSet<ServiceRequest> ServiceRequests { get; }
    DbSet<RequestImage> RequestImages { get; }
    DbSet<AiAnalysis> AiAnalyses { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<Message> Messages { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<Favorite> Favorites { get; }
    DbSet<Payment> Payments { get; }
    DbSet<PaymentProof> PaymentProofs { get; }
    DbSet<Payout> Payouts { get; }
    DbSet<CommissionDebt> CommissionDebts { get; }
    DbSet<CommissionSettlement> CommissionSettlements { get; }
    DbSet<CommissionSettlementAllocation> CommissionSettlementAllocations { get; }
    DbSet<Review> Reviews { get; }
    DbSet<Complaint> Complaints { get; }
    DbSet<ComplaintEvidence> ComplaintEvidence { get; }
    DbSet<TechnicianVerificationDoc> TechnicianVerificationDocs { get; }
    DbSet<TechnicianArea> TechnicianAreas { get; }
    DbSet<TechnicianSkill> TechnicianSkills { get; }
    DbSet<AvailabilitySlot> AvailabilitySlots { get; }
    DbSet<WorkPhoto> WorkPhotos { get; }
    DbSet<LocationLog> LocationLogs { get; }
    DbSet<CommunityPost> CommunityPosts { get; }
    DbSet<CommunityComment> CommunityComments { get; }
    DbSet<PlatformSetting> PlatformSettings { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<ChatSession> ChatSessions { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    DbSet<TechnicianPayoutDetails> TechnicianPayoutDetails { get; }
    DbSet<PayoutDestinationSnapshot> PayoutDestinationSnapshots { get; }
    DbSet<ComplaintResponse> ComplaintResponses { get; }

    DatabaseFacade Database { get; }
    ChangeTracker ChangeTracker { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
