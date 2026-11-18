using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFix.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaymentRedesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PAYOUTS_Status",
                table: "PAYOUTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PAYMENTS_Status",
                table: "PAYMENTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS");

            migrationBuilder.AddColumn<DateTime>(
                name: "AvailableAt",
                table: "PAYOUTS",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Method",
                table: "PAYOUTS",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "PAYOUTS",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CashReceivedAt",
                table: "PAYMENTS",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CashReceivedByTechnicianId",
                table: "PAYMENTS",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "COMMISSION_DEBTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    SettledAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SettledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMISSION_DEBTS", x => x.Id);
                    table.CheckConstraint("CK_COMMISSION_DEBTS_Amounts", "[Amount] >= 0 AND [SettledAmount] >= 0 AND [SettledAmount] <= [Amount]");
                    table.CheckConstraint("CK_COMMISSION_DEBTS_Status", "[Status] IN ('OUTSTANDING', 'SETTLED')");
                    table.ForeignKey(
                        name: "FK_COMMISSION_DEBTS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_COMMISSION_DEBTS_PAYMENTS_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "PAYMENTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_COMMISSION_DEBTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "COMMISSION_SETTLEMENTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    DeclaredAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    VerifiedAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TransferReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReceiptStoragePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReceiptContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReceiptSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    ReceiptFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedByAdminId = table.Column<int>(type: "int", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMISSION_SETTLEMENTS", x => x.Id);
                    table.CheckConstraint("CK_COMMISSION_SETTLEMENTS_Amounts", "[DeclaredAmount] > 0 AND ([VerifiedAmount] IS NULL OR [VerifiedAmount] >= 0)");
                    table.CheckConstraint("CK_COMMISSION_SETTLEMENTS_Method", "[Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')");
                    table.CheckConstraint("CK_COMMISSION_SETTLEMENTS_Status", "[Status] IN ('PENDING_VERIFICATION', 'VERIFIED', 'REJECTED')");
                    table.ForeignKey(
                        name: "FK_COMMISSION_SETTLEMENTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "COMMISSION_SETTLEMENT_ALLOCATIONS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    DebtId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMISSION_SETTLEMENT_ALLOCATIONS", x => x.Id);
                    table.CheckConstraint("CK_COMMISSION_SETTLEMENT_ALLOCATIONS_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_COMMISSION_SETTLEMENT_ALLOCATIONS_COMMISSION_DEBTS_DebtId",
                        column: x => x.DebtId,
                        principalTable: "COMMISSION_DEBTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_COMMISSION_SETTLEMENT_ALLOCATIONS_COMMISSION_SETTLEMENTS_SettlementId",
                        column: x => x.SettlementId,
                        principalTable: "COMMISSION_SETTLEMENTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // ---- legacy data mapping (runs while the old CHECK constraints are dropped and before the new ones exist).
            // Portable SQL (SQL Server + SQLite). Nothing that was not verified before is classified as paid:
            //   PROOF_SUBMITTED            -> AWAITING_VERIFICATION (still needs an administrator)
            //   CONFIRMED                  -> PAID                  (was explicitly confirmed by an administrator)
            //   CASH_CONFIRMED_BY_CUSTOMER -> PENDING_PAYMENT       (customer self-report; CustomerCashConfirmedAt is kept,
            //                                                        the technician must still confirm the cash receipt)
            migrationBuilder.Sql("UPDATE PAYMENTS SET Status = 'AWAITING_VERIFICATION' WHERE Status = 'PROOF_SUBMITTED';");
            migrationBuilder.Sql("UPDATE PAYMENTS SET Status = 'PAID' WHERE Status = 'CONFIRMED';");
            migrationBuilder.Sql("UPDATE PAYMENTS SET Status = 'PENDING_PAYMENT' WHERE Status = 'CASH_CONFIRMED_BY_CUSTOMER';");
            // Legacy payouts for ELECTRONIC payments whose service is already completed become AVAILABLE (released);
            // legacy payouts for CASH bookings stay PENDING (held) so an administrator reviews them — under the new model the
            // platform owes nothing for cash jobs, and no commission debt is created retroactively.
            migrationBuilder.Sql(
                "UPDATE PAYOUTS SET Status = 'AVAILABLE', AvailableAt = (SELECT b.CompletedAt FROM BOOKINGS b WHERE b.Id = PAYOUTS.BookingId) " +
                "WHERE Status = 'PENDING' " +
                "AND EXISTS (SELECT 1 FROM BOOKINGS b WHERE b.Id = PAYOUTS.BookingId AND b.Status IN ('COMPLETED', 'CLOSED')) " +
                "AND EXISTS (SELECT 1 FROM PAYMENTS p WHERE p.Id = PAYOUTS.PaymentId AND p.Method <> 'CASH');");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PAYOUTS_Method",
                table: "PAYOUTS",
                sql: "[Method] IS NULL OR [Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PAYOUTS_Status",
                table: "PAYOUTS",
                sql: "[Status] IN ('PENDING', 'PAID', 'AVAILABLE')");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENTS_CashReceivedByTechnicianId",
                table: "PAYMENTS",
                column: "CashReceivedByTechnicianId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PAYMENTS_Status",
                table: "PAYMENTS",
                sql: "[Status] IN ('PENDING_PAYMENT', 'AWAITING_VERIFICATION', 'PAID', 'REJECTED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS",
                sql: "[Type] IN ('BookingRequested', 'BookingAccepted', 'BookingDeclined', 'BookingCancelled', 'BookingStatusChanged', 'TechnicianOnTheWay', 'PaymentProofSubmitted', 'PaymentConfirmed', 'PaymentRejected', 'CashReceivedConfirmed', 'ComplaintStatusUpdated', 'VerificationApproved', 'VerificationRejected', 'NewMessage', 'PayoutPaid', 'BookingClosed', 'ReviewReceived', 'AccountBlocked', 'SettlementSubmitted', 'SettlementVerified', 'SettlementRejected', 'CashConfirmedByCustomer')");

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_DEBTS_BookingId",
                table: "COMMISSION_DEBTS",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_DEBTS_PaymentId",
                table: "COMMISSION_DEBTS",
                column: "PaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_DEBTS_TechnicianId_Status",
                table: "COMMISSION_DEBTS",
                columns: new[] { "TechnicianId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_SETTLEMENT_ALLOCATIONS_DebtId",
                table: "COMMISSION_SETTLEMENT_ALLOCATIONS",
                column: "DebtId");

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_SETTLEMENT_ALLOCATIONS_SettlementId_DebtId",
                table: "COMMISSION_SETTLEMENT_ALLOCATIONS",
                columns: new[] { "SettlementId", "DebtId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_SETTLEMENTS_Status_SubmittedAt",
                table: "COMMISSION_SETTLEMENTS",
                columns: new[] { "Status", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_SETTLEMENTS_TechnicianId_Status",
                table: "COMMISSION_SETTLEMENTS",
                columns: new[] { "TechnicianId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_SETTLEMENTS_TechnicianId_TransferReference",
                table: "COMMISSION_SETTLEMENTS",
                columns: new[] { "TechnicianId", "TransferReference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "COMMISSION_SETTLEMENT_ALLOCATIONS");

            migrationBuilder.DropTable(
                name: "COMMISSION_DEBTS");

            migrationBuilder.DropTable(
                name: "COMMISSION_SETTLEMENTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PAYOUTS_Method",
                table: "PAYOUTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PAYOUTS_Status",
                table: "PAYOUTS");

            migrationBuilder.DropIndex(
                name: "IX_PAYMENTS_CashReceivedByTechnicianId",
                table: "PAYMENTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PAYMENTS_Status",
                table: "PAYMENTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS");

            migrationBuilder.DropColumn(
                name: "AvailableAt",
                table: "PAYOUTS");

            migrationBuilder.DropColumn(
                name: "Method",
                table: "PAYOUTS");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "PAYOUTS");

            migrationBuilder.DropColumn(
                name: "CashReceivedAt",
                table: "PAYMENTS");

            migrationBuilder.DropColumn(
                name: "CashReceivedByTechnicianId",
                table: "PAYMENTS");

            migrationBuilder.Sql("UPDATE PAYMENTS SET Status = 'PROOF_SUBMITTED' WHERE Status = 'AWAITING_VERIFICATION';");
            migrationBuilder.Sql("UPDATE PAYMENTS SET Status = 'CONFIRMED' WHERE Status = 'PAID';");
            migrationBuilder.Sql("UPDATE PAYOUTS SET Status = 'PENDING' WHERE Status = 'AVAILABLE';");
            migrationBuilder.Sql("UPDATE NOTIFICATIONS SET Type = 'PaymentConfirmed' WHERE Type IN ('CashReceivedConfirmed', 'SettlementVerified');");
            migrationBuilder.Sql("UPDATE NOTIFICATIONS SET Type = 'PaymentProofSubmitted' WHERE Type = 'SettlementSubmitted';");
            migrationBuilder.Sql("UPDATE NOTIFICATIONS SET Type = 'PaymentRejected' WHERE Type = 'SettlementRejected';");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PAYOUTS_Status",
                table: "PAYOUTS",
                sql: "[Status] IN ('PENDING', 'PAID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PAYMENTS_Status",
                table: "PAYMENTS",
                sql: "[Status] IN ('PENDING_PAYMENT', 'PROOF_SUBMITTED', 'CASH_CONFIRMED_BY_CUSTOMER', 'CONFIRMED', 'REJECTED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS",
                sql: "[Type] IN ('BookingRequested', 'BookingAccepted', 'BookingDeclined', 'BookingCancelled', 'BookingStatusChanged', 'TechnicianOnTheWay', 'PaymentProofSubmitted', 'PaymentConfirmed', 'PaymentRejected', 'CashConfirmedByCustomer', 'ComplaintStatusUpdated', 'VerificationApproved', 'VerificationRejected', 'NewMessage', 'PayoutPaid', 'BookingClosed', 'ReviewReceived', 'AccountBlocked')");
        }
    }
}
