using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartFix.Application.Common.Models;
using SmartFix.Domain.Enums;
using SmartFix.Infrastructure.Persistence.Seed;
using Xunit;

namespace SmartFix.IntegrationTests;

/// <summary>
/// Registration and admin creation run inside explicit transactions. The test host uses a retrying execution
/// strategy (like SqlServerRetryingExecutionStrategy in production), so these tests prove the transactional units are
/// executed through the strategy, are atomic (rolled back as a whole), and survive a transient failure.
/// </summary>
[Collection(ApiCollection.Name)]
public class RegistrationTransactionTests
{
    private readonly SmartFixFactory _factory;

    public RegistrationTransactionTests(SmartFixFactory factory) => _factory = factory;

    private static string NewEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.com";

    private async Task<(int Customers, int Technicians, int Admins, int Registry, int RefreshTokens)> RowsForAsync(string email)
    {
        var normalized = EmailNormalizer.Normalize(email);
        return await _factory.WithDbAsync(async db =>
        {
            var customers = await db.Customers.Where(c => c.NormalizedEmail == normalized).Select(c => c.Id).ToListAsync();
            var technicians = await db.Technicians.Where(t => t.NormalizedEmail == normalized).Select(t => t.Id).ToListAsync();
            var admins = await db.Admins.Where(a => a.NormalizedEmail == normalized).Select(a => a.Id).ToListAsync();
            var registry = await db.EmailRegistry.CountAsync(e => e.NormalizedEmail == normalized);
            var tokens = await db.RefreshTokens.CountAsync(t =>
                (t.Role == UserRole.Customer && customers.Contains(t.AccountId))
                || (t.Role == UserRole.Technician && technicians.Contains(t.AccountId))
                || (t.Role == UserRole.Admin && admins.Contains(t.AccountId)));
            return (customers.Count, technicians.Count, admins.Count, registry, tokens);
        });
    }

    private async Task<HttpResponseMessage> RegisterCustomerAsync(ApiClient client, string email, string password = "Customer-Pass-12345")
        => await client.PostJsonAsync("/api/auth/register/customer", new { fullName = "Tx Customer", email, password, phone = "01011112222", preferredLanguage = "en" });

    private static async Task<HttpResponseMessage> RegisterTechnicianAsync(ApiClient client, string email, int[] skillCategoryIds, int[] areaIds)
        => await client.PostJsonAsync("/api/auth/register/technician", new
        {
            fullName = "Tx Technician", nickname = "Tx Tech", email, password = "Technician-Pass-12345", phone = "01222223333", preferredLanguage = "ar",
            bio = "Licensed electrician.", yearsOfExperience = 3, skillCategoryIds, areaIds
        });

    private static async Task<(int CategoryId, int AreaId)> ValidSkillAndAreaAsync(ApiClient client)
    {
        var catalog = await client.GetJsonAsync<JsonElement>("/api/catalog/services");
        var categoryId = catalog.EnumerateArray().Select(c => c.GetProperty("category")).First(c => c.GetProperty("slug").GetString() == "plumbing").GetProperty("id").GetInt32();
        var (_, _, areaId) = await TestData.PlumbingInKhususAsync(client);
        return (categoryId, areaId);
    }

    [Fact]
    public async Task Test_host_uses_a_retrying_execution_strategy_like_sql_server()
    {
        // Guard: if this ever becomes false the suite stops detecting "does not support user-initiated transactions".
        var retries = await _factory.WithDbAsync(db => Task.FromResult(db.Database.CreateExecutionStrategy().RetriesOnFailure));
        Assert.True(retries);
    }

    [Fact]
    public async Task Customer_registration_creates_exactly_one_account_registry_entry_and_session()
    {
        var email = NewEmail("tx-customer");
        var client = await _factory.CreateApiClientAsync();

        var response = await RegisterCustomerAsync(client, email);
        await response.ShouldBeAsync(201);
        Assert.Equal("Customer", (await response.JsonAsync()).GetProperty("role").GetString());

        var rows = await RowsForAsync(email);
        Assert.Equal((1, 0, 0, 1, 1), rows);

        var normalized = EmailNormalizer.Normalize(email);
        var (registryRole, registryAccountId, customerId) = await _factory.WithDbAsync(async db =>
        {
            var entry = await db.EmailRegistry.SingleAsync(e => e.NormalizedEmail == normalized);
            var customer = await db.Customers.SingleAsync(c => c.NormalizedEmail == normalized);
            return (entry.Role, entry.AccountId, customer.Id);
        });
        Assert.Equal(UserRole.Customer, registryRole);
        Assert.Equal(customerId, registryAccountId);

        // The session issued inside the transaction is usable straight away.
        var me = await client.GetAsync("/api/auth/me");
        await me.ShouldBeAsync(200);
    }

