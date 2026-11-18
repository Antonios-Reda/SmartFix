using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Domain.Enums;
using SmartFix.Infrastructure.Persistence;
using SmartFix.Infrastructure.Services;
using Xunit;

namespace SmartFix.UnitTests;

public class AuditLoggerTests
{
    private sealed class FakeUser : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int Id => 7;
        public UserRole Role => UserRole.Admin;
        public string? Email => "admin@example.com";
        public string Language => "en";
        public string? IpAddress => "127.0.0.1";
        public string? CorrelationId => "abc";
    }

    [Fact]
    public async Task Secrets_and_national_ids_are_redacted_and_email_is_masked()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var logger = new AuditLogger(db, new FakeUser());
        await logger.LogAsync("technician.approve", "Technician", 5, new { note = "ok", password = "hunter2", nationalId = "29001011234567", nested = new { apiKey = "k", fine = 1 } });
        await db.SaveChangesAsync();

        var entry = Assert.Single(await db.AuditLogs.ToListAsync());
        Assert.Equal("a***@example.com", entry.AdminEmail);
        Assert.Equal(7, entry.AdminId);
        using var doc = JsonDocument.Parse(entry.MetadataJson!);
        Assert.Equal("ok", doc.RootElement.GetProperty("note").GetString());
        Assert.Equal("[redacted]", doc.RootElement.GetProperty("password").GetString());
        Assert.Equal("[redacted]", doc.RootElement.GetProperty("nationalId").GetString());
        Assert.Equal("[redacted]", doc.RootElement.GetProperty("nested").GetProperty("apiKey").GetString());
        Assert.Equal(1, doc.RootElement.GetProperty("nested").GetProperty("fine").GetInt32());
        Assert.Equal("5", entry.EntityId);
        Assert.Equal("abc", entry.CorrelationId);
    }
}
