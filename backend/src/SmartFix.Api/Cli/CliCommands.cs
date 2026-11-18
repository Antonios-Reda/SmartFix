using SmartFix.Application.Common;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using SmartFix.Infrastructure.Persistence;
using SmartFix.Infrastructure.Persistence.Seed;

namespace SmartFix.Api.Cli;

/// <summary>
/// Operational commands executed with `dotnet run -- &lt;command&gt;` (no web server is started):
///   create-admin --email x --password y [--name "Full Name"]   (password may also come from ADMIN_PASSWORD / stdin)
///   migrate                                                     apply pending EF Core migrations
///   seed                                                        upsert reference data (+ configured accounts)
///   check-gemini                                                print the assistant configuration (no key) and send one probe request
/// </summary>
public static class CliCommands
{
    public static readonly string[] Known = { "create-admin", "migrate", "seed", "check-gemini" };

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        var command = args[0].ToLowerInvariant();
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Cli");
        try
        {
            switch (command)
            {
                case "migrate":
                {
                    var db = sp.GetRequiredService<AppDbContext>();
                    if (sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.IsSqlite)
                    {
                        var created = await db.Database.EnsureCreatedAsync();
                        Console.WriteLine(created ? "SQLite schema created from the model (evaluation mode)." : "SQLite database already exists.");
                        return 0;
                    }
                    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
                    await db.Database.MigrateAsync();
                    Console.WriteLine(pending.Count == 0 ? "Database is up to date." : $"Applied {pending.Count} migration(s): {string.Join(", ", pending)}");
                    return 0;
                }
                case "seed":
                {
                    await sp.GetRequiredService<DbSeeder>().SeedAsync();
                    Console.WriteLine("Seeding completed.");
                    return 0;
                }
                case "create-admin":
                {
                    var email = GetOption(args, "--email") ?? Environment.GetEnvironmentVariable("ADMIN_EMAIL");
                    var password = GetOption(args, "--password") ?? Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
                    var name = GetOption(args, "--name") ?? "Platform Administrator";
                    if (string.IsNullOrWhiteSpace(email)) { Console.Error.WriteLine("Usage: dotnet run -- create-admin --email <email> [--password <password>] [--name <full name>]"); return 2; }
                    if (string.IsNullOrWhiteSpace(password))
                    {
                        Console.Write("Password (min 10 chars, upper/lower/digit/special): ");
                        password = ReadHidden();
                        Console.WriteLine();
                    }
                    var seeder = sp.GetRequiredService<DbSeeder>();
                    var (created, message) = await seeder.CreateAdminAsync(email, password ?? string.Empty, name);
                    Console.WriteLine(message);
                    return created ? 0 : 1;
                }
                case "check-gemini":
                {
                    // Diagnostics for operators: shows what the backend loaded (never the key itself) and tries one request.
                    var gemini = sp.GetRequiredService<IGeminiClient>();
                    var options = sp.GetRequiredService<IOptions<GeminiOptions>>().Value;
                    Console.WriteLine($"Gemini model      : {gemini.ModelName}");
                    Console.WriteLine($"Base URL          : {options.BaseUrl}");
                    Console.WriteLine($"Thinking level    : {(string.IsNullOrWhiteSpace(options.ThinkingLevel) ? "(model default)" : options.ThinkingLevel)}");
                    Console.WriteLine($"Timeout / retries : {options.TimeoutSeconds}s / {options.MaxRetries}");
                    Console.WriteLine($"API key           : {(gemini.IsConfigured ? $"configured ({options.ApiKey!.Trim().Length} characters)" : "NOT configured (Gemini:ApiKey / GEMINI_API_KEY)")}");
                    if (!gemini.IsConfigured)
                    {
                        Console.WriteLine("Result            : FALLBACK MODE — the chatbot answers with a static message until a key is set.");
                        return 3;
                    }
                    var probe = await gemini.ProbeAsync();
                    if (probe.Success)
                    {
                        Console.WriteLine($"Result            : OK in {probe.LatencyMs} ms — reply: {probe.Text?.Trim()}");
                        return 0;
                    }
                    Console.WriteLine($"Result            : FAILED — {probe.Failure} ({AssistantFailureCodes.For(probe.Failure)}) HTTP {probe.HttpStatus?.ToString() ?? "-"}: {probe.Error}");
                    return 1;
                }
                default:
                    Console.Error.WriteLine($"Unknown command '{command}'. Known commands: {string.Join(", ", Known)}");
                    return 2;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Command {Command} failed", command);
            Console.Error.WriteLine($"Command failed: {ex.Message}");
            return 1;
        }
    }

    private static string? GetOption(string[] args, string name)
    {
        for (var i = 1; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    private static string ReadHidden()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? string.Empty;
        var chars = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (chars.Count > 0) chars.RemoveAt(chars.Count - 1); continue; }
            chars.Add(key.KeyChar);
        }
        return new string(chars.ToArray());
    }
}
