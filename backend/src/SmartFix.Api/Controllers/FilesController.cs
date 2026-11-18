using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;

namespace SmartFix.Api.Controllers;

/// <summary>Authenticated, authorized file delivery. Files are never served from wwwroot.</summary>
[Route("api/files")]
[Authorize]
public class FilesController : ApiControllerBase
{
    private readonly FileAccessService _files;
    public FilesController(FileAccessService files) => _files = files;

    private static readonly Dictionary<string, StoredFileKind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["request-images"] = StoredFileKind.RequestImage,
        ["work-photos"] = StoredFileKind.WorkPhoto,
        ["payment-proofs"] = StoredFileKind.PaymentProof,
        ["verification-docs"] = StoredFileKind.VerificationDoc,
        ["complaint-evidence"] = StoredFileKind.ComplaintEvidence,
        ["settlement-receipts"] = StoredFileKind.SettlementReceipt,
    };

    /// <summary>Serves a stored file after object-level authorization (see FileAccessService). URL segments match FileUrls.</summary>
    [HttpGet("{kind}/{id:int}")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Get(string kind, int id, CancellationToken ct)
    {
        if (!Kinds.TryGetValue(kind, out var fileKind)) return NotFound();
        return await SendAsync(fileKind, id, ct);
    }

    [HttpGet("technicians/{technicianId:int}/photo")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Client)]
    public Task<IActionResult> TechnicianPhoto(int technicianId, CancellationToken ct) => SendAsync(StoredFileKind.TechnicianPhoto, technicianId, ct);

    private async Task<IActionResult> SendAsync(StoredFileKind kind, int id, CancellationToken ct)
    {
        var file = await _files.GetAsync(kind, id, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        Response.Headers["Cache-Control"] = "private, max-age=300";
        var inline = file.ContentType.StartsWith("image/");
        Response.Headers["Content-Disposition"] = $"{(inline ? "inline" : "attachment")}; filename=\"{Uri.EscapeDataString(file.FileName)}\"";
        return File(file.Content, file.ContentType);
    }
}
