using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFix.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// Adds the technician receiving accounts (TECHNICIAN_PAYOUT_DETAILS), the immutable destination record written
    /// when a payout is marked paid (PAYOUT_DESTINATION_SNAPSHOTS) and the complaint response thread
    /// (COMPLAINT_RESPONSES). Purely additive: no existing table or column is altered or dropped; the only change to an
    /// existing object is the NOTIFICATIONS.Type CHECK constraint, which gains the 'ComplaintResponseAdded' value.
    /// Existing PAID payouts have no snapshot row and are reported as "destination information unavailable".
    /// </summary>
    public partial class TechnicianPayoutDetailsAndComplaintResponses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS");

            migrationBuilder.CreateTable(
                name: "COMPLAINT_RESPONSES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ComplaintId = table.Column<int>(type: "int", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SenderId = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPLAINT_RESPONSES", x => x.Id);
                    table.CheckConstraint("CK_COMPLAINT_RESPONSES_SenderRole", "[SenderRole] IN ('Customer', 'Technician', 'Admin')");
                    table.ForeignKey(
                        name: "FK_COMPLAINT_RESPONSES_COMPLAINTS_ComplaintId",
                        column: x => x.ComplaintId,
                        principalTable: "COMPLAINTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYOUT_DESTINATION_SNAPSHOTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PayoutId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    HolderName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AccountIdentifierEncrypted = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    AccountIdentifierMasked = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IbanEncrypted = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    IbanMasked = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    MobileEncrypted = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    MobileMasked = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    TransferReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RecordedByAdminId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYOUT_DESTINATION_SNAPSHOTS", x => x.Id);
                    table.CheckConstraint("CK_PAYOUT_DESTINATION_SNAPSHOTS_Method", "[Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')");
                    table.CheckConstraint("CK_PAYOUT_DESTINATION_SNAPSHOTS_Source", "[Source] IN ('TECHNICIAN_PROFILE', 'ADMIN_ENTERED')");
                    table.ForeignKey(
                        name: "FK_PAYOUT_DESTINATION_SNAPSHOTS_PAYOUTS_PayoutId",
                        column: x => x.PayoutId,
                        principalTable: "PAYOUTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TECHNICIAN_PAYOUT_DETAILS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    PreferredMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    InstaPayIdentifierEncrypted = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    InstaPayIdentifierMasked = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    InstaPayMobileEncrypted = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    InstaPayMobileMasked = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    InstaPayHolderName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    BankName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BankBeneficiaryName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    BankAccountNumberEncrypted = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    BankAccountNumberMasked = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BankIbanEncrypted = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    BankIbanMasked = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TECHNICIAN_PAYOUT_DETAILS", x => x.Id);
                    table.CheckConstraint("CK_TECHNICIAN_PAYOUT_DETAILS_PreferredMethod", "[PreferredMethod] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')");
                    table.ForeignKey(
                        name: "FK_TECHNICIAN_PAYOUT_DETAILS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS",
                sql: "[Type] IN ('BookingRequested', 'BookingAccepted', 'BookingDeclined', 'BookingCancelled', 'BookingStatusChanged', 'TechnicianOnTheWay', 'PaymentProofSubmitted', 'PaymentConfirmed', 'PaymentRejected', 'CashReceivedConfirmed', 'ComplaintStatusUpdated', 'VerificationApproved', 'VerificationRejected', 'NewMessage', 'PayoutPaid', 'BookingClosed', 'ReviewReceived', 'AccountBlocked', 'SettlementSubmitted', 'SettlementVerified', 'SettlementRejected', 'CashConfirmedByCustomer', 'ComplaintResponseAdded')");

            migrationBuilder.CreateIndex(
                name: "IX_COMPLAINT_RESPONSES_ComplaintId_CreatedAt",
                table: "COMPLAINT_RESPONSES",
                columns: new[] { "ComplaintId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYOUT_DESTINATION_SNAPSHOTS_PayoutId",
                table: "PAYOUT_DESTINATION_SNAPSHOTS",
                column: "PayoutId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PAYOUT_DESTINATION_SNAPSHOTS_TechnicianId",
                table: "PAYOUT_DESTINATION_SNAPSHOTS",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIAN_PAYOUT_DETAILS_TechnicianId",
                table: "TECHNICIAN_PAYOUT_DETAILS",
                column: "TechnicianId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "COMPLAINT_RESPONSES");

            migrationBuilder.DropTable(
                name: "PAYOUT_DESTINATION_SNAPSHOTS");

            migrationBuilder.DropTable(
                name: "TECHNICIAN_PAYOUT_DETAILS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS");

            // Rollback keeps the notification rows: the type introduced by this migration is folded into the closest
            // pre-existing complaint type so the restored CHECK constraint can be re-applied without deleting history.
            migrationBuilder.Sql("UPDATE [NOTIFICATIONS] SET [Type] = 'ComplaintStatusUpdated' WHERE [Type] = 'ComplaintResponseAdded'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NOTIFICATIONS_Type",
                table: "NOTIFICATIONS",
                sql: "[Type] IN ('BookingRequested', 'BookingAccepted', 'BookingDeclined', 'BookingCancelled', 'BookingStatusChanged', 'TechnicianOnTheWay', 'PaymentProofSubmitted', 'PaymentConfirmed', 'PaymentRejected', 'CashReceivedConfirmed', 'ComplaintStatusUpdated', 'VerificationApproved', 'VerificationRejected', 'NewMessage', 'PayoutPaid', 'BookingClosed', 'ReviewReceived', 'AccountBlocked', 'SettlementSubmitted', 'SettlementVerified', 'SettlementRejected', 'CashConfirmedByCustomer')");
        }
    }
}
