using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Options;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Common;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class AuthService
{
    private readonly IAppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly ICurrentUser _currentUser;
    private readonly IEmailSender _email;
    private readonly ILogger<AuthService> _logger;
    private readonly SecurityOptions _security;
    private readonly JwtOptions _jwt;
    private readonly bool _exposeResetToken;

    public AuthService(IAppDbContext db, IPasswordHasher hasher, ITokenService tokens, ICurrentUser currentUser,
        IEmailSender email, ILogger<AuthService> logger, IOptions<SecurityOptions> security, IOptions<JwtOptions> jwt,
        IHostEnvironmentInfo env)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _currentUser = currentUser;
        _email = email;
        _logger = logger;
        _security = security.Value;
        _jwt = jwt.Value;
        _exposeResetToken = env.IsDevelopment;
    }

    // ------------------------------------------------------------------ registration

    public async Task<AuthSession> RegisterCustomerAsync(RegisterCustomerRequest request, CancellationToken ct = default)
    {
        var normalized = EmailNormalizer.Normalize(request.Email);
        await EnsureEmailAvailableAsync(normalized, ct);

        // Account, e-mail registry entry and the first session are one atomic unit executed through the database
        // execution strategy (required by SqlServerRetryingExecutionStrategy). The delegate can run again after a
        // transient failure, so every entity is created inside it.
        var (customer, session) = await _db.ExecuteInTransactionAsync(async token =>
        {
            var created = new Customer
            {
                FullName = request.FullName.Trim(),
                Email = request.Email.Trim(),
                NormalizedEmail = normalized,
                PasswordHash = _hasher.Hash(request.Password),
                Phone = request.Phone?.Trim(),
                PreferredLanguage = NormalizeLanguage(request.PreferredLanguage)
            };
            _db.Customers.Add(created);
            await _db.SaveChangesAsync(token);
            _db.EmailRegistry.Add(new EmailRegistryEntry { NormalizedEmail = normalized, Role = UserRole.Customer, AccountId = created.Id });
            await SaveRegistryAsync(token);
            return (created, await IssueSessionAsync(created, token));
        }, ct);

        _logger.LogInformation("Customer registered {Email}", EmailNormalizer.Mask(customer.Email));
        return session;
    }

    public async Task<AuthSession> RegisterTechnicianAsync(RegisterTechnicianRequest request, CancellationToken ct = default)
    {
        var normalized = EmailNormalizer.Normalize(request.Email);
        await EnsureEmailAvailableAsync(normalized, ct);

        var skillIds = request.SkillCategoryIds.Distinct().ToArray();
        var areaIds = request.AreaIds.Distinct().ToArray();
        var validSkills = await _db.ServiceCategories.Where(c => skillIds.Contains(c.Id) && c.IsActive).Select(c => c.Id).ToListAsync(ct);
        var validAreas = await _db.Areas.Where(a => areaIds.Contains(a.Id)).Select(a => a.Id).ToListAsync(ct);
        if (validSkills.Count != skillIds.Length) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "One or more skill categories are invalid.");
        if (validAreas.Count != areaIds.Length) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "One or more service areas are invalid.");

        // Same atomic, retriable unit as customer registration (see RegisterCustomerAsync).
        var (technician, session) = await _db.ExecuteInTransactionAsync(async token =>
        {
            var created = new Technician
            {
                FullName = request.FullName.Trim(),
                Nickname = request.Nickname.Trim(),
                Email = request.Email.Trim(),
                NormalizedEmail = normalized,
                PasswordHash = _hasher.Hash(request.Password),
                Phone = request.Phone.Trim(),
                PreferredLanguage = NormalizeLanguage(request.PreferredLanguage),
                Bio = request.Bio?.Trim(),
                YearsOfExperience = request.YearsOfExperience,
                VerificationStatus = VerificationStatus.PendingVerification
            };
            foreach (var id in validSkills) created.Skills.Add(new TechnicianSkill { ServiceCategoryId = id });
            foreach (var id in validAreas) created.Areas.Add(new TechnicianArea { AreaId = id });
            _db.Technicians.Add(created);
            await _db.SaveChangesAsync(token);
            _db.EmailRegistry.Add(new EmailRegistryEntry { NormalizedEmail = normalized, Role = UserRole.Technician, AccountId = created.Id });
            await SaveRegistryAsync(token);
            return (created, await IssueSessionAsync(created, token));
        }, ct);

        _logger.LogInformation("Technician registered {Email}", EmailNormalizer.Mask(technician.Email));
        return session;
    }

    private async Task EnsureEmailAvailableAsync(string normalized, CancellationToken ct)
    {
        if (await _db.EmailRegistry.AnyAsync(e => e.NormalizedEmail == normalized, ct))
            throw new ConflictException(ErrorCodes.EmailAlreadyRegistered, "This email address is already registered.");
    }

    private async Task SaveRegistryAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsEmailRegistryUniqueViolation(ex))
        {
            // Only a concurrent registration of the same address (unique index on EMAIL_REGISTRY.NormalizedEmail) is
            // a duplicate e-mail. Any other database failure propagates unchanged so it is never masked as a 409.
            throw new ConflictException(ErrorCodes.EmailAlreadyRegistered, "This email address is already registered.");
        }
    }

    /// <summary>
    /// True only when the failed save involved an <see cref="EmailRegistryEntry"/> and the provider reported the
    /// unique index on EMAIL_REGISTRY.NormalizedEmail — SQL Server: "Cannot insert duplicate key row in object
    /// 'dbo.EMAIL_REGISTRY' with unique index 'IX_EMAIL_REGISTRY_NormalizedEmail'"; SQLite: "UNIQUE constraint failed:
    /// EMAIL_REGISTRY.NormalizedEmail". The table's other unique index (Role, AccountId) intentionally does not match.
    /// </summary>
    private static bool IsEmailRegistryUniqueViolation(DbUpdateException ex)
    {
        if (!ex.Entries.Any(e => e.Entity is EmailRegistryEntry)) return false;
        for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException)
        {
            var message = inner.Message;
            var uniqueViolation = message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
                                  || message.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase);
            if (uniqueViolation
                && message.Contains("EMAIL_REGISTRY", StringComparison.Ordinal)
                && message.Contains("NormalizedEmail", StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ login / sessions

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var normalized = EmailNormalizer.Normalize(request.Email);
        var account = await FindAccountAsync(request.Role, normalized, ct);

        if (account is null || (account is ISoftDeletable sd && sd.DeletedAt is not null))
        {
            // Burn comparable CPU time to reduce timing-based account enumeration.
            _hasher.Verify(_hasher.Hash("timing-equalizer-placeholder"), request.Password);
            throw new UnauthorizedException(ErrorCodes.InvalidCredentials, "Invalid credentials.");
        }

        if (account.LockoutEndUtc is not null && account.LockoutEndUtc > DateTime.UtcNow)
            throw new DomainException(ErrorCodes.AccountLocked, "Account is temporarily locked. Try again later.", 423);

        if (!_hasher.Verify(account.PasswordHash, request.Password))
        {
            account.FailedLoginAttempts++;
            if (account.FailedLoginAttempts >= _security.MaxFailedLoginAttempts)
            {
                account.LockoutEndUtc = DateTime.UtcNow.AddMinutes(_security.LockoutMinutes);
                account.FailedLoginAttempts = 0;
                _logger.LogWarning("Account locked after repeated failures {Email}", EmailNormalizer.Mask(account.Email));
            }
            await _db.SaveChangesAsync(ct);
            throw new UnauthorizedException(ErrorCodes.InvalidCredentials, "Invalid credentials.");
        }

        if (account.Status == AccountStatus.Blocked)
            throw new DomainException(ErrorCodes.AccountBlocked, "This account has been blocked.", 403);

        account.FailedLoginAttempts = 0;
        account.LockoutEndUtc = null;
        SetLastLogin(account);
        await _db.SaveChangesAsync(ct);
        return await IssueSessionAsync(account, ct);
    }

    public async Task<AuthSession> RefreshAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedException(ErrorCodes.InvalidToken, "Refresh token is missing.");

        var hash = _tokens.HashToken(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) throw new UnauthorizedException(ErrorCodes.InvalidToken, "Invalid refresh token.");

        if (stored.RevokedAt is not null)
        {
            // Reuse of a rotated token => the family is compromised. Revoke everything in the family.
            var family = await _db.RefreshTokens.Where(t => t.FamilyId == stored.FamilyId && t.RevokedAt == null).ToListAsync(ct);
            foreach (var t in family) { t.RevokedAt = DateTime.UtcNow; t.RevokeReason = "reuse-detected"; }
            await _db.SaveChangesAsync(ct);
            _logger.LogWarning("Refresh token reuse detected for {Role} {AccountId}", stored.Role, stored.AccountId);
            throw new UnauthorizedException(ErrorCodes.TokenReuseDetected, "Session invalidated. Please sign in again.");
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
            throw new UnauthorizedException(ErrorCodes.InvalidToken, "Refresh token expired.");

        var account = await FindAccountByIdAsync(stored.Role, stored.AccountId, ct);
        if (account is null || account.Status == AccountStatus.Blocked || (account is ISoftDeletable sd && sd.DeletedAt is not null))
        {
            stored.RevokedAt = DateTime.UtcNow;
            stored.RevokeReason = "account-unavailable";
            await _db.SaveChangesAsync(ct);
            throw new UnauthorizedException(ErrorCodes.AccountBlocked, "Account is not available.");
        }

        // Rotate: revoke the presented token and issue a new one inside the same family.
        var (newToken, newHash, expires) = NewRefreshToken();
        stored.RevokedAt = DateTime.UtcNow;
        stored.RevokeReason = "rotated";
        stored.ReplacedByTokenHash = newHash;
        _db.RefreshTokens.Add(new RefreshToken
        {
            TokenHash = newHash, FamilyId = stored.FamilyId, Role = stored.Role, AccountId = stored.AccountId,
            ExpiresAt = expires, CreatedByIp = _currentUser.IpAddress
        });
        await _db.SaveChangesAsync(ct);

        var (access, accessExpires) = _tokens.CreateAccessToken(account, LanguageOf(account));
        return new AuthSession(ToUserDto(account), access, accessExpires, newToken, expires);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var hash = _tokens.HashToken(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) return;
        var family = await _db.RefreshTokens.Where(t => t.FamilyId == stored.FamilyId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in family) { t.RevokedAt = DateTime.UtcNow; t.RevokeReason = "logout"; }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AuthUserDto> GetCurrentUserAsync(CancellationToken ct = default)
    {
        var account = await FindAccountByIdAsync(_currentUser.Role, _currentUser.Id, ct)
                      ?? throw new UnauthorizedException();
        return ToUserDto(account);
    }

    // ------------------------------------------------------------------ passwords

    public async Task<PasswordResetIssued> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var normalized = EmailNormalizer.Normalize(request.Email);
        var account = await FindAccountAsync(request.Role, normalized, ct);
        // Always respond identically so the endpoint cannot be used to discover accounts.
        if (account is null || (account is ISoftDeletable sd && sd.DeletedAt is not null)) return new PasswordResetIssued(null);

        var previous = await _db.PasswordResetTokens
            .Where(t => t.Role == request.Role && t.AccountId == account.Id && t.UsedAt == null && t.InvalidatedAt == null)
            .ToListAsync(ct);
        foreach (var p in previous) p.InvalidatedAt = DateTime.UtcNow;

        var token = _tokens.GenerateSecureToken();
        _db.PasswordResetTokens.Add(new PasswordResetToken
        {
            Role = request.Role, AccountId = account.Id, TokenHash = _tokens.HashToken(token),
            ExpiresAt = DateTime.UtcNow.AddMinutes(_security.PasswordResetTokenMinutes)
        });
        await _db.SaveChangesAsync(ct);

        var url = $"{_security.PublicBaseUrl.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(token)}";
        await _email.SendPasswordResetAsync(account.Email, url, LanguageOf(account), ct);
        return new PasswordResetIssued(_exposeResetToken ? token : null);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var hash = _tokens.HashToken(request.Token);
        var stored = await _db.PasswordResetTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.UsedAt is not null || stored.InvalidatedAt is not null || stored.ExpiresAt <= DateTime.UtcNow)
            throw new DomainException(ErrorCodes.InvalidToken, "This reset link is invalid or has expired.", 400);

        var account = await FindAccountByIdAsync(stored.Role, stored.AccountId, ct)
                      ?? throw new DomainException(ErrorCodes.InvalidToken, "This reset link is invalid or has expired.", 400);

        account.PasswordHash = _hasher.Hash(request.NewPassword);
        account.PasswordChangedAt = DateTime.UtcNow;
        account.FailedLoginAttempts = 0;
        account.LockoutEndUtc = null;
        stored.UsedAt = DateTime.UtcNow;
        await RevokeAllRefreshTokensAsync(stored.Role, stored.AccountId, "password-reset", ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default)
    {
        var account = await FindAccountByIdAsync(_currentUser.Role, _currentUser.Id, ct) ?? throw new UnauthorizedException();
        if (!_hasher.Verify(account.PasswordHash, request.CurrentPassword))
            throw new UnauthorizedException(ErrorCodes.InvalidCredentials, "Invalid credentials.");
        account.PasswordHash = _hasher.Hash(request.NewPassword);
        account.PasswordChangedAt = DateTime.UtcNow;
        await RevokeAllRefreshTokensAsync(account.Role, account.Id, "password-change", ct);
        await _db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ helpers

    private async Task RevokeAllRefreshTokensAsync(UserRole role, int accountId, string reason, CancellationToken ct)
    {
        var tokens = await _db.RefreshTokens.Where(t => t.Role == role && t.AccountId == accountId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in tokens) { t.RevokedAt = DateTime.UtcNow; t.RevokeReason = reason; }
    }

    private async Task<AuthSession> IssueSessionAsync(IAccount account, CancellationToken ct)
    {
        var (refresh, refreshHash, refreshExpires) = NewRefreshToken();
        _db.RefreshTokens.Add(new RefreshToken
        {
            TokenHash = refreshHash, FamilyId = Guid.NewGuid(), Role = account.Role, AccountId = account.Id,
            ExpiresAt = refreshExpires, CreatedByIp = _currentUser.IpAddress
        });
        await _db.SaveChangesAsync(ct);
        var (access, accessExpires) = _tokens.CreateAccessToken(account, LanguageOf(account));
        return new AuthSession(ToUserDto(account), access, accessExpires, refresh, refreshExpires);
    }

    private (string Token, string Hash, DateTime Expires) NewRefreshToken()
    {
        var token = _tokens.GenerateSecureToken();
        return (token, _tokens.HashToken(token), DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays));
    }

    private static void SetLastLogin(IAccount account)
    {
        switch (account)
        {
            case Customer c: c.LastLoginAt = DateTime.UtcNow; break;
            case Technician t: t.LastLoginAt = DateTime.UtcNow; break;
            case Admin a: a.LastLoginAt = DateTime.UtcNow; break;
        }
    }

    public static string LanguageOf(IAccount account) => account switch
    {
        Customer c => c.PreferredLanguage,
        Technician t => t.PreferredLanguage,
        _ => "en"
    };

    public static string NormalizeLanguage(string? lang) => lang?.Trim().ToLowerInvariant() == "en" ? "en" : "ar";

    public static AuthUserDto ToUserDto(IAccount account) => account switch
    {
        Customer c => new AuthUserDto(c.Id, UserRole.Customer, c.Email, c.FullName, c.PreferredLanguage, null, null, false),
        Technician t => new AuthUserDto(t.Id, UserRole.Technician, t.Email, t.FullName, t.PreferredLanguage, t.Nickname, t.VerificationStatus, t.ProfilePhotoPath is not null),
        Admin a => new AuthUserDto(a.Id, UserRole.Admin, a.Email, a.FullName, "en", null, null, false),
        _ => throw new InvalidOperationException("Unknown account type")
    };

    private async Task<IAccount?> FindAccountAsync(UserRole role, string normalizedEmail, CancellationToken ct) => role switch
    {
        UserRole.Customer => await _db.Customers.FirstOrDefaultAsync(c => c.NormalizedEmail == normalizedEmail, ct),
        UserRole.Technician => await _db.Technicians.FirstOrDefaultAsync(t => t.NormalizedEmail == normalizedEmail, ct),
        UserRole.Admin => await _db.Admins.FirstOrDefaultAsync(a => a.NormalizedEmail == normalizedEmail, ct),
        _ => null
    };

    public async Task<IAccount?> FindAccountByIdAsync(UserRole role, int id, CancellationToken ct) => role switch
    {
        UserRole.Customer => await _db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct),
        UserRole.Technician => await _db.Technicians.FirstOrDefaultAsync(t => t.Id == id, ct),
        UserRole.Admin => await _db.Admins.FirstOrDefaultAsync(a => a.Id == id, ct),
        _ => null
    };
}

/// <summary>Minimal environment info so the Application layer does not depend on Microsoft.Extensions.Hosting.</summary>
public interface IHostEnvironmentInfo
{
    bool IsDevelopment { get; }
}
