using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using SmartFix.Domain.Enums;
using SmartFix.Infrastructure.Persistence;
using SmartFix.Infrastructure.Persistence.Migrations;
using Xunit;

namespace SmartFix.IntegrationTests;

/// <summary>Runs only when a SQL Server connection string is provided (the migrations are SQL Server specific).</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string Variable = "SMARTFIX_TEST_SQLSERVER";
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"Set {Variable} to a SQL Server connection string to run the real migration test.";
    }
}

/// <summary>
/// The EF Core migrations target SQL Server (SQLite evaluation mode uses EnsureCreated). Two levels of verification:
///   1. the legacy status mapping statements embedded in <c>PaymentRedesign</c> are executed verbatim against SQLite
///      tables shaped like the old schema — this proves the mapping logic without pretending SQL Server ran;
///   2. the full InitialCreate → PaymentRedesign upgrade runs against a real SQL Server when SMARTFIX_TEST_SQLSERVER is set.
/// </summary>
public class MigrationTests
{
    private static IReadOnlyList<string> UpSqlStatements()
    {
        var migration = new PaymentRedesign();
        return migration.UpOperations.OfType<SqlOperation>().Select(o => o.Sql).ToList();
    }

    [Fact]
    public void PaymentRedesign_contains_the_documented_schema_changes()
    {
        var migration = new PaymentRedesign();
        var created = migration.UpOperations.OfType<CreateTableOperation>().Select(t => t.Name).ToList();
        Assert.Equal(new[] { "COMMISSION_DEBTS", "COMMISSION_SETTLEMENTS", "COMMISSION_SETTLEMENT_ALLOCATIONS" }, created.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        var addedColumns = migration.UpOperations.OfType<AddColumnOperation>().Select(c => $"{c.Table}.{c.Name}").ToList();
        Assert.Contains("PAYMENTS.CashReceivedAt", addedColumns);
        Assert.Contains("PAYMENTS.CashReceivedByTechnicianId", addedColumns);
        Assert.Contains("PAYOUTS.AvailableAt", addedColumns);
        Assert.Contains("PAYOUTS.Method", addedColumns);
        Assert.DoesNotContain(migration.UpOperations, o => o is DropTableOperation or DropColumnOperation); // non-destructive
        var checks = migration.UpOperations.OfType<AddCheckConstraintOperation>().ToDictionary(c => c.Name, c => c.Sql);
        Assert.Equal("[Status] IN ('PENDING_PAYMENT', 'AWAITING_VERIFICATION', 'PAID', 'REJECTED')", checks["CK_PAYMENTS_Status"]);
        Assert.Equal("[Status] IN ('PENDING', 'PAID', 'AVAILABLE')", checks["CK_PAYOUTS_Status"]);
        Assert.Contains("'CashConfirmedByCustomer'", checks["CK_NOTIFICATIONS_Type"]); // legacy history stays valid
        // the data mapping runs after the old constraints are dropped and before the new ones are added
        var ops = migration.UpOperations.ToList();
        var firstSql = ops.FindIndex(o => o is SqlOperation);
        Assert.True(ops.FindLastIndex(o => o is DropCheckConstraintOperation) < firstSql);
        Assert.True(firstSql < ops.FindIndex(o => o is AddCheckConstraintOperation));
        // the precision of every new money column is decimal(12,2)
        foreach (var table in migration.UpOperations.OfType<CreateTableOperation>())
            foreach (var col in table.Columns.Where(c => c.ClrType == typeof(decimal)))
                Assert.Equal("decimal(12,2)", col.ColumnType);
    }

    [Fact]
    public async Task PaymentRedesign_data_mapping_never_classifies_unverified_money_as_paid()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await Exec(connection, @"
CREATE TABLE BOOKINGS (Id INTEGER PRIMARY KEY, Status TEXT NOT NULL, CompletedAt TEXT NULL);
CREATE TABLE PAYMENTS (Id INTEGER PRIMARY KEY, BookingId INTEGER NOT NULL, Method TEXT NOT NULL, Status TEXT NOT NULL, CustomerCashConfirmedAt TEXT NULL, CashReceivedAt TEXT NULL);
CREATE TABLE PAYOUTS (Id INTEGER PRIMARY KEY, BookingId INTEGER NOT NULL, PaymentId INTEGER NOT NULL, Status TEXT NOT NULL, AvailableAt TEXT NULL);
INSERT INTO BOOKINGS VALUES (1, 'COMPLETED', '2026-01-10 10:00:00'), (2, 'COMPLETED', '2026-01-11 10:00:00'), (3, 'ACCEPTED', NULL), (4, 'ACCEPTED', NULL), (5, 'IN_PROGRESS', NULL), (6, 'CLOSED', '2026-01-12 10:00:00');
INSERT INTO PAYMENTS VALUES
 (1, 1, 'BANK_TRANSFER', 'CONFIRMED', NULL, NULL),
 (2, 2, 'CASH', 'CONFIRMED', '2026-01-11 09:00:00', NULL),
 (3, 3, 'INSTAPAY', 'PROOF_SUBMITTED', NULL, NULL),
 (4, 4, 'CASH', 'CASH_CONFIRMED_BY_CUSTOMER', '2026-01-13 09:30:00', NULL),
 (5, 5, 'CASH', 'PENDING_PAYMENT', NULL, NULL),
 (6, 6, 'INSTAPAY', 'CONFIRMED', NULL, NULL),
 (7, 3, 'BANK_TRANSFER', 'REJECTED', NULL, NULL);
INSERT INTO PAYOUTS VALUES (1, 1, 1, 'PENDING', NULL), (2, 2, 2, 'PENDING', NULL), (3, 6, 6, 'PAID', NULL), (4, 5, 5, 'PENDING', NULL);");

        var statements = UpSqlStatements();
        Assert.Equal(4, statements.Count);
        foreach (var sql in statements) await Exec(connection, sql);

        var payments = await Rows(connection, "SELECT Id, Status, CustomerCashConfirmedAt FROM PAYMENTS ORDER BY Id");
        Assert.Equal("PAID", payments[0][1]);                  // CONFIRMED by an administrator → PAID
        Assert.Equal("PAID", payments[1][1]);
        Assert.Equal("AWAITING_VERIFICATION", payments[2][1]); // PROOF_SUBMITTED → still needs an administrator
        Assert.Equal("PENDING_PAYMENT", payments[3][1]);       // customer self-report is NOT a paid state
        Assert.Equal("2026-01-13 09:30:00", payments[3][2]);   // ...but the history is kept
        Assert.Equal("PENDING_PAYMENT", payments[4][1]);
        Assert.Equal("PAID", payments[5][1]);
        Assert.Equal("REJECTED", payments[6][1]);              // untouched

        var payouts = await Rows(connection, "SELECT Id, Status, AvailableAt FROM PAYOUTS ORDER BY Id");
        Assert.Equal("AVAILABLE", payouts[0][1]);              // electronic + completed → released
        Assert.Equal("2026-01-10 10:00:00", payouts[0][2]);
        Assert.Equal("PENDING", payouts[1][1]);                // legacy cash payout stays on hold for manual review
        Assert.Null(payouts[1][2]);
        Assert.Equal("PAID", payouts[2][1]);                   // already paid stays paid
        Assert.Equal("PENDING", payouts[3][1]);                // service not completed → still held
        Assert.Equal(PaymentStatus.PAID, Enum.Parse<PaymentStatus>("PAID")); // the mapped values exist in the enum
        Assert.Equal(PayoutStatus.AVAILABLE, Enum.Parse<PayoutStatus>("AVAILABLE"));
    }

    [Fact]
    public void TechnicianPayoutDetails_migration_is_additive_and_reversible()
    {
        var migration = new TechnicianPayoutDetailsAndComplaintResponses();
        var ups = migration.UpOperations.ToList();
        var created = ups.OfType<CreateTableOperation>().ToDictionary(t => t.Name);
        Assert.Equal(new[] { "COMPLAINT_RESPONSES", "PAYOUT_DESTINATION_SNAPSHOTS", "TECHNICIAN_PAYOUT_DETAILS" }, created.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        // additive: nothing existing is dropped or altered
        Assert.DoesNotContain(ups, o => o is DropTableOperation or DropColumnOperation or AlterColumnOperation or RenameColumnOperation or RenameTableOperation);
        Assert.DoesNotContain(ups, o => o is SqlOperation); // no data rewriting on the way up
        // one row per technician / per payout, with foreign keys
        var indexes = ups.OfType<CreateIndexOperation>().ToList();
        Assert.Contains(indexes, i => i.Table == "TECHNICIAN_PAYOUT_DETAILS" && i.IsUnique && i.Columns.SequenceEqual(new[] { "TechnicianId" }));
        Assert.Contains(indexes, i => i.Table == "PAYOUT_DESTINATION_SNAPSHOTS" && i.IsUnique && i.Columns.SequenceEqual(new[] { "PayoutId" }));
        Assert.Contains(indexes, i => i.Table == "COMPLAINT_RESPONSES" && i.Columns.SequenceEqual(new[] { "ComplaintId", "CreatedAt" }));
        Assert.Contains(created["TECHNICIAN_PAYOUT_DETAILS"].ForeignKeys, fk => fk.PrincipalTable == "TECHNICIANS" && fk.OnDelete == ReferentialAction.Cascade);
        Assert.Contains(created["PAYOUT_DESTINATION_SNAPSHOTS"].ForeignKeys, fk => fk.PrincipalTable == "PAYOUTS" && fk.OnDelete == ReferentialAction.Restrict);
        Assert.Contains(created["COMPLAINT_RESPONSES"].ForeignKeys, fk => fk.PrincipalTable == "COMPLAINTS" && fk.OnDelete == ReferentialAction.Cascade);
        // no clear-text identifier columns: identifiers exist only as *Encrypted / *Masked pairs
        var detailColumns = created["TECHNICIAN_PAYOUT_DETAILS"].Columns.Select(c => c.Name).ToArray();
        Assert.Contains("BankAccountNumberEncrypted", detailColumns);
        Assert.Contains("BankAccountNumberMasked", detailColumns);
        Assert.Contains("InstaPayIdentifierEncrypted", detailColumns);
        Assert.DoesNotContain("BankAccountNumber", detailColumns);
        Assert.DoesNotContain("InstaPayIdentifier", detailColumns);
        Assert.DoesNotContain("BankIban", detailColumns);
        // the notification CHECK constraint gains the new value and keeps every legacy one
        var check = ups.OfType<AddCheckConstraintOperation>().Single(c => c.Name == "CK_NOTIFICATIONS_Type");
        Assert.Contains("'ComplaintResponseAdded'", check.Sql);
        Assert.Contains("'CashConfirmedByCustomer'", check.Sql);
        // rollback drops only the three new tables and keeps notification rows by folding the new type into an old one
        var downs = migration.DownOperations.ToList();
        Assert.Equal(3, downs.OfType<DropTableOperation>().Count());
        Assert.DoesNotContain(downs, o => o is DropColumnOperation);
        var fold = downs.OfType<SqlOperation>().Single();
        Assert.Contains("ComplaintResponseAdded", fold.Sql);
        Assert.True(downs.IndexOf(fold) < downs.FindIndex(o => o is AddCheckConstraintOperation));
    }

    [SqlServerFact]
    public async Task PaymentRedesign_applies_on_sql_server()
    {
        var cs = Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261109131336_InitialCreate");
        await migrator.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Empty(await db.CommissionDebts.ToListAsync());
        await migrator.MigrateAsync("20261109131336_InitialCreate"); // Down() is valid
        await migrator.MigrateAsync();
    }

    private static async Task Exec(SqliteConnection connection, string sql)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<List<object?[]>> Rows(SqliteConnection connection, string sql)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<object?[]>();
        while (await reader.ReadAsync())
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }
}
