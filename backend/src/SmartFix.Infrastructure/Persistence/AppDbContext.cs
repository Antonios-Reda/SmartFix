using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Domain.Entities;

namespace SmartFix.Infrastructure.Persistence;

public class AppDbContext : DbContext, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<EmailRegistryEntry> EmailRegistry => Set<EmailRegistryEntry>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<IdempotencyRecord> IdempotencyKeys => Set<IdempotencyRecord>();
    public DbSet<Governorate> Governorates => Set<Governorate>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<RequestImage> RequestImages => Set<RequestImage>();
    public DbSet<AiAnalysis> AiAnalyses => Set<AiAnalysis>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentProof> PaymentProofs => Set<PaymentProof>();
    public DbSet<Payout> Payouts => Set<Payout>();
    public DbSet<CommissionDebt> CommissionDebts => Set<CommissionDebt>();
    public DbSet<CommissionSettlement> CommissionSettlements => Set<CommissionSettlement>();
    public DbSet<CommissionSettlementAllocation> CommissionSettlementAllocations => Set<CommissionSettlementAllocation>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintEvidence> ComplaintEvidence => Set<ComplaintEvidence>();
    public DbSet<ComplaintResponse> ComplaintResponses => Set<ComplaintResponse>();
    public DbSet<TechnicianPayoutDetails> TechnicianPayoutDetails => Set<TechnicianPayoutDetails>();
    public DbSet<PayoutDestinationSnapshot> PayoutDestinationSnapshots => Set<PayoutDestinationSnapshot>();
    public DbSet<TechnicianVerificationDoc> TechnicianVerificationDocs => Set<TechnicianVerificationDoc>();
    public DbSet<TechnicianArea> TechnicianAreas => Set<TechnicianArea>();
    public DbSet<TechnicianSkill> TechnicianSkills => Set<TechnicianSkill>();
    public DbSet<AvailabilitySlot> AvailabilitySlots => Set<AvailabilitySlot>();
    public DbSet<WorkPhoto> WorkPhotos => Set<WorkPhoto>();
    public DbSet<LocationLog> LocationLogs => Set<LocationLog>();
    public DbSet<CommunityPost> CommunityPosts => Set<CommunityPost>();
    public DbSet<CommunityComment> CommunityComments => Set<CommunityComment>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // SQLite (integration tests only) stores decimals as TEXT, which breaks numeric CHECK constraints, ORDER BY and
        // aggregates. Map them to REAL via a cast converter so the same model and constraints behave numerically.
        if (string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal))
        {
            var toDouble = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.CastingConverter<decimal, double>();
            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties())
                         .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                property.SetValueConverter(toDouble);
                property.SetColumnType("REAL");
            }
        }

        // Global conventions: every DateTime is stored as UTC; decimals default to money precision.
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                    property.SetValueConverter(UtcDateTimeConverter.Instance);
                if ((property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?)) && property.GetPrecision() is null)
                {
                    property.SetPrecision(12);
                    property.SetScale(2);
                }
            }
        }
    }
}

/// <summary>Ensures DateTime values are always read back with Kind=Utc.</summary>
internal sealed class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
{
    public static readonly UtcDateTimeConverter Instance = new();
    private UtcDateTimeConverter() : base(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc)) { }
}
