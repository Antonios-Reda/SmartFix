using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartFix.Infrastructure.Persistence;
using SmartFix.Infrastructure.Persistence.Seed;
using Xunit;

namespace SmartFix.IntegrationTests;

/// <summary>
/// Boots the real API (middleware, auth cookies, CSRF, filters, SignalR registration) against an in-memory SQLite
/// database. SQL Server is not required to run the integration suite. Each factory owns one database.
/// </summary>
public sealed class SmartFixFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@smartfix.test";
    public const string AdminPassword = "Admin-Pass-12345";
    public const string DemoCustomerEmail = "customer@smartfix.test";
    public const string DemoCustomerPassword = "Customer-Pass-12345";
    public const string DemoTechnicianEmail = "tech@smartfix.test";
    public const string DemoTechnicianPassword = "Technician-Pass-12345";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), "smartfix-it", Guid.NewGuid().ToString("N"));

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // exposes the password-reset token in responses (never in production)
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "integration-test-signing-key-0123456789-abcdef",
            ["ConnectionStrings:Default"] = "unused-in-tests",
            ["Database:ApplyMigrationsOnStartup"] = "false",
            ["Database:SeedOnStartup"] = "false",
            ["Storage:RootPath"] = _storageRoot,
            ["Seed:AdminEmail"] = AdminEmail,
            ["Seed:AdminPassword"] = AdminPassword,
            ["Seed:EnableDemoAccounts"] = "true",
            ["Seed:DemoCustomerEmail"] = DemoCustomerEmail,
            ["Seed:DemoCustomerPassword"] = DemoCustomerPassword,
            ["Seed:DemoTechnicianEmail"] = DemoTechnicianEmail,
            ["Seed:DemoTechnicianPassword"] = DemoTechnicianPassword,
            ["Seed:BankName"] = "Test Bank",
            ["Seed:BankAccountName"] = "SmartFix Platform",
            ["Seed:BankAccountNumber"] = "1234567890",
            ["Seed:InstaPayHandle"] = "smartfix@instapay",
            ["RateLimiting:GlobalPerMinute"] = "10000",
            ["RateLimiting:AuthPerMinute"] = "1000",
            ["RateLimiting:ChatPerMinute"] = "1000",
            ["RateLimiting:UploadPerMinute"] = "1000",
            ["RateLimiting:TrackingPerMinute"] = "1000",
            ["Classifier:Provider"] = "None",
            ["Logging:Directory"] = Path.Combine(_storageRoot, "logs"),
        }));
        builder.ConfigureServices(services =>
        {
            foreach (var d in services.Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>) || d.ServiceType == typeof(DbContextOptions)).ToList())
                services.Remove(d);
            // A retrying execution strategy (like SqlServerRetryingExecutionStrategy in production) makes EF Core reject
            // transactions that are not started inside the strategy, so the suite catches that bug class on SQLite.
            services.AddDbContext<AppDbContext>(o => o
                .UseSqlite(_connection, sqlite => sqlite.ExecutionStrategy(deps => new TestRetryingExecutionStrategy(deps)))
                .AddInterceptors(new FaultInjectingCommandInterceptor()));
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
        try { Directory.Delete(_storageRoot, true); } catch { /* best effort */ }
    }

    public async Task<ApiClient> CreateApiClientAsync()
    {
        var http = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        var client = new ApiClient(http);
        await client.EnsureCsrfAsync();
        return client;
    }

    public async Task<ApiClient> LoginAsync(string email, string password, string role)
    {
        var client = await CreateApiClientAsync();
        var response = await client.PostJsonAsync("/api/auth/login", new { email, password, role });
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Login failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return client;
    }

    public async Task<ApiClient> RegisterCustomerAsync(string email, string password = "Customer-Pass-12345", string fullName = "Test Customer")
    {
        var client = await CreateApiClientAsync();
        var response = await client.PostJsonAsync("/api/auth/register/customer", new { fullName, email, password, phone = "01011112222", preferredLanguage = "en" });
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Registration failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return client;
    }

    private static int _techCounter;

    /// <summary>
    /// Registers a brand-new technician (plumbing skill, Al Khusus area), uploads the mandatory verification documents and
    /// approves it through the admin API. Each booking test gets its own technician so active-booking limits never leak
    /// between tests.
    /// </summary>
    public async Task<(ApiClient Client, int Id)> FreshTechnicianAsync(string nickname = "Fresh Plumber", bool approve = true)
    {
        var n = Interlocked.Increment(ref _techCounter);
        var email = $"fresh-tech-{n}-{Guid.NewGuid():N}@example.com";
        var client = await CreateApiClientAsync();
        var catalog = await client.GetJsonAsync<JsonElement>("/api/catalog/services");
        var categoryId = catalog.EnumerateArray().Select(c => c.GetProperty("category")).First(c => c.GetProperty("slug").GetString() == "plumbing").GetProperty("id").GetInt32();
        var (_, _, areaId) = await TestData.PlumbingInKhususAsync(client);
        var response = await client.PostJsonAsync("/api/auth/register/technician", new
        {
            fullName = $"Technician {n}", nickname, email, password = "Technician-Pass-12345", phone = "01222223333", preferredLanguage = "en",
            bio = "Licensed plumber.", yearsOfExperience = 5, skillCategoryIds = new[] { categoryId }, areaIds = new[] { areaId }
        });
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Technician registration failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        var id = (await response.JsonAsync()).GetProperty("id").GetInt32();

        var docs = new MultipartFormDataContent
        {
            { TestData.File(TestData.Jpeg(), "image/jpeg"), "profilePhoto", "me.jpg" },
            { TestData.File(TestData.Jpeg(), "image/jpeg"), "nationalIdFront", "front.jpg" },
            { TestData.File(TestData.Jpeg(), "image/jpeg"), "nationalIdBack", "back.jpg" }
        };
        var upload = await client.PostFormAsync("/api/technicians/me/verification-documents", docs);
        if (!upload.IsSuccessStatusCode) throw new InvalidOperationException($"Verification upload failed: {(int)upload.StatusCode} {await upload.Content.ReadAsStringAsync()}");
        if (approve)
        {
            var admin = await AdminAsync();
            var approved = await admin.PostJsonAsync($"/api/admin/technicians/{id}/approve", new { note = "Documents verified (integration test)." });
            if (!approved.IsSuccessStatusCode) throw new InvalidOperationException($"Approval failed: {(int)approved.StatusCode} {await approved.Content.ReadAsStringAsync()}");
        }
        return (client, id);
    }

    public Task<ApiClient> AdminAsync() => LoginAsync(AdminEmail, AdminPassword, "Admin");
    public Task<ApiClient> DemoCustomerAsync() => LoginAsync(DemoCustomerEmail, DemoCustomerPassword, "Customer");
    public Task<ApiClient> DemoTechnicianAsync() => LoginAsync(DemoTechnicianEmail, DemoTechnicianPassword, "Technician");

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}

