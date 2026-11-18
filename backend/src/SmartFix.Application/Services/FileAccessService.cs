using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public sealed record FileDownload(Stream Content, string ContentType, string FileName);

/// <summary>
/// The only way to read uploaded files. Every file kind has an explicit object-level authorization rule.
/// Files live outside wwwroot and are never served statically.
/// </summary>
public class FileAccessService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IFileStorage _storage;

    public FileAccessService(IAppDbContext db, ICurrentUser user, IFileStorage storage)
    {
        _db = db;
        _user = user;
        _storage = storage;
    }

    public async Task<FileDownload> GetAsync(StoredFileKind kind, int id, CancellationToken ct = default)
    {
        var (path, contentType, name) = kind switch
        {
            StoredFileKind.RequestImage => await RequestImageAsync(id, ct),
            StoredFileKind.WorkPhoto => await WorkPhotoAsync(id, ct),
            StoredFileKind.PaymentProof => await PaymentProofAsync(id, ct),
            StoredFileKind.VerificationDoc => await VerificationDocAsync(id, ct),
            StoredFileKind.ComplaintEvidence => await ComplaintEvidenceAsync(id, ct),
            StoredFileKind.TechnicianPhoto => await TechnicianPhotoAsync(id, ct),
            StoredFileKind.SettlementReceipt => await SettlementReceiptAsync(id, ct),
            _ => throw new NotFoundException("File")
        };
        var stream = await _storage.OpenReadAsync(path, ct) ?? throw new NotFoundException("File", id);
        return new FileDownload(stream, contentType, name);
    }

    private bool IsAdmin => _user.Role == UserRole.Admin;

    private async Task<(string, string, string)> RequestImageAsync(int id, CancellationToken ct)
    {
        var img = await _db.RequestImages.AsNoTracking().Include(i => i.ServiceRequest).ThenInclude(r => r.Bookings).FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("File", id);
        var ok = IsAdmin
                 || (_user.Role == UserRole.Customer && img.ServiceRequest.CustomerId == _user.Id)
                 || (_user.Role == UserRole.Technician && img.ServiceRequest.Bookings.Any(b => b.TechnicianId == _user.Id));
        if (!ok) throw new ForbiddenException();
        return (img.StoragePath, img.ContentType, $"request-image-{id}{Ext(img.ContentType)}");
    }

    private async Task<(string, string, string)> WorkPhotoAsync(int id, CancellationToken ct)
    {
        var p = await _db.WorkPhotos.AsNoTracking().Include(x => x.Booking).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("File", id);
        if (!BookingService.IsParty(p.Booking, _user)) throw new ForbiddenException();
        return (p.StoragePath, p.ContentType, $"work-photo-{id}{Ext(p.ContentType)}");
    }

    private async Task<(string, string, string)> PaymentProofAsync(int id, CancellationToken ct)
    {
        var p = await _db.PaymentProofs.AsNoTracking().Include(x => x.Payment).ThenInclude(x => x.Booking).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("File", id);
        var ok = IsAdmin || (_user.Role == UserRole.Customer && p.Payment.Booking.CustomerId == _user.Id);
        if (!ok) throw new ForbiddenException();
        return (p.StoragePath, p.ContentType, p.OriginalFileName ?? $"payment-proof-{id}{Ext(p.ContentType)}");
    }

    private async Task<(string, string, string)> SettlementReceiptAsync(int id, CancellationToken ct)
    {
        var s = await _db.CommissionSettlements.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("File", id);
        if (s.ReceiptStoragePath is null) throw new NotFoundException("File", id);
        var ok = IsAdmin || (_user.Role == UserRole.Technician && s.TechnicianId == _user.Id);
        if (!ok) throw new ForbiddenException();
        return (s.ReceiptStoragePath, s.ReceiptContentType ?? "application/octet-stream", s.ReceiptFileName ?? $"settlement-receipt-{id}{Ext(s.ReceiptContentType ?? string.Empty)}");
    }

    private async Task<(string, string, string)> VerificationDocAsync(int id, CancellationToken ct)
    {
        var d = await _db.TechnicianVerificationDocs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("File", id);
        var ok = IsAdmin || (_user.Role == UserRole.Technician && d.TechnicianId == _user.Id);
        if (!ok) throw new ForbiddenException();
        return (d.StoragePath, d.ContentType, d.OriginalFileName ?? $"document-{id}{Ext(d.ContentType)}");
    }

    private async Task<(string, string, string)> ComplaintEvidenceAsync(int id, CancellationToken ct)
    {
        var e = await _db.ComplaintEvidence.AsNoTracking().Include(x => x.Complaint).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("File", id);
        // Admin, the customer who filed the complaint, or the technician the complaint is about (they must be able to
        // see what they are responding to). Nobody else.
        var ok = IsAdmin || (_user.Role == UserRole.Customer && e.Complaint.CustomerId == _user.Id)
                         || (_user.Role == UserRole.Technician && e.Complaint.TechnicianId == _user.Id);
        if (!ok) throw new ForbiddenException();
        return (e.StoragePath, e.ContentType, e.OriginalFileName ?? $"evidence-{id}{Ext(e.ContentType)}");
    }

    private async Task<(string, string, string)> TechnicianPhotoAsync(int technicianId, CancellationToken ct)
    {
        // Profile photos are visible to any authenticated user (they are part of the public technician profile).
        var t = await _db.Technicians.AsNoTracking().FirstOrDefaultAsync(x => x.Id == technicianId && x.DeletedAt == null, ct) ?? throw new NotFoundException("File", technicianId);
        if (t.ProfilePhotoPath is null) throw new NotFoundException("File", technicianId);
        return (t.ProfilePhotoPath, t.ProfilePhotoContentType ?? "image/jpeg", $"technician-{technicianId}{Ext(t.ProfilePhotoContentType ?? "image/jpeg")}");
    }

    private static string Ext(string contentType) => contentType switch
    {
        "image/png" => ".png",
        "image/webp" => ".webp",
        "application/pdf" => ".pdf",
        _ => ".jpg"
    };
}
