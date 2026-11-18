using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Options;
using SmartFix.Application.Common.Persistence;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Seed;

/// <summary>
/// Idempotent seeding: safe to run on every startup. Reference data (locations, catalog, settings) is upserted by
/// natural keys; accounts are created only when the corresponding credentials are supplied via configuration.
/// </summary>
public class DbSeeder
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly SeedOptions _options;
    private readonly ILogger<DbSeeder> _logger;

    public DbSeeder(AppDbContext db, IPasswordHasher hasher, IOptions<SeedOptions> options, ILogger<DbSeeder> logger)
    {
        _db = db;
        _hasher = hasher;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedLocationsAsync(ct);
        await SeedCatalogAsync(ct);
        await SeedSettingsAsync(ct);
        await SeedAdminFromConfigurationAsync(ct);
        if (_options.EnableDemoAccounts) await SeedDemoAccountsAsync(ct);
    }

    private async Task SeedLocationsAsync(CancellationToken ct)
    {
        var existing = await _db.Governorates.Include(g => g.Areas).ToDictionaryAsync(g => g.Code, ct);
        foreach (var gov in EgyptLocations.Governorates)
        {
            if (!existing.TryGetValue(gov.Code, out var entity))
            {
                entity = new Governorate { Code = gov.Code, NameAr = gov.NameAr, NameEn = gov.NameEn };
                _db.Governorates.Add(entity);
            }
            foreach (var (ar, en) in gov.Areas)
            {
                if (entity.Areas.All(a => a.NameEn != en))
                    entity.Areas.Add(new Area { NameAr = ar, NameEn = en });
            }
        }
        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedCatalogAsync(CancellationToken ct)
    {
        var existing = await _db.ServiceCategories.Include(c => c.Services).ToDictionaryAsync(c => c.Slug, ct);
        foreach (var cat in CatalogSeedData.Categories)
        {
            if (!existing.TryGetValue(cat.Slug, out var entity))
            {
                entity = new ServiceCategory { Slug = cat.Slug, NameAr = cat.NameAr, NameEn = cat.NameEn, DescriptionAr = cat.DescAr, DescriptionEn = cat.DescEn, IconKey = cat.Icon, SortOrder = cat.Order };
                _db.ServiceCategories.Add(entity);
            }
            foreach (var svc in cat.Services)
            {
                if (entity.Services.All(s => s.NameEn != svc.NameEn))
                    entity.Services.Add(new Service { NameAr = svc.NameAr, NameEn = svc.NameEn, DescriptionAr = svc.DescAr, DescriptionEn = svc.DescEn, PricingUnit = svc.Unit, BasePrice = svc.Price, Currency = "EGP" });
            }
        }
        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedSettingsAsync(CancellationToken ct)
    {
        var defaults = new Dictionary<string, (string Value, string Description)>
        {
            [SettingKeys.CommissionRate] = (_options.CommissionRate.ToString(CultureInfo.InvariantCulture), "Platform commission rate applied to the booking total (0.10 = 10%)."),
            [SettingKeys.UrgentSurchargeRate] = (_options.UrgentSurchargeRate.ToString(CultureInfo.InvariantCulture), "Surcharge rate for urgent requests (technician within 1 hour)."),
            [SettingKeys.MaxActiveBookingsPerTechnician] = (_options.MaxActiveBookingsPerTechnician.ToString(CultureInfo.InvariantCulture), "Maximum concurrent active bookings per technician."),
            [SettingKeys.EtaAverageSpeedKmh] = (_options.EtaAverageSpeedKmh.ToString(CultureInfo.InvariantCulture), "Average speed (km/h) used to estimate technician arrival time."),
            [SettingKeys.MaxQuantity] = (_options.MaxQuantity.ToString(CultureInfo.InvariantCulture), "Maximum quantity accepted on a service request."),
            [SettingKeys.BankName] = (_options.BankName ?? string.Empty, "Platform bank name shown for bank transfers."),
            [SettingKeys.BankAccountName] = (_options.BankAccountName ?? string.Empty, "Platform bank account holder name."),
            [SettingKeys.BankAccountNumber] = (_options.BankAccountNumber ?? string.Empty, "Platform bank account number."),
            [SettingKeys.BankIban] = (_options.BankIban ?? string.Empty, "Platform IBAN."),
            [SettingKeys.BankInstructions] = (_options.BankInstructions ?? string.Empty, "Free-text instructions shown with the bank transfer details."),
            [SettingKeys.InstaPayHandle] = (_options.InstaPayHandle ?? string.Empty, "Platform InstaPay handle / address."),
            [SettingKeys.InstaPayMobile] = (_options.InstaPayMobile ?? string.Empty, "Platform InstaPay mobile number."),
            [SettingKeys.InstaPayAccountName] = (_options.InstaPayAccountName ?? string.Empty, "Platform InstaPay account holder name."),
            [SettingKeys.InstaPayInstructions] = (_options.InstaPayInstructions ?? string.Empty, "Free-text instructions shown with the InstaPay details."),
        };
        var existing = await _db.PlatformSettings.Select(s => s.Key).ToListAsync(ct);
        foreach (var (key, (value, description)) in defaults)
        {
            if (existing.Contains(key)) continue;
            _db.PlatformSettings.Add(new PlatformSetting { Key = key, Value = value, Description = description });
        }
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>First-run administrator from ADMIN_EMAIL / ADMIN_PASSWORD (never hard-coded).</summary>
    private async Task SeedAdminFromConfigurationAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.AdminEmail) || string.IsNullOrWhiteSpace(_options.AdminPassword)) return;
        if (await _db.Admins.AnyAsync(ct)) return; // only used for the very first administrator
        await CreateAdminAsync(_options.AdminEmail, _options.AdminPassword, _options.AdminFullName ?? "Platform Administrator", ct);
    }

    public async Task<(bool Created, string Message)> CreateAdminAsync(string email, string password, string fullName, CancellationToken ct = default)
    {
        var violations = SmartFix.Domain.Services.PasswordPolicy.Violations(password);
        if (violations.Count > 0) return (false, $"Password does not meet the policy (min {SmartFix.Domain.Services.PasswordPolicy.MinLength} chars, upper, lower, digit, special): {string.Join(", ", violations)}.");
        var normalized = EmailNormalizer.Normalize(email);
        if (await _db.EmailRegistry.AnyAsync(e => e.NormalizedEmail == normalized, ct)) return (false, "Email is already registered.");
        // Account + registry entry as one atomic unit, executed through the execution strategy (see TransactionExtensions).
        await _db.ExecuteInTransactionAsync(async token =>
        {
            var admin = new Admin { Email = email.Trim(), NormalizedEmail = normalized, FullName = fullName, PasswordHash = _hasher.Hash(password) };
            _db.Admins.Add(admin);
            await _db.SaveChangesAsync(token);
            _db.EmailRegistry.Add(new EmailRegistryEntry { NormalizedEmail = normalized, Role = UserRole.Admin, AccountId = admin.Id });
            await _db.SaveChangesAsync(token);
        }, ct);
        _logger.LogInformation("Administrator account created for {Email}", EmailNormalizer.Mask(email));
        return (true, "Administrator created.");
    }

    /// <summary>Development-only demo accounts; credentials come from DEMO_* environment variables.</summary>
    private async Task SeedDemoAccountsAsync(CancellationToken ct)
    {
        // Demo credentials must satisfy the same password policy as real accounts.
        foreach (var (label, pw) in new[] { ("DEMO_CUSTOMER_PASSWORD", _options.DemoCustomerPassword), ("DEMO_TECHNICIAN_PASSWORD", _options.DemoTechnicianPassword) })
        {
            if (!string.IsNullOrWhiteSpace(pw) && !SmartFix.Domain.Services.PasswordPolicy.IsValid(pw))
            {
                _logger.LogWarning("{Variable} does not meet the password policy (min 10 chars, upper, lower, digit, special); the demo account is not created.", label);
                return;
            }
        }
        if (!string.IsNullOrWhiteSpace(_options.DemoCustomerEmail) && !string.IsNullOrWhiteSpace(_options.DemoCustomerPassword))
        {
            var normalized = EmailNormalizer.Normalize(_options.DemoCustomerEmail);
            if (!await _db.EmailRegistry.AnyAsync(e => e.NormalizedEmail == normalized, ct))
            {
                var cairo = await _db.Governorates.Include(g => g.Areas).FirstAsync(g => g.Code == "QLY", ct);
                var customer = new Customer
                {
                    FullName = "Demo Customer", Email = _options.DemoCustomerEmail.Trim(), NormalizedEmail = normalized, PasswordHash = _hasher.Hash(_options.DemoCustomerPassword),
                    Phone = "01000000001", PreferredLanguage = "ar", GovernorateId = cairo.Id, AreaId = cairo.Areas.First(a => a.NameEn == "Al Khusus").Id, Address = "Demo street 1"
                };
                _db.Customers.Add(customer);
                await _db.SaveChangesAsync(ct);
                _db.EmailRegistry.Add(new EmailRegistryEntry { NormalizedEmail = normalized, Role = UserRole.Customer, AccountId = customer.Id });
                await _db.SaveChangesAsync(ct);
            }
        }

        if (!string.IsNullOrWhiteSpace(_options.DemoTechnicianEmail) && !string.IsNullOrWhiteSpace(_options.DemoTechnicianPassword))
        {
            var normalized = EmailNormalizer.Normalize(_options.DemoTechnicianEmail);
            if (!await _db.EmailRegistry.AnyAsync(e => e.NormalizedEmail == normalized, ct))
            {
                var qly = await _db.Governorates.Include(g => g.Areas).FirstAsync(g => g.Code == "QLY", ct);
                var cai = await _db.Governorates.Include(g => g.Areas).FirstAsync(g => g.Code == "CAI", ct);
                var categories = await _db.ServiceCategories.Where(c => c.Slug == "plumbing" || c.Slug == "electricity" || c.Slug == "ac-refrigeration").ToListAsync(ct);
                var tech = new Technician
                {
                    FullName = "Demo Technician", Nickname = "Ahmed the Plumber", Email = _options.DemoTechnicianEmail.Trim(), NormalizedEmail = normalized,
                    PasswordHash = _hasher.Hash(_options.DemoTechnicianPassword), Phone = "01000000002", PreferredLanguage = "ar", YearsOfExperience = 7,
                    Bio = "Demo technician account (verified) for local development.", VerificationStatus = VerificationStatus.Verified, VerifiedAt = DateTime.UtcNow
                };
                foreach (var c in categories) tech.Skills.Add(new TechnicianSkill { ServiceCategoryId = c.Id });
                foreach (var a in qly.Areas.Where(a => a.NameEn is "Al Khusus" or "Shubra El Kheima" or "El Khanka" or "Qalyub")) tech.Areas.Add(new TechnicianArea { AreaId = a.Id });
                foreach (var a in cai.Areas.Where(a => a.NameEn is "Nasr City" or "Heliopolis" or "Ain Shams" or "El Marg")) tech.Areas.Add(new TechnicianArea { AreaId = a.Id });
                for (var d = 0; d < 7; d++) tech.AvailabilitySlots.Add(new AvailabilitySlot { DayOfWeek = d, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(21) });
                _db.Technicians.Add(tech);
                await _db.SaveChangesAsync(ct);
                _db.EmailRegistry.Add(new EmailRegistryEntry { NormalizedEmail = normalized, Role = UserRole.Technician, AccountId = tech.Id });
                await _db.SaveChangesAsync(ct);
            }
        }
    }
}
