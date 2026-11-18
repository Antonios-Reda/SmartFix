using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("PAYMENTS", t => t.HasCheckConstraint("CK_PAYMENTS_Amount", "[Amount] >= 0"));
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
        b.Property(x => x.ProviderReference).HasMaxLength(100);
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.EnumAsString(x => x.Method, "PAYMENTS", "Method", 20);
        b.EnumAsString(x => x.Status, "PAYMENTS", "Status", 40);
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => new { x.Status, x.UpdatedAt });
        b.HasIndex(x => x.CashReceivedByTechnicianId);
        b.HasOne(x => x.Booking).WithOne(k => k.Payment).HasForeignKey<Payment>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CommissionDebtConfiguration : IEntityTypeConfiguration<CommissionDebt>
{
    public void Configure(EntityTypeBuilder<CommissionDebt> b)
    {
        b.ToTable("COMMISSION_DEBTS", t => t.HasCheckConstraint("CK_COMMISSION_DEBTS_Amounts", "[Amount] >= 0 AND [SettledAmount] >= 0 AND [SettledAmount] <= [Amount]"));
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.SettledAmount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Ignore(x => x.RemainingAmount);
        b.EnumAsString(x => x.Status, "COMMISSION_DEBTS", "Status", 20);
        // Exactly one debt per cash booking: the "confirm cash received" action is idempotent at the database level too.
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => x.PaymentId).IsUnique();
        b.HasIndex(x => new { x.TechnicianId, x.Status });
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CommissionSettlementConfiguration : IEntityTypeConfiguration<CommissionSettlement>
{
    public void Configure(EntityTypeBuilder<CommissionSettlement> b)
    {
        b.ToTable("COMMISSION_SETTLEMENTS", t => t.HasCheckConstraint("CK_COMMISSION_SETTLEMENTS_Amounts", "[DeclaredAmount] > 0 AND ([VerifiedAmount] IS NULL OR [VerifiedAmount] >= 0)"));
        b.Property(x => x.DeclaredAmount).HasPrecision(12, 2);
        b.Property(x => x.VerifiedAmount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.TransferReference).HasMaxLength(100).IsRequired();
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.ReceiptStoragePath).HasMaxLength(300);
        b.Property(x => x.ReceiptContentType).HasMaxLength(100);
        b.Property(x => x.ReceiptFileName).HasMaxLength(200);
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.EnumAsString(x => x.Method, "COMMISSION_SETTLEMENTS", "Method", 20);
        b.EnumAsString(x => x.Status, "COMMISSION_SETTLEMENTS", "Status", 30);
        b.HasIndex(x => new { x.TechnicianId, x.Status });
        b.HasIndex(x => new { x.Status, x.SubmittedAt });
        // The same transfer reference cannot be declared twice by the same technician (prevents replaying one receipt).
        b.HasIndex(x => new { x.TechnicianId, x.TransferReference }).IsUnique();
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CommissionSettlementAllocationConfiguration : IEntityTypeConfiguration<CommissionSettlementAllocation>
{
    public void Configure(EntityTypeBuilder<CommissionSettlementAllocation> b)
    {
        b.ToTable("COMMISSION_SETTLEMENT_ALLOCATIONS", t => t.HasCheckConstraint("CK_COMMISSION_SETTLEMENT_ALLOCATIONS_Amount", "[Amount] > 0"));
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.HasIndex(x => new { x.SettlementId, x.DebtId }).IsUnique();
        b.HasIndex(x => x.DebtId);
        b.HasOne(x => x.Settlement).WithMany(s => s.Allocations).HasForeignKey(x => x.SettlementId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Debt).WithMany(d => d.Allocations).HasForeignKey(x => x.DebtId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PaymentProofConfiguration : IEntityTypeConfiguration<PaymentProof>
{
    public void Configure(EntityTypeBuilder<PaymentProof> b)
    {
        b.ToTable("PAYMENT_PROOFS");
        b.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(200);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.TransferReference).HasMaxLength(100);
        b.HasIndex(x => x.PaymentId);
        b.HasOne(x => x.Payment).WithMany(p => p.Proofs).HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PayoutConfiguration : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> b)
    {
        b.ToTable("PAYOUTS", t => t.HasCheckConstraint("CK_PAYOUTS_Amounts", "[TotalAmount] >= 0 AND [CommissionAmount] >= 0 AND [PayoutAmount] >= 0"));
        b.Property(x => x.TotalAmount).HasPrecision(12, 2);
        b.Property(x => x.CommissionAmount).HasPrecision(12, 2);
        b.Property(x => x.PayoutAmount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.BankTransferReference).HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.EnumAsString(x => x.Status, "PAYOUTS", "Status", 20);
        b.NullableEnumAsString(x => x.Method, "PAYOUTS", "Method", 20);
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => new { x.TechnicianId, x.Status });
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ComplaintConfiguration : IEntityTypeConfiguration<Complaint>
{
    public void Configure(EntityTypeBuilder<Complaint> b)
    {
        b.ToTable("COMPLAINTS");
        b.Property(x => x.Subject).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(3000).IsRequired();
        b.Property(x => x.ResolutionNote).HasMaxLength(2000);
        b.Property(x => x.RefundAmount).HasPrecision(12, 2);
        b.EnumAsString(x => x.Status, "COMPLAINTS", "Status", 20);
        b.NullableEnumAsString(x => x.ResolutionAction, "COMPLAINTS", "ResolutionAction", 30);
        b.HasIndex(x => new { x.BookingId, x.Status });
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasOne(x => x.Booking).WithMany(k => k.Complaints).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ComplaintEvidenceConfiguration : IEntityTypeConfiguration<ComplaintEvidence>
{
    public void Configure(EntityTypeBuilder<ComplaintEvidence> b)
    {
        b.ToTable("COMPLAINT_EVIDENCE");
        b.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(200);
        b.HasIndex(x => x.ComplaintId);
        b.HasOne(x => x.Complaint).WithMany(c => c.Evidence).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
    }
}
