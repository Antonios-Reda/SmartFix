using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

/// <summary>
/// Runs the pluggable classifier over a service request description and stores the result in AI_ANALYSES.
/// The analysis is advisory only: it never changes prices or assigns technicians.
/// </summary>
public class AiAnalysisService
{
    private readonly IAppDbContext _db;
    private readonly IServiceClassifier _classifier;
    private readonly ILogger<AiAnalysisService> _logger;

    public AiAnalysisService(IAppDbContext db, IServiceClassifier classifier, ILogger<AiAnalysisService> logger)
    {
        _db = db;
        _classifier = classifier;
        _logger = logger;
    }

    public async Task<AiAnalysisDto?> AnalyzeAsync(int requestId, CancellationToken ct = default)
    {
        var request = await _db.ServiceRequests.Include(r => r.Customer).FirstOrDefaultAsync(r => r.Id == requestId, ct)
                      ?? throw new NotFoundException("ServiceRequest", requestId);
        var categories = await _db.ServiceCategories.AsNoTracking().Where(c => c.IsActive)
            .Select(c => new CategoryOption(c.Id, c.Slug, c.NameAr, c.NameEn)).ToListAsync(ct);

        var existing = await _db.AiAnalyses.FirstOrDefaultAsync(a => a.ServiceRequestId == requestId, ct);
        var analysis = existing ?? new AiAnalysis { ServiceRequestId = requestId };
        if (existing is null) _db.AiAnalyses.Add(analysis);

        ClassificationResult? result = null;
        try
        {
            // Only the problem description is sent to the model: no names, phones, addresses or IDs.
            result = await _classifier.ClassifyAsync(request.Description, request.Customer.PreferredLanguage, categories, ct);
            analysis.Status = result is null ? AiAnalysisStatus.Unavailable : AiAnalysisStatus.Completed;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Classifier failed for request {RequestId}", requestId);
            analysis.Status = AiAnalysisStatus.Failed;
        }

        analysis.Provider = _classifier.ProviderName;
        analysis.CreatedAt = DateTime.UtcNow;
        if (result is not null)
        {
            // Validate the predicted category against the live catalog; unknown labels are discarded.
            var match = categories.FirstOrDefault(c => string.Equals(c.Slug, result.Category, StringComparison.OrdinalIgnoreCase));
            analysis.PredictedCategory = match?.Slug;
            analysis.PredictedCategoryId = match?.Id;
            analysis.Confidence = match is null ? 0 : Math.Clamp(result.Confidence, 0, 1);
            analysis.AiSummary = Truncate(result.Summary, 1000);
            analysis.ClarificationAnswers = result.ClarifyingQuestions is { Count: > 0 }
                ? JsonSerializer.Serialize(result.ClarifyingQuestions.Take(2).Select(q => Truncate(q, 300)))
                : null;
            analysis.ModelVersion = result.ModelVersion;
        }
        else
        {
            analysis.PredictedCategory = null;
            analysis.PredictedCategoryId = null;
            analysis.Confidence = 0;
            analysis.AiSummary = null;
            analysis.ClarificationAnswers = null;
            analysis.ModelVersion = "unavailable";
        }
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(analysis, request.CategoryId, ct);
    }

    public async Task<AiAnalysisDto?> ToDtoAsync(AiAnalysis? a, int selectedCategoryId, CancellationToken ct = default)
    {
        if (a is null) return null;
        string? nameAr = null, nameEn = null;
        if (a.PredictedCategoryId is not null)
        {
            var c = await _db.ServiceCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == a.PredictedCategoryId, ct);
            nameAr = c?.NameAr; nameEn = c?.NameEn;
        }
        IReadOnlyList<string> questions = Array.Empty<string>();
        if (!string.IsNullOrWhiteSpace(a.ClarificationAnswers))
        {
            try { questions = JsonSerializer.Deserialize<List<string>>(a.ClarificationAnswers) ?? new List<string>(); }
            catch (JsonException) { questions = Array.Empty<string>(); }
        }
        return new AiAnalysisDto(a.Status, a.PredictedCategory, a.PredictedCategoryId, nameAr, nameEn, a.Confidence, questions, a.AiSummary,
            a.ModelVersion, a.Provider, a.PredictedCategoryId == selectedCategoryId, a.CreatedAt);
    }

    private static string? Truncate(string? s, int max) => string.IsNullOrEmpty(s) ? s : s.Length <= max ? s : s[..max];
}
