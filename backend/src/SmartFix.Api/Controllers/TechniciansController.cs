using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Controllers;

[Route("api/technicians/me")]
[Authorize(Roles = "Technician")]
public class TechniciansController : ApiControllerBase
{
    private readonly TechnicianService _technicians;
    private readonly TechnicianPayoutDetailsService _payoutDetails;

    public TechniciansController(TechnicianService technicians, TechnicianPayoutDetailsService payoutDetails)
    {
        _technicians = technicians;
        _payoutDetails = payoutDetails;
    }

    [HttpGet]
    public async Task<ActionResult<TechnicianProfileDto>> Profile(CancellationToken ct) => Ok(await _technicians.GetProfileAsync(null, ct));

    [HttpPut]
    public async Task<ActionResult<TechnicianProfileDto>> Update([FromBody] UpdateTechnicianProfileRequest request, CancellationToken ct) => Ok(await _technicians.UpdateProfileAsync(request, ct));

    [HttpPut("skills")]
    public async Task<ActionResult<TechnicianProfileDto>> Skills([FromBody] UpdateSkillsRequest request, CancellationToken ct) => Ok(await _technicians.UpdateSkillsAsync(request.CategoryIds, ct));

    [HttpPut("areas")]
    public async Task<ActionResult<TechnicianProfileDto>> Areas([FromBody] UpdateAreasRequest request, CancellationToken ct) => Ok(await _technicians.UpdateAreasAsync(request.AreaIds, ct));

    [HttpPut("availability")]
    public async Task<ActionResult<TechnicianProfileDto>> Availability([FromBody] UpdateAvailabilityRequest request, CancellationToken ct) => Ok(await _technicians.UpdateAvailabilityAsync(request.Slots, ct));

    [HttpPost("photo")]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<TechnicianProfileDto>> Photo(IFormFile photo, CancellationToken ct) => Ok(await _technicians.UploadPhotoAsync(ToUpload(photo), ct));

    /// <summary>Multipart fields named after VerificationDocType: profilePhoto, nationalIdFront, nationalIdBack, certificate (repeatable).</summary>
    [HttpPost("verification-documents")]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(45 * 1024 * 1024)]
    public async Task<ActionResult<TechnicianProfileDto>> VerificationDocuments([FromForm] VerificationDocsForm form, CancellationToken ct)
    {
        var files = new List<(VerificationDocType, UploadedFile)>();
        if (form.ProfilePhoto is not null) files.Add((VerificationDocType.PROFILE_PHOTO, ToUpload(form.ProfilePhoto)));
        if (form.NationalIdFront is not null) files.Add((VerificationDocType.NATIONAL_ID_FRONT, ToUpload(form.NationalIdFront)));
        if (form.NationalIdBack is not null) files.Add((VerificationDocType.NATIONAL_ID_BACK, ToUpload(form.NationalIdBack)));
        foreach (var c in form.Certificates ?? new List<IFormFile>()) files.Add((VerificationDocType.CERTIFICATE, ToUpload(c)));
        if (files.Count == 0) throw new BusinessRuleException(ErrorCodes.FileInvalid, "No documents were provided.");
        if (files.Count > 8) throw new BusinessRuleException(ErrorCodes.TooManyFiles, "At most 8 documents per upload.");
        return Ok(await _technicians.UploadVerificationDocsAsync(files, ct));
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<TechnicianDashboardDto>> Dashboard(CancellationToken ct) => Ok(await _technicians.GetDashboardAsync(ct));

    // ---------------- payout account (the technician's own receiving accounts; never part of the public profile)
    /// <summary>The caller's payout account; <c>configured = false</c> when nothing has been saved yet.</summary>
    [HttpGet("payout-details")]
    public async Task<ActionResult<TechnicianPayoutDetailsDto>> PayoutDetails(CancellationToken ct) => Ok(await _payoutDetails.GetMineAsync(ct));

    /// <summary>Creates or replaces the caller's payout account (InstaPay and/or bank transfer with one preferred method).</summary>
    [HttpPut("payout-details")]
    public async Task<ActionResult<TechnicianPayoutDetailsDto>> UpsertPayoutDetails([FromBody] UpsertTechnicianPayoutDetailsRequest request, CancellationToken ct)
        => Ok(await _payoutDetails.UpsertMineAsync(request, ct));

}

public class VerificationDocsForm
{
    public IFormFile? ProfilePhoto { get; set; }
    public IFormFile? NationalIdFront { get; set; }
    public IFormFile? NationalIdBack { get; set; }
    public List<IFormFile>? Certificates { get; set; }
}