    [Fact]
    public async Task Technician_registration_creates_account_skills_areas_registry_entry_and_session()
    {
        var email = NewEmail("tx-technician");
        var client = await _factory.CreateApiClientAsync();
        var (categoryId, areaId) = await ValidSkillAndAreaAsync(client);

        var response = await RegisterTechnicianAsync(client, email, new[] { categoryId }, new[] { areaId });
        await response.ShouldBeAsync(201);

        Assert.Equal((0, 1, 0, 1, 1), await RowsForAsync(email));
        var normalized = EmailNormalizer.Normalize(email);
        var (status, skills, areas) = await _factory.WithDbAsync(async db =>
        {
            var t = await db.Technicians.SingleAsync(x => x.NormalizedEmail == normalized);
            return (t.VerificationStatus,
                await db.TechnicianSkills.CountAsync(s => s.TechnicianId == t.Id && s.ServiceCategoryId == categoryId),
                await db.TechnicianAreas.CountAsync(a => a.TechnicianId == t.Id && a.AreaId == areaId));
        });
        Assert.Equal(VerificationStatus.PendingVerification, status);
        Assert.Equal(1, skills);
        Assert.Equal(1, areas);
    }

    [Fact]
    public async Task Technician_registration_rejects_invalid_skill_or_area_ids_and_persists_nothing()
    {
        var client = await _factory.CreateApiClientAsync();
        var (categoryId, areaId) = await ValidSkillAndAreaAsync(client);

        var badSkillEmail = NewEmail("tx-bad-skill");
        var badSkill = await RegisterTechnicianAsync(client, badSkillEmail, new[] { categoryId, 999_999 }, new[] { areaId });
        await badSkill.ShouldBeAsync(422, "VALIDATION_FAILED");
        Assert.Equal((0, 0, 0, 0, 0), await RowsForAsync(badSkillEmail));

        var badAreaEmail = NewEmail("tx-bad-area");
        var badArea = await RegisterTechnicianAsync(client, badAreaEmail, new[] { categoryId }, new[] { 999_999 });
        await badArea.ShouldBeAsync(422, "VALIDATION_FAILED");
        Assert.Equal((0, 0, 0, 0, 0), await RowsForAsync(badAreaEmail));
    }

    [Fact]
    public async Task Duplicate_email_is_a_conflict_and_never_creates_a_second_account()
    {
        var email = NewEmail("tx-duplicate");
        var first = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email);
        await first.ShouldBeAsync(201);

