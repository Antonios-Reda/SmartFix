using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public interface IPlatformSettingsProvider
{
    Task<PlatformSettingsSnapshot> GetAsync(CancellationToken ct = default);
    void Invalidate();
}

/// <summary>
/// PLATFORM_SETTINGS is a key/value table. Values are read through a 30 s cache (invalidated on every update) and
/// written atomically; the commission rate is only ever read when a booking is created (it is frozen on the booking),
/// so changing it never alters existing bookings.
/// </summary>
public class PlatformSettingsService : IPlatformSettingsProvider
{
    private const string CacheKey = "platform-settings";
    private readonly IAppDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly IAuditLogger _audit;

    public PlatformSettingsService(IAppDbContext db, IMemoryCache cache, IAuditLogger audit)
    {
        _db = db;
        _cache = cache;
        _audit = audit;
    }

    public async Task<PlatformSettingsSnapshot> GetAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey, out PlatformSettingsSnapshot? cached) && cached is not null) return cached;
        var rows = await _db.PlatformSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var snapshot = Build(rows);
        _cache.Set(CacheKey, snapshot, TimeSpan.FromSeconds(30));
        return snapshot;
    }

    public static PlatformSettingsSnapshot Build(IDictionary<string, string> rows) => new(
        Dec(rows, SettingKeys.CommissionRate, 0.10m),
        Dec(rows, SettingKeys.UrgentSurchargeRate, 0.10m),
        Int(rows, SettingKeys.MaxActiveBookingsPerTechnician, 3),
        Dbl(rows, SettingKeys.EtaAverageSpeedKmh, 30),
        Dec(rows, SettingKeys.MaxQuantity, 1000m),
        Str(rows, SettingKeys.BankName), Str(rows, SettingKeys.BankAccountName), Str(rows, SettingKeys.BankAccountNumber),
        Str(rows, SettingKeys.BankIban), Str(rows, SettingKeys.BankInstructions),
        Str(rows, SettingKeys.InstaPayHandle), Str(rows, SettingKeys.InstaPayMobile), Str(rows, SettingKeys.InstaPayAccountName), Str(rows, SettingKeys.InstaPayInstructions));

    public void Invalidate() => _cache.Remove(CacheKey);

    public async Task<PlatformSettingsDto> GetDtoAsync(CancellationToken ct = default)
    {
        var s = await GetAsync(ct);
        var updatedAt = await _db.PlatformSettings.AsNoTracking().MaxAsync(x => (DateTime?)x.UpdatedAt, ct);
        return ToDto(s, updatedAt);
    }

    private static PlatformSettingsDto ToDto(PlatformSettingsSnapshot s, DateTime? updatedAt) => new(
        s.CommissionRate, s.UrgentSurchargeRate, s.MaxActiveBookingsPerTechnician, s.EtaAverageSpeedKmh, s.MaxQuantity,
        s.BankName, s.BankAccountName, s.BankAccountNumber, s.BankIban, s.BankInstructions,
        s.InstaPayHandle, s.InstaPayMobile, s.InstaPayAccountName, s.InstaPayInstructions,
        s.BankConfigured, s.InstaPayConfigured, updatedAt);

    public async Task<PlatformSettingsDto> UpdateAsync(UpdatePlatformSettingsRequest request, int adminId, CancellationToken ct = default)
    {
        Validate(request);

        var values = new Dictionary<string, string>
        {
            [SettingKeys.CommissionRate] = request.CommissionRate.ToString(CultureInfo.InvariantCulture),
            [SettingKeys.UrgentSurchargeRate] = request.UrgentSurchargeRate.ToString(CultureInfo.InvariantCulture),
            [SettingKeys.MaxActiveBookingsPerTechnician] = request.MaxActiveBookingsPerTechnician.ToString(CultureInfo.InvariantCulture),
            [SettingKeys.EtaAverageSpeedKmh] = request.EtaAverageSpeedKmh.ToString(CultureInfo.InvariantCulture),
            [SettingKeys.MaxQuantity] = request.MaxQuantity.ToString(CultureInfo.InvariantCulture),
            [SettingKeys.BankName] = Clean(request.BankName),
            [SettingKeys.BankAccountName] = Clean(request.BankAccountName),
            [SettingKeys.BankAccountNumber] = Clean(request.BankAccountNumber),
            [SettingKeys.BankIban] = Clean(request.BankIban).Replace(" ", string.Empty).ToUpperInvariant(),
            [SettingKeys.BankInstructions] = Clean(request.BankInstructions),
            [SettingKeys.InstaPayHandle] = Clean(request.InstaPayHandle),
            [SettingKeys.InstaPayMobile] = Clean(request.InstaPayMobile),
            [SettingKeys.InstaPayAccountName] = Clean(request.InstaPayAccountName),
            [SettingKeys.InstaPayInstructions] = Clean(request.InstaPayInstructions),
        };

        var previous = await GetAsync(ct);
        var changed = new List<string>();
        await _db.ExecuteInTransactionAsync(async token =>
        {
            changed.Clear();
            var existing = await _db.PlatformSettings.ToListAsync(token);
            foreach (var (key, value) in values)
            {
                var row = existing.FirstOrDefault(r => r.Key == key);
                if (row is null)
                {
                    _db.PlatformSettings.Add(new PlatformSetting { Key = key, Value = value, UpdatedByAdminId = adminId });
                    changed.Add(key);
                }
                else if (row.Value != value)
                {
                    row.Value = value;
                    row.UpdatedAt = DateTime.UtcNow;
                    row.UpdatedByAdminId = adminId;
                    changed.Add(key);
                }
            }
            await _db.SaveChangesAsync(token);
            if (changed.Count > 0)
            {
                // Financial settings are audited with their old/new values; account identifiers are masked.
                await _audit.LogAsync("settings.updated", "PlatformSettings", null, new
                {
                    changedKeys = changed,
                    commissionRate = changed.Contains(SettingKeys.CommissionRate) ? new { from = previous.CommissionRate, to = request.CommissionRate } : null,
                    bankAccountNumber = changed.Contains(SettingKeys.BankAccountNumber) ? new { from = Mask(previous.BankAccountNumber), to = Mask(request.BankAccountNumber) } : null,
                    bankIban = changed.Contains(SettingKeys.BankIban) ? new { from = Mask(previous.BankIban), to = Mask(values[SettingKeys.BankIban]) } : null,
                    instaPayHandle = changed.Contains(SettingKeys.InstaPayHandle) ? new { from = Mask(previous.InstaPayHandle), to = Mask(request.InstaPayHandle) } : null,
                    instaPayMobile = changed.Contains(SettingKeys.InstaPayMobile) ? new { from = Mask(previous.InstaPayMobile), to = Mask(request.InstaPayMobile) } : null,
                }, token);
                await _db.SaveChangesAsync(token);
            }
        }, ct);
        Invalidate();
        return await GetDtoAsync(ct);
    }

    private static void Validate(UpdatePlatformSettingsRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.CommissionRate is < 0 or > 0.5m) errors["commissionRate"] = new[] { "OUT_OF_RANGE" };
        if (decimal.Round(request.CommissionRate, 4) != request.CommissionRate) errors["commissionRate"] = new[] { "TOO_MANY_DECIMALS" };
        if (request.UrgentSurchargeRate is < 0 or > 1m) errors["urgentSurchargeRate"] = new[] { "OUT_OF_RANGE" };
        if (request.MaxActiveBookingsPerTechnician is < 1 or > 20) errors["maxActiveBookingsPerTechnician"] = new[] { "OUT_OF_RANGE" };
        if (request.EtaAverageSpeedKmh is < 5 or > 120) errors["etaAverageSpeedKmh"] = new[] { "OUT_OF_RANGE" };
        if (request.MaxQuantity is < 1 or > 100000) errors["maxQuantity"] = new[] { "OUT_OF_RANGE" };

        var iban = Clean(request.BankIban).Replace(" ", string.Empty);
        if (iban.Length > 0 && (iban.Length is < 15 or > 34 || !iban.All(char.IsLetterOrDigit) || !char.IsLetter(iban[0]) || !char.IsLetter(iban[1])))
            errors["bankIban"] = new[] { "INVALID_IBAN" };
        var account = Clean(request.BankAccountNumber);
        if (account.Length > 0 && (account.Length < 6 || !account.All(c => char.IsDigit(c) || c is '-' or ' ')))
            errors["bankAccountNumber"] = new[] { "INVALID_ACCOUNT_NUMBER" };
        var mobile = Clean(request.InstaPayMobile);
        if (mobile.Length > 0 && !Validators.Rules.Phone().IsMatch(mobile))
            errors["instaPayMobile"] = new[] { "INVALID_PHONE" };
        var handle = Clean(request.InstaPayHandle);
        if (handle.Length > 0 && (handle.Length < 3 || handle.Any(char.IsWhiteSpace)))
            errors["instaPayHandle"] = new[] { "INVALID_INSTAPAY_HANDLE" };

        // A partially filled bank section is a configuration error: either enough to pay, or nothing.
        var bankAny = Clean(request.BankName).Length > 0 || Clean(request.BankAccountName).Length > 0 || account.Length > 0 || iban.Length > 0;
        if (bankAny && (Clean(request.BankName).Length == 0 || Clean(request.BankAccountName).Length == 0)) errors["bankName"] = new[] { "BANK_DETAILS_INCOMPLETE" };
        if (bankAny && account.Length == 0 && iban.Length == 0) errors["bankAccountNumber"] = new[] { "BANK_DETAILS_INCOMPLETE" };

        if (errors.Count > 0) throw new ValidationFailedException(errors);
    }

    private static string Clean(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();

    private static string? Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim();
        return v.Length <= 4 ? new string('*', v.Length) : new string('*', v.Length - 4) + v[^4..];
    }

    private static decimal Dec(IDictionary<string, string> rows, string key, decimal fallback) =>
        rows.TryGetValue(key, out var v) && decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : fallback;
    private static int Int(IDictionary<string, string> rows, string key, int fallback) =>
        rows.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : fallback;
    private static double Dbl(IDictionary<string, string> rows, string key, double fallback) =>
        rows.TryGetValue(key, out var v) && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : fallback;
    private static string? Str(IDictionary<string, string> rows, string key) =>
        rows.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
}