/// <summary>HttpClient wrapper that behaves like the browser: cookies jar + CSRF header echo.</summary>
public sealed class ApiClient
{
    public HttpClient Http { get; }
    private string? _csrf;

    public ApiClient(HttpClient http) => Http = http;

    public async Task EnsureCsrfAsync()
    {
        var response = await Http.GetAsync("/api/auth/csrf");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        _csrf = body.GetProperty("token").GetString();
    }

    private void RefreshCsrfFromCookies(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies)) return;
        foreach (var c in cookies)
        {
            if (!c.StartsWith("XSRF-TOKEN=")) continue;
            var value = c["XSRF-TOKEN=".Length..].Split(';')[0];
            if (!string.IsNullOrEmpty(value)) _csrf = Uri.UnescapeDataString(value);
        }
    }

    public HttpRequestMessage Build(HttpMethod method, string url, HttpContent? content = null, string? idempotencyKey = null, bool includeCsrf = true)
    {
        var req = new HttpRequestMessage(method, url) { Content = content };
        if (includeCsrf && _csrf is not null) req.Headers.Add("X-CSRF-Token", _csrf);
        if (idempotencyKey is not null) req.Headers.Add("Idempotency-Key", idempotencyKey);
        req.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue("en"));
        return req;
    }

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        var response = await Http.SendAsync(request);
        RefreshCsrfFromCookies(response);
        return response;
    }

    public Task<HttpResponseMessage> GetAsync(string url) => SendAsync(Build(HttpMethod.Get, url));

    public Task<HttpResponseMessage> PostJsonAsync(string url, object? body, string? idempotencyKey = null, bool includeCsrf = true)
        => SendAsync(Build(HttpMethod.Post, url, body is null ? null : JsonContent.Create(body, options: SmartFixFactory.Json), idempotencyKey, includeCsrf));

    public Task<HttpResponseMessage> PutJsonAsync(string url, object body)
        => SendAsync(Build(HttpMethod.Put, url, JsonContent.Create(body, options: SmartFixFactory.Json)));

    public Task<HttpResponseMessage> DeleteJsonAsync(string url, object body)
        => SendAsync(Build(HttpMethod.Delete, url, JsonContent.Create(body, options: SmartFixFactory.Json)));

    public Task<HttpResponseMessage> PostFormAsync(string url, MultipartFormDataContent form, string? idempotencyKey = null)
        => SendAsync(Build(HttpMethod.Post, url, form, idempotencyKey));

    public async Task<T> GetJsonAsync<T>(string url)
    {
        var response = await GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(SmartFixFactory.Json))!;
    }
}

public static class HttpAssert
{
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<JsonElement>(text, SmartFixFactory.Json);
    }

    public static async Task<string> ErrorCodeAsync(this HttpResponseMessage response)
    {
        var json = await response.JsonAsync();
        return json.TryGetProperty("code", out var code) ? code.GetString() ?? "" : "";
    }

    public static async Task ShouldBeAsync(this HttpResponseMessage response, int status, string? code = null)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True((int)response.StatusCode == status, $"Expected {status} but got {(int)response.StatusCode}: {body}");
        if (code is not null)
        {
            var json = JsonSerializer.Deserialize<JsonElement>(body, SmartFixFactory.Json);
            Assert.Equal(code, json.GetProperty("code").GetString());
        }
    }
}