        var again = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email.ToUpperInvariant());
        await again.ShouldBeAsync(409, "EMAIL_ALREADY_REGISTERED");

        var client = await _factory.CreateApiClientAsync();
        var (categoryId, areaId) = await ValidSkillAndAreaAsync(client);
        var asTechnician = await RegisterTechnicianAsync(client, email, new[] { categoryId }, new[] { areaId });
        await asTechnician.ShouldBeAsync(409, "EMAIL_ALREADY_REGISTERED");

        Assert.Equal((1, 0, 0, 1, 1), await RowsForAsync(email));
    }

    [Fact]
    public async Task Failure_while_saving_the_session_rolls_back_account_and_registry_rows()
    {
        var email = NewEmail("tx-rollback");
        HttpResponseMessage response;
        using (var fault = FaultInjectingCommandInterceptor.FailWhenSqlContains("INSERT INTO \"REFRESH_TOKENS\"", () => new InvalidOperationException("Injected storage failure (test).")))
        {
            response = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email);
            Assert.True(fault.Fired > 0, "the injected failure did not fire");
        }
        await response.ShouldBeAsync(500, "SERVER_ERROR");
        Assert.Equal((0, 0, 0, 0, 0), await RowsForAsync(email));

        // Nothing leaked from the rolled-back attempt: the same address can register normally afterwards.
        var retry = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email);
        await retry.ShouldBeAsync(201);
        Assert.Equal((1, 0, 0, 1, 1), await RowsForAsync(email));
    }

    [Fact]
    public async Task Unrelated_failure_while_saving_the_registry_is_not_reported_as_a_duplicate_email()
    {
        var email = NewEmail("tx-registry-failure");
        HttpResponseMessage response;
        using (var fault = FaultInjectingCommandInterceptor.FailWhenSqlContains("INSERT INTO \"EMAIL_REGISTRY\"", () => new InvalidOperationException("Injected storage failure (test).")))
        {
            response = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email);
            Assert.True(fault.Fired > 0, "the injected failure did not fire");
        }
        // A storage failure must surface as such (previously every DbUpdateException became EMAIL_ALREADY_REGISTERED).
        await response.ShouldBeAsync(500, "SERVER_ERROR");
        Assert.Equal((0, 0, 0, 0, 0), await RowsForAsync(email));
    }

    [Fact]
    public async Task Concurrent_registration_of_the_same_email_is_a_conflict_and_rolls_back_the_account()
    {
        var email = NewEmail("tx-race");
        var normalized = EmailNormalizer.Normalize(email);
        var simulated = 0;
        // Simulate a second request that wins the race: right before our registry insert, another row with the same
        // normalized e-mail appears (same connection and transaction, so it is rolled back together with the test).
        FaultInjectingCommandInterceptor.OnExecuting = command =>
        {
            if (!command.CommandText.Contains("INSERT INTO \"EMAIL_REGISTRY\"", StringComparison.Ordinal)) return;
            if (Interlocked.Exchange(ref simulated, 1) == 1) return;
            using var rival = command.Connection!.CreateCommand();
            rival.Transaction = command.Transaction;
            rival.CommandText = "INSERT INTO \"EMAIL_REGISTRY\" (\"NormalizedEmail\", \"Role\", \"AccountId\", \"CreatedAt\") VALUES ($email, 'Customer', 0, $now)";
            rival.Parameters.Add(new SqliteParameter("$email", normalized));
            rival.Parameters.Add(new SqliteParameter("$now", DateTime.UtcNow.ToString("o")));
            rival.ExecuteNonQuery();
        };
        HttpResponseMessage response;
        try
        {
            response = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email);
        }
        finally
        {
            FaultInjectingCommandInterceptor.OnExecuting = null;
        }
        Assert.Equal(1, simulated);
        await response.ShouldBeAsync(409, "EMAIL_ALREADY_REGISTERED");
        Assert.Equal((0, 0, 0, 0, 0), await RowsForAsync(email));
    }

    [Fact]
    public async Task Transient_database_error_during_registration_is_retried_without_duplicating_rows()
    {
        var email = NewEmail("tx-transient");
        HttpResponseMessage response;
        // SQLITE_BUSY once while saving the refresh token: the strategy rolls back and re-runs the whole unit.
        using (var fault = FaultInjectingCommandInterceptor.FailWhenSqlContains("INSERT INTO \"REFRESH_TOKENS\"", () => new SqliteException("database is locked (injected)", 5), once: true))
        {
            response = await RegisterCustomerAsync(await _factory.CreateApiClientAsync(), email);
            Assert.Equal(1, fault.Fired); // first attempt failed, the strategy re-ran the unit and the second attempt succeeded
        }
        await response.ShouldBeAsync(201);
        Assert.Equal((1, 0, 0, 1, 1), await RowsForAsync(email));
    }

    [Fact]
    public async Task Admin_creation_uses_the_same_transactional_unit_and_rejects_duplicates()
    {
        var email = NewEmail("tx-admin");
        using var scope = _factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<DbSeeder>();

        var (created, message) = await seeder.CreateAdminAsync(email, "Admin-Pass-12345", "Ops Admin");
        Assert.True(created, message);
        Assert.Equal((0, 0, 1, 1, 0), await RowsForAsync(email));

        var (createdAgain, againMessage) = await seeder.CreateAdminAsync(email, "Admin-Pass-12345", "Ops Admin");
        Assert.False(createdAgain);
        Assert.Equal("Email is already registered.", againMessage);
        Assert.Equal((0, 0, 1, 1, 0), await RowsForAsync(email));

        var login = await _factory.LoginAsync(email, "Admin-Pass-12345", "Admin");
        await (await login.GetAsync("/api/auth/me")).ShouldBeAsync(200);
    }
}
