using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;

namespace SmartFix.Infrastructure.Persistence.Configurations;

/// <summary>
/// Technician receiving accounts. Encrypted columns hold Data Protection ciphertext (base64url, ~3× the plaintext
/// plus key header), masked columns hold the short display form. One row per technician (unique index).
/// </summary>
public class TechnicianPayoutDetailsConfiguration : IEntityTypeConfiguration<TechnicianPayoutDetails>
{
    public void Configure(EntityTypeBuilder<TechnicianPayoutDetails> b)
    {
        b.ToTable("TECHNICIAN_PAYOUT_DETAILS");
        b.EnumAsString(x => x.PreferredMethod, "TECHNICIAN_PAYOUT_DETAILS", "PreferredMethod", 20);
        b.Property(x => x.InstaPayIdentifierEncrypted).HasMaxLength(600);
        b.Property(x => x.InstaPayIdentifierMasked).HasMaxLength(120);
        b.Property(x => x.InstaPayMobileEncrypted).HasMaxLength(400);
        b.Property(x => x.InstaPayMobileMasked).HasMaxLength(40);
        b.Property(x => x.InstaPayHolderName).HasMaxLength(120);
        b.Property(x => x.BankName).HasMaxLength(100);
        b.Property(x => x.BankBeneficiaryName).HasMaxLength(120);
        b.Property(x => x.BankAccountNumberEncrypted).HasMaxLength(400);
        b.Property(x => x.BankAccountNumberMasked).HasMaxLength(40);
        b.Property(x => x.BankIbanEncrypted).HasMaxLength(400);
        b.Property(x => x.BankIbanMasked).HasMaxLength(40);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Ignore(x => x.InstaPayConfigured);
        b.Ignore(x => x.BankConfigured);
        b.HasIndex(x => x.TechnicianId).IsUnique();
        b.HasOne(x => x.Technician).WithOne(t => t.PayoutDetails).HasForeignKey<TechnicianPayoutDetails>(x => x.TechnicianId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Immutable destination record per paid payout (unique on PayoutId; rows are only ever inserted).</summary>
public class PayoutDestinationSnapshotConfiguration : IEntityTypeConfiguration<PayoutDestinationSnapshot>
{
    public void Configure(EntityTypeBuilder<PayoutDestinationSnapshot> b)
    {
        b.ToTable("PAYOUT_DESTINATION_SNAPSHOTS");
        b.EnumAsString(x => x.Method, "PAYOUT_DESTINATION_SNAPSHOTS", "Method", 20);
        b.EnumAsString(x => x.Source, "PAYOUT_DESTINATION_SNAPSHOTS", "Source", 30);
        b.Property(x => x.HolderName).HasMaxLength(120).IsRequired();
        b.Property(x => x.BankName).HasMaxLength(100);
        b.Property(x => x.AccountIdentifierEncrypted).HasMaxLength(600).IsRequired();
        b.Property(x => x.AccountIdentifierMasked).HasMaxLength(120).IsRequired();
        b.Property(x => x.IbanEncrypted).HasMaxLength(400);
        b.Property(x => x.IbanMasked).HasMaxLength(40);
        b.Property(x => x.MobileEncrypted).HasMaxLength(400);
        b.Property(x => x.MobileMasked).HasMaxLength(40);
        b.Property(x => x.TransferReference).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.PayoutId).IsUnique();
        b.HasIndex(x => x.TechnicianId);
        b.HasOne(x => x.Payout).WithOne(p => p.DestinationSnapshot).HasForeignKey<PayoutDestinationSnapshot>(x => x.PayoutId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ComplaintResponseConfiguration : IEntityTypeConfiguration<ComplaintResponse>
{
    public void Configure(EntityTypeBuilder<ComplaintResponse> b)
    {
        b.ToTable("COMPLAINT_RESPONSES");
        b.EnumAsString(x => x.SenderRole, "COMPLAINT_RESPONSES", "SenderRole", 20);
        b.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.ComplaintId, x.CreatedAt });
        b.HasOne(x => x.Complaint).WithMany(c => c.Responses).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
    }
}
