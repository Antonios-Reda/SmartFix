using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFix.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ADMINS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "int", nullable: false),
                    LockoutEndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PasswordChangedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMINS", x => x.Id);
                    table.CheckConstraint("CK_ADMINS_Status", "[Status] IN ('Active', 'Blocked')");
                });

            migrationBuilder.CreateTable(
                name: "AUDIT_LOGS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<int>(type: "int", nullable: false),
                    AdminEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDIT_LOGS", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CHAT_SESSIONS",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OwnerId = table.Column<int>(type: "int", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                    MessageCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastActivityAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CHAT_SESSIONS", x => x.Id);
                    table.CheckConstraint("CK_CHAT_SESSIONS_OwnerRole", "[OwnerRole] IN ('Customer', 'Technician', 'Admin')");
                });

            migrationBuilder.CreateTable(
                name: "EMAIL_REGISTRY",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EMAIL_REGISTRY", x => x.Id);
                    table.CheckConstraint("CK_EMAIL_REGISTRY_Role", "[Role] IN ('Customer', 'Technician', 'Admin')");
                });

            migrationBuilder.CreateTable(
                name: "GOVERNORATES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GOVERNORATES", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_KEYS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ResponseStatusCode = table.Column<int>(type: "int", nullable: true),
                    ResponseBody = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_KEYS", x => x.Id);
                    table.CheckConstraint("CK_IDEMPOTENCY_KEYS_Role", "[Role] IN ('Customer', 'Technician', 'Admin')");
                });

            migrationBuilder.CreateTable(
                name: "NOTIFICATIONS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RecipientRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RecipientId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ReferenceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ReferenceId = table.Column<int>(type: "int", nullable: true),
                    DataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATIONS", x => x.Id);
                    table.CheckConstraint("CK_NOTIFICATIONS_RecipientRole", "[RecipientRole] IN ('Customer', 'Technician', 'Admin')");
                    table.CheckConstraint("CK_NOTIFICATIONS_Type", "[Type] IN ('BookingRequested', 'BookingAccepted', 'BookingDeclined', 'BookingCancelled', 'BookingStatusChanged', 'TechnicianOnTheWay', 'PaymentProofSubmitted', 'PaymentConfirmed', 'PaymentRejected', 'CashConfirmedByCustomer', 'ComplaintStatusUpdated', 'VerificationApproved', 'VerificationRejected', 'NewMessage', 'PayoutPaid', 'BookingClosed', 'ReviewReceived', 'AccountBlocked')");
                });

            migrationBuilder.CreateTable(
                name: "PASSWORD_RESET_TOKENS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InvalidatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PASSWORD_RESET_TOKENS", x => x.Id);
                    table.CheckConstraint("CK_PASSWORD_RESET_TOKENS_Role", "[Role] IN ('Customer', 'Technician', 'Admin')");
                });

            migrationBuilder.CreateTable(
                name: "PLATFORM_SETTINGS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedByAdminId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLATFORM_SETTINGS", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "REFRESH_TOKENS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokeReason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ReplacedByTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedByIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REFRESH_TOKENS", x => x.Id);
                    table.CheckConstraint("CK_REFRESH_TOKENS_Role", "[Role] IN ('Customer', 'Technician', 'Admin')");
                });

            migrationBuilder.CreateTable(
                name: "SERVICE_CATEGORIES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DescriptionAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DescriptionEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IconKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SERVICE_CATEGORIES", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TECHNICIANS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Nickname = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PreferredLanguage = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Bio = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    YearsOfExperience = table.Column<int>(type: "int", nullable: false),
                    ProfilePhotoPath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ProfilePhotoContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VerificationStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    VerificationNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedByAdminId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BlockReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BlockedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeleteReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false),
                    AverageRating = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    RatingCount = table.Column<int>(type: "int", nullable: false),
                    PenaltyPoints = table.Column<int>(type: "int", nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "int", nullable: false),
                    LockoutEndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PasswordChangedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TECHNICIANS", x => x.Id);
                    table.CheckConstraint("CK_TECHNICIANS_AverageRating", "[AverageRating] >= 0 AND [AverageRating] <= 5");
                    table.CheckConstraint("CK_TECHNICIANS_Status", "[Status] IN ('Active', 'Blocked')");
                    table.CheckConstraint("CK_TECHNICIANS_VerificationStatus", "[VerificationStatus] IN ('PendingVerification', 'Verified', 'Rejected')");
                });

            migrationBuilder.CreateTable(
                name: "CHAT_MESSAGES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    StructuredJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CHAT_MESSAGES", x => x.Id);
                    table.CheckConstraint("CK_CHAT_MESSAGES_Role", "[Role] IN ('User', 'Assistant')");
                    table.ForeignKey(
                        name: "FK_CHAT_MESSAGES_CHAT_SESSIONS_SessionId",
                        column: x => x.SessionId,
                        principalTable: "CHAT_SESSIONS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AREAS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GovernorateId = table.Column<int>(type: "int", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AREAS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AREAS_GOVERNORATES_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "GOVERNORATES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SERVICES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DescriptionAr = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DescriptionEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PricingUnit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    BasePrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SERVICES", x => x.Id);
                    table.CheckConstraint("CK_SERVICES_BasePrice", "[BasePrice] > 0");
                    table.CheckConstraint("CK_SERVICES_PricingUnit", "[PricingUnit] IN ('DAY', 'METER', 'PIECE', 'FIXED')");
                    table.ForeignKey(
                        name: "FK_SERVICES_SERVICE_CATEGORIES_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "SERVICE_CATEGORIES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AVAILABILITY_SLOTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    EndTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_SLOTS", x => x.Id);
                    table.CheckConstraint("CK_AVAILABILITY_SLOTS_DayOfWeek", "[DayOfWeek] BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_SLOTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "COMMUNITY_POSTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: false),
                    Tags = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ModeratedByAdminId = table.Column<int>(type: "int", nullable: true),
                    ModerationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMUNITY_POSTS", x => x.Id);
                    table.CheckConstraint("CK_COMMUNITY_POSTS_Status", "[Status] IN ('Visible', 'Hidden', 'Deleted')");
                    table.ForeignKey(
                        name: "FK_COMMUNITY_POSTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TECHNICIAN_SKILLS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    ServiceCategoryId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TECHNICIAN_SKILLS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TECHNICIAN_SKILLS_SERVICE_CATEGORIES_ServiceCategoryId",
                        column: x => x.ServiceCategoryId,
                        principalTable: "SERVICE_CATEGORIES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TECHNICIAN_SKILLS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TECHNICIAN_VERIFICATION_DOCS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    DocType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TECHNICIAN_VERIFICATION_DOCS", x => x.Id);
                    table.CheckConstraint("CK_TECHNICIAN_VERIFICATION_DOCS_DocType", "[DocType] IN ('PROFILE_PHOTO', 'NATIONAL_ID_FRONT', 'NATIONAL_ID_BACK', 'CERTIFICATE')");
                    table.ForeignKey(
                        name: "FK_TECHNICIAN_VERIFICATION_DOCS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOMERS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PreferredLanguage = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    GovernorateId = table.Column<int>(type: "int", nullable: true),
                    AreaId = table.Column<int>(type: "int", nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BlockReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BlockedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeleteReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FailedLoginAttempts = table.Column<int>(type: "int", nullable: false),
                    LockoutEndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PasswordChangedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMERS", x => x.Id);
                    table.CheckConstraint("CK_CUSTOMERS_Status", "[Status] IN ('Active', 'Blocked')");
                    table.ForeignKey(
                        name: "FK_CUSTOMERS_AREAS_AreaId",
                        column: x => x.AreaId,
                        principalTable: "AREAS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CUSTOMERS_GOVERNORATES_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "GOVERNORATES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TECHNICIAN_AREAS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    AreaId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TECHNICIAN_AREAS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TECHNICIAN_AREAS_AREAS_AreaId",
                        column: x => x.AreaId,
                        principalTable: "AREAS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TECHNICIAN_AREAS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "COMMUNITY_COMMENTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PostId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ModeratedByAdminId = table.Column<int>(type: "int", nullable: true),
                    ModerationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMUNITY_COMMENTS", x => x.Id);
                    table.CheckConstraint("CK_COMMUNITY_COMMENTS_Status", "[Status] IN ('Visible', 'Hidden', 'Deleted')");
                    table.ForeignKey(
                        name: "FK_COMMUNITY_COMMENTS_COMMUNITY_POSTS_PostId",
                        column: x => x.PostId,
                        principalTable: "COMMUNITY_POSTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_COMMUNITY_COMMENTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FAVORITES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FAVORITES", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FAVORITES_CUSTOMERS_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "CUSTOMERS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FAVORITES_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SERVICE_REQUESTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    GovernorateId = table.Column<int>(type: "int", nullable: false),
                    AreaId = table.Column<int>(type: "int", nullable: false),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    PreferredDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsUrgent = table.Column<bool>(type: "bit", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SERVICE_REQUESTS", x => x.Id);
                    table.CheckConstraint("CK_SERVICE_REQUESTS_Quantity", "[Quantity] > 0");
                    table.CheckConstraint("CK_SERVICE_REQUESTS_Status", "[Status] IN ('Open', 'Booked', 'Completed', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_SERVICE_REQUESTS_AREAS_AreaId",
                        column: x => x.AreaId,
                        principalTable: "AREAS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SERVICE_REQUESTS_CUSTOMERS_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "CUSTOMERS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SERVICE_REQUESTS_GOVERNORATES_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "GOVERNORATES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SERVICE_REQUESTS_SERVICES_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "SERVICES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SERVICE_REQUESTS_SERVICE_CATEGORIES_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "SERVICE_CATEGORIES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AI_ANALYSES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceRequestId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PredictedCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PredictedCategoryId = table.Column<int>(type: "int", nullable: true),
                    Confidence = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ClarificationAnswers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AiSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ModelVersion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AI_ANALYSES", x => x.Id);
                    table.CheckConstraint("CK_AI_ANALYSES_Confidence", "[Confidence] >= 0 AND [Confidence] <= 1");
                    table.CheckConstraint("CK_AI_ANALYSES_Status", "[Status] IN ('Completed', 'Unavailable', 'Failed')");
                    table.ForeignKey(
                        name: "FK_AI_ANALYSES_SERVICE_REQUESTS_ServiceRequestId",
                        column: x => x.ServiceRequestId,
                        principalTable: "SERVICE_REQUESTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BOOKINGS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceRequestId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    ServiceNameAr = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ServiceNameEn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PricingUnit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    BaseAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    IsUrgent = table.Column<bool>(type: "bit", nullable: false),
                    UrgentRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    UrgentFee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    CommissionRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    CommissionAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    TechnicianPayout = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeclinedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeclineReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OnTheWayAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ArrivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByAdminId = table.Column<int>(type: "int", nullable: true),
                    TrackingConsentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TrackingActive = table.Column<bool>(type: "bit", nullable: false),
                    TrackingStoppedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKINGS", x => x.Id);
                    table.CheckConstraint("CK_BOOKINGS_Amounts", "[UnitPrice] > 0 AND [BaseAmount] >= 0 AND [UrgentFee] >= 0 AND [TotalAmount] >= 0 AND [CommissionAmount] >= 0 AND [TechnicianPayout] >= 0");
                    table.CheckConstraint("CK_BOOKINGS_PricingUnit", "[PricingUnit] IN ('DAY', 'METER', 'PIECE', 'FIXED')");
                    table.CheckConstraint("CK_BOOKINGS_Quantity", "[Quantity] > 0");
                    table.CheckConstraint("CK_BOOKINGS_Status", "[Status] IN ('REQUESTED', 'ACCEPTED', 'DECLINED', 'CANCELLED', 'ON_THE_WAY', 'ARRIVED', 'IN_PROGRESS', 'COMPLETED', 'CLOSED')");
                    table.ForeignKey(
                        name: "FK_BOOKINGS_CUSTOMERS_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "CUSTOMERS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BOOKINGS_SERVICE_REQUESTS_ServiceRequestId",
                        column: x => x.ServiceRequestId,
                        principalTable: "SERVICE_REQUESTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BOOKINGS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "REQUEST_IMAGES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceRequestId = table.Column<int>(type: "int", nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REQUEST_IMAGES", x => x.Id);
                    table.ForeignKey(
                        name: "FK_REQUEST_IMAGES_SERVICE_REQUESTS_ServiceRequestId",
                        column: x => x.ServiceRequestId,
                        principalTable: "SERVICE_REQUESTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "COMPLAINTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResolutionAction = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RefundAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedByAdminId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPLAINTS", x => x.Id);
                    table.CheckConstraint("CK_COMPLAINTS_ResolutionAction", "[ResolutionAction] IS NULL OR [ResolutionAction] IN ('REFUND', 'TECHNICIAN_PENALTY', 'BLOCK_TECHNICIAN')");
                    table.CheckConstraint("CK_COMPLAINTS_Status", "[Status] IN ('OPEN', 'UNDER_REVIEW', 'RESOLVED')");
                    table.ForeignKey(
                        name: "FK_COMPLAINTS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_COMPLAINTS_CUSTOMERS_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "CUSTOMERS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_COMPLAINTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LOCATION_LOGS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    AccuracyMeters = table.Column<decimal>(type: "decimal(8,1)", precision: 8, scale: 1, nullable: true),
                    RecordedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOCATION_LOGS", x => x.Id);
                    table.CheckConstraint("CK_LOCATION_LOGS_Coordinates", "[Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180");
                    table.ForeignKey(
                        name: "FK_LOCATION_LOGS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MESSAGES",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SenderId = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MESSAGES", x => x.Id);
                    table.CheckConstraint("CK_MESSAGES_SenderRole", "[SenderRole] IN ('Customer', 'Technician', 'Admin')");
                    table.ForeignKey(
                        name: "FK_MESSAGES_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ProviderReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CustomerCashConfirmedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfirmedByAdminId = table.Column<int>(type: "int", nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectedByAdminId = table.Column<int>(type: "int", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENTS", x => x.Id);
                    table.CheckConstraint("CK_PAYMENTS_Amount", "[Amount] >= 0");
                    table.CheckConstraint("CK_PAYMENTS_Method", "[Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')");
                    table.CheckConstraint("CK_PAYMENTS_Status", "[Status] IN ('PENDING_PAYMENT', 'PROOF_SUBMITTED', 'CASH_CONFIRMED_BY_CUSTOMER', 'CONFIRMED', 'REJECTED')");
                    table.ForeignKey(
                        name: "FK_PAYMENTS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "REVIEWS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REVIEWS", x => x.Id);
                    table.CheckConstraint("CK_REVIEWS_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_REVIEWS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_REVIEWS_CUSTOMERS_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "CUSTOMERS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_REVIEWS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WORK_PHOTOS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WORK_PHOTOS", x => x.Id);
                    table.CheckConstraint("CK_WORK_PHOTOS_Type", "[Type] IN ('BEFORE', 'AFTER')");
                    table.ForeignKey(
                        name: "FK_WORK_PHOTOS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "COMPLAINT_EVIDENCE",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ComplaintId = table.Column<int>(type: "int", nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPLAINT_EVIDENCE", x => x.Id);
                    table.ForeignKey(
                        name: "FK_COMPLAINT_EVIDENCE_COMPLAINTS_ComplaintId",
                        column: x => x.ComplaintId,
                        principalTable: "COMPLAINTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_PROOFS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TransferReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_PROOFS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PAYMENT_PROOFS_PAYMENTS_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "PAYMENTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PAYOUTS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    TechnicianId = table.Column<int>(type: "int", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    CommissionAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PayoutAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidByAdminId = table.Column<int>(type: "int", nullable: true),
                    BankTransferReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYOUTS", x => x.Id);
                    table.CheckConstraint("CK_PAYOUTS_Amounts", "[TotalAmount] >= 0 AND [CommissionAmount] >= 0 AND [PayoutAmount] >= 0");
                    table.CheckConstraint("CK_PAYOUTS_Status", "[Status] IN ('PENDING', 'PAID')");
                    table.ForeignKey(
                        name: "FK_PAYOUTS_BOOKINGS_BookingId",
                        column: x => x.BookingId,
                        principalTable: "BOOKINGS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYOUTS_PAYMENTS_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "PAYMENTS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYOUTS_TECHNICIANS_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "TECHNICIANS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_NormalizedEmail",
                table: "ADMINS",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AI_ANALYSES_ServiceRequestId",
                table: "AI_ANALYSES",
                column: "ServiceRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AREAS_GovernorateId",
                table: "AREAS",
                column: "GovernorateId");

            migrationBuilder.CreateIndex(
                name: "IX_AREAS_GovernorateId_NameEn",
                table: "AREAS",
                columns: new[] { "GovernorateId", "NameEn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_AdminId",
                table: "AUDIT_LOGS",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_CreatedAt",
                table: "AUDIT_LOGS",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_EntityType_EntityId",
                table: "AUDIT_LOGS",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_SLOTS_TechnicianId_DayOfWeek",
                table: "AVAILABILITY_SLOTS",
                columns: new[] { "TechnicianId", "DayOfWeek" });

            migrationBuilder.CreateIndex(
                name: "IX_BOOKINGS_CustomerId_Status",
                table: "BOOKINGS",
                columns: new[] { "CustomerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BOOKINGS_ServiceRequestId",
                table: "BOOKINGS",
                column: "ServiceRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKINGS_Status_CreatedAt",
                table: "BOOKINGS",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BOOKINGS_TechnicianId_Status",
                table: "BOOKINGS",
                columns: new[] { "TechnicianId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CHAT_MESSAGES_SessionId_CreatedAt",
                table: "CHAT_MESSAGES",
                columns: new[] { "SessionId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CHAT_SESSIONS_LastActivityAt",
                table: "CHAT_SESSIONS",
                column: "LastActivityAt");

            migrationBuilder.CreateIndex(
                name: "IX_CHAT_SESSIONS_OwnerRole_OwnerId",
                table: "CHAT_SESSIONS",
                columns: new[] { "OwnerRole", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_COMMUNITY_COMMENTS_PostId_CreatedAt",
                table: "COMMUNITY_COMMENTS",
                columns: new[] { "PostId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_COMMUNITY_COMMENTS_TechnicianId",
                table: "COMMUNITY_COMMENTS",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_COMMUNITY_POSTS_Status_CreatedAt",
                table: "COMMUNITY_POSTS",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_COMMUNITY_POSTS_TechnicianId",
                table: "COMMUNITY_POSTS",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_COMPLAINT_EVIDENCE_ComplaintId",
                table: "COMPLAINT_EVIDENCE",
                column: "ComplaintId");

            migrationBuilder.CreateIndex(
                name: "IX_COMPLAINTS_BookingId_Status",
                table: "COMPLAINTS",
                columns: new[] { "BookingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPLAINTS_CustomerId",
                table: "COMPLAINTS",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_COMPLAINTS_Status_CreatedAt",
                table: "COMPLAINTS",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPLAINTS_TechnicianId",
                table: "COMPLAINTS",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMERS_AreaId",
                table: "CUSTOMERS",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMERS_DeletedAt",
                table: "CUSTOMERS",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMERS_GovernorateId",
                table: "CUSTOMERS",
                column: "GovernorateId");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMERS_NormalizedEmail",
                table: "CUSTOMERS",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EMAIL_REGISTRY_NormalizedEmail",
                table: "EMAIL_REGISTRY",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EMAIL_REGISTRY_Role_AccountId",
                table: "EMAIL_REGISTRY",
                columns: new[] { "Role", "AccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FAVORITES_CustomerId_TechnicianId",
                table: "FAVORITES",
                columns: new[] { "CustomerId", "TechnicianId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FAVORITES_TechnicianId",
                table: "FAVORITES",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_GOVERNORATES_Code",
                table: "GOVERNORATES",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IDEMPOTENCY_KEYS_ExpiresAt",
                table: "IDEMPOTENCY_KEYS",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_IDEMPOTENCY_KEYS_Role_AccountId_Key",
                table: "IDEMPOTENCY_KEYS",
                columns: new[] { "Role", "AccountId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LOCATION_LOGS_BookingId_RecordedAt",
                table: "LOCATION_LOGS",
                columns: new[] { "BookingId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LOCATION_LOGS_RecordedAt",
                table: "LOCATION_LOGS",
                column: "RecordedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGES_BookingId_SentAt",
                table: "MESSAGES",
                columns: new[] { "BookingId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATIONS_RecipientRole_RecipientId_IsRead_CreatedAt",
                table: "NOTIFICATIONS",
                columns: new[] { "RecipientRole", "RecipientId", "IsRead", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PASSWORD_RESET_TOKENS_Role_AccountId",
                table: "PASSWORD_RESET_TOKENS",
                columns: new[] { "Role", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_PASSWORD_RESET_TOKENS_TokenHash",
                table: "PASSWORD_RESET_TOKENS",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_PROOFS_PaymentId",
                table: "PAYMENT_PROOFS",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENTS_BookingId",
                table: "PAYMENTS",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENTS_Status_UpdatedAt",
                table: "PAYMENTS",
                columns: new[] { "Status", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYOUTS_BookingId",
                table: "PAYOUTS",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PAYOUTS_PaymentId",
                table: "PAYOUTS",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_PAYOUTS_TechnicianId_Status",
                table: "PAYOUTS",
                columns: new[] { "TechnicianId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_SETTINGS_Key",
                table: "PLATFORM_SETTINGS",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_ExpiresAt",
                table: "REFRESH_TOKENS",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_FamilyId",
                table: "REFRESH_TOKENS",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_Role_AccountId_RevokedAt",
                table: "REFRESH_TOKENS",
                columns: new[] { "Role", "AccountId", "RevokedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_TokenHash",
                table: "REFRESH_TOKENS",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REQUEST_IMAGES_ServiceRequestId",
                table: "REQUEST_IMAGES",
                column: "ServiceRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_REVIEWS_BookingId",
                table: "REVIEWS",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REVIEWS_CustomerId",
                table: "REVIEWS",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_REVIEWS_TechnicianId_CreatedAt",
                table: "REVIEWS",
                columns: new[] { "TechnicianId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_CATEGORIES_IsActive_SortOrder",
                table: "SERVICE_CATEGORIES",
                columns: new[] { "IsActive", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_CATEGORIES_Slug",
                table: "SERVICE_CATEGORIES",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_REQUESTS_AreaId",
                table: "SERVICE_REQUESTS",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_REQUESTS_CategoryId_AreaId_Status",
                table: "SERVICE_REQUESTS",
                columns: new[] { "CategoryId", "AreaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_REQUESTS_CustomerId_Status",
                table: "SERVICE_REQUESTS",
                columns: new[] { "CustomerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_REQUESTS_GovernorateId",
                table: "SERVICE_REQUESTS",
                column: "GovernorateId");

            migrationBuilder.CreateIndex(
                name: "IX_SERVICE_REQUESTS_ServiceId",
                table: "SERVICE_REQUESTS",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SERVICES_CategoryId_IsActive",
                table: "SERVICES",
                columns: new[] { "CategoryId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_SERVICES_IsActive",
                table: "SERVICES",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIAN_AREAS_AreaId",
                table: "TECHNICIAN_AREAS",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIAN_AREAS_TechnicianId_AreaId",
                table: "TECHNICIAN_AREAS",
                columns: new[] { "TechnicianId", "AreaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIAN_SKILLS_ServiceCategoryId",
                table: "TECHNICIAN_SKILLS",
                column: "ServiceCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIAN_SKILLS_TechnicianId_ServiceCategoryId",
                table: "TECHNICIAN_SKILLS",
                columns: new[] { "TechnicianId", "ServiceCategoryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIAN_VERIFICATION_DOCS_TechnicianId_DocType",
                table: "TECHNICIAN_VERIFICATION_DOCS",
                columns: new[] { "TechnicianId", "DocType" });

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIANS_NormalizedEmail",
                table: "TECHNICIANS",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TECHNICIANS_VerificationStatus_Status_DeletedAt",
                table: "TECHNICIANS",
                columns: new[] { "VerificationStatus", "Status", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WORK_PHOTOS_BookingId_Type",
                table: "WORK_PHOTOS",
                columns: new[] { "BookingId", "Type" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMINS");

            migrationBuilder.DropTable(
                name: "AI_ANALYSES");

            migrationBuilder.DropTable(
                name: "AUDIT_LOGS");

            migrationBuilder.DropTable(
                name: "AVAILABILITY_SLOTS");

            migrationBuilder.DropTable(
                name: "CHAT_MESSAGES");

            migrationBuilder.DropTable(
                name: "COMMUNITY_COMMENTS");

            migrationBuilder.DropTable(
                name: "COMPLAINT_EVIDENCE");

            migrationBuilder.DropTable(
                name: "EMAIL_REGISTRY");

            migrationBuilder.DropTable(
                name: "FAVORITES");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_KEYS");

            migrationBuilder.DropTable(
                name: "LOCATION_LOGS");

            migrationBuilder.DropTable(
                name: "MESSAGES");

            migrationBuilder.DropTable(
                name: "NOTIFICATIONS");

            migrationBuilder.DropTable(
                name: "PASSWORD_RESET_TOKENS");

            migrationBuilder.DropTable(
                name: "PAYMENT_PROOFS");

            migrationBuilder.DropTable(
                name: "PAYOUTS");

            migrationBuilder.DropTable(
                name: "PLATFORM_SETTINGS");

            migrationBuilder.DropTable(
                name: "REFRESH_TOKENS");

            migrationBuilder.DropTable(
                name: "REQUEST_IMAGES");

            migrationBuilder.DropTable(
                name: "REVIEWS");

            migrationBuilder.DropTable(
                name: "TECHNICIAN_AREAS");

            migrationBuilder.DropTable(
                name: "TECHNICIAN_SKILLS");

            migrationBuilder.DropTable(
                name: "TECHNICIAN_VERIFICATION_DOCS");

            migrationBuilder.DropTable(
                name: "WORK_PHOTOS");

            migrationBuilder.DropTable(
                name: "CHAT_SESSIONS");

            migrationBuilder.DropTable(
                name: "COMMUNITY_POSTS");

            migrationBuilder.DropTable(
                name: "COMPLAINTS");

            migrationBuilder.DropTable(
                name: "PAYMENTS");

            migrationBuilder.DropTable(
                name: "BOOKINGS");

            migrationBuilder.DropTable(
                name: "SERVICE_REQUESTS");

            migrationBuilder.DropTable(
                name: "TECHNICIANS");

            migrationBuilder.DropTable(
                name: "CUSTOMERS");

            migrationBuilder.DropTable(
                name: "SERVICES");

            migrationBuilder.DropTable(
                name: "AREAS");

            migrationBuilder.DropTable(
                name: "SERVICE_CATEGORIES");

            migrationBuilder.DropTable(
                name: "GOVERNORATES");
        }
    }
}
