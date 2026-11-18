IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [ADMINS] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [NormalizedEmail] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(512) NOT NULL,
        [Status] nvarchar(40) NOT NULL,
        [FailedLoginAttempts] int NOT NULL,
        [LockoutEndUtc] datetime2 NULL,
        [PasswordChangedAt] datetime2 NULL,
        [LastLoginAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ADMINS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ADMINS_Status] CHECK ([Status] IN ('Active', 'Blocked'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [AUDIT_LOGS] (
        [Id] int NOT NULL IDENTITY,
        [AdminId] int NOT NULL,
        [AdminEmail] nvarchar(256) NOT NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityType] nvarchar(60) NOT NULL,
        [EntityId] nvarchar(60) NULL,
        [MetadataJson] nvarchar(max) NULL,
        [IpAddress] nvarchar(64) NULL,
        [CorrelationId] nvarchar(64) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AUDIT_LOGS] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [CHAT_SESSIONS] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerRole] nvarchar(20) NOT NULL,
        [OwnerId] int NOT NULL,
        [Language] nvarchar(2) NULL,
        [MessageCount] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [LastActivityAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CHAT_SESSIONS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CHAT_SESSIONS_OwnerRole] CHECK ([OwnerRole] IN ('Customer', 'Technician', 'Admin'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [EMAIL_REGISTRY] (
        [Id] int NOT NULL IDENTITY,
        [NormalizedEmail] nvarchar(256) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [AccountId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_EMAIL_REGISTRY] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EMAIL_REGISTRY_Role] CHECK ([Role] IN ('Customer', 'Technician', 'Admin'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [GOVERNORATES] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(10) NOT NULL,
        [NameAr] nvarchar(100) NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_GOVERNORATES] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [IDEMPOTENCY_KEYS] (
        [Id] int NOT NULL IDENTITY,
        [Key] nvarchar(128) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [AccountId] int NOT NULL,
        [Endpoint] nvarchar(200) NOT NULL,
        [RequestHash] nvarchar(128) NOT NULL,
        [ResponseStatusCode] int NULL,
        [ResponseBody] nvarchar(max) NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [CompletedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_IDEMPOTENCY_KEYS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_IDEMPOTENCY_KEYS_Role] CHECK ([Role] IN ('Customer', 'Technician', 'Admin'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [NOTIFICATIONS] (
        [Id] int NOT NULL IDENTITY,
        [RecipientRole] nvarchar(20) NOT NULL,
        [RecipientId] int NOT NULL,
        [Type] nvarchar(40) NOT NULL,
        [ReferenceType] nvarchar(40) NULL,
        [ReferenceId] int NULL,
        [DataJson] nvarchar(max) NULL,
        [IsRead] bit NOT NULL,
        [ReadAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_NOTIFICATIONS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_NOTIFICATIONS_RecipientRole] CHECK ([RecipientRole] IN ('Customer', 'Technician', 'Admin')),
        CONSTRAINT [CK_NOTIFICATIONS_Type] CHECK ([Type] IN ('BookingRequested', 'BookingAccepted', 'BookingDeclined', 'BookingCancelled', 'BookingStatusChanged', 'TechnicianOnTheWay', 'PaymentProofSubmitted', 'PaymentConfirmed', 'PaymentRejected', 'CashConfirmedByCustomer', 'ComplaintStatusUpdated', 'VerificationApproved', 'VerificationRejected', 'NewMessage', 'PayoutPaid', 'BookingClosed', 'ReviewReceived', 'AccountBlocked'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [PASSWORD_RESET_TOKENS] (
        [Id] int NOT NULL IDENTITY,
        [Role] nvarchar(20) NOT NULL,
        [AccountId] int NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [UsedAt] datetime2 NULL,
        [InvalidatedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PASSWORD_RESET_TOKENS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PASSWORD_RESET_TOKENS_Role] CHECK ([Role] IN ('Customer', 'Technician', 'Admin'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [PLATFORM_SETTINGS] (
        [Id] int NOT NULL IDENTITY,
        [Key] nvarchar(60) NOT NULL,
        [Value] nvarchar(500) NOT NULL,
        [Description] nvarchar(300) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [UpdatedByAdminId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PLATFORM_SETTINGS] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [REFRESH_TOKENS] (
        [Id] int NOT NULL IDENTITY,
        [TokenHash] nvarchar(128) NOT NULL,
        [FamilyId] uniqueidentifier NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [AccountId] int NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [RevokedAt] datetime2 NULL,
        [RevokeReason] nvarchar(50) NULL,
        [ReplacedByTokenHash] nvarchar(128) NULL,
        [CreatedByIp] nvarchar(64) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_REFRESH_TOKENS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_REFRESH_TOKENS_Role] CHECK ([Role] IN ('Customer', 'Technician', 'Admin'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [SERVICE_CATEGORIES] (
        [Id] int NOT NULL IDENTITY,
        [Slug] nvarchar(50) NOT NULL,
        [NameAr] nvarchar(100) NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [DescriptionAr] nvarchar(500) NULL,
        [DescriptionEn] nvarchar(500) NULL,
        [IconKey] nvarchar(40) NOT NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SERVICE_CATEGORIES] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [TECHNICIANS] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Nickname] nvarchar(40) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [NormalizedEmail] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(512) NOT NULL,
        [Phone] nvarchar(20) NULL,
        [PreferredLanguage] nvarchar(2) NOT NULL,
        [Bio] nvarchar(1000) NULL,
        [YearsOfExperience] int NOT NULL,
        [ProfilePhotoPath] nvarchar(300) NULL,
        [ProfilePhotoContentType] nvarchar(100) NULL,
        [VerificationStatus] nvarchar(40) NOT NULL,
        [VerificationNote] nvarchar(1000) NULL,
        [VerifiedAt] datetime2 NULL,
        [VerifiedByAdminId] int NULL,
        [Status] nvarchar(40) NOT NULL,
        [BlockReason] nvarchar(1000) NULL,
        [BlockedAt] datetime2 NULL,
        [DeletedAt] datetime2 NULL,
        [DeleteReason] nvarchar(1000) NULL,
        [IsAvailable] bit NOT NULL,
        [AverageRating] decimal(3,2) NOT NULL,
        [RatingCount] int NOT NULL,
        [PenaltyPoints] int NOT NULL,
        [FailedLoginAttempts] int NOT NULL,
        [LockoutEndUtc] datetime2 NULL,
        [PasswordChangedAt] datetime2 NULL,
        [LastLoginAt] datetime2 NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [ConcurrencyStamp] nvarchar(64) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TECHNICIANS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TECHNICIANS_AverageRating] CHECK ([AverageRating] >= 0 AND [AverageRating] <= 5),
        CONSTRAINT [CK_TECHNICIANS_Status] CHECK ([Status] IN ('Active', 'Blocked')),
        CONSTRAINT [CK_TECHNICIANS_VerificationStatus] CHECK ([VerificationStatus] IN ('PendingVerification', 'Verified', 'Rejected'))
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [CHAT_MESSAGES] (
        [Id] int NOT NULL IDENTITY,
        [SessionId] uniqueidentifier NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [Content] nvarchar(4000) NOT NULL,
        [StructuredJson] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CHAT_MESSAGES] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CHAT_MESSAGES_Role] CHECK ([Role] IN ('User', 'Assistant')),
        CONSTRAINT [FK_CHAT_MESSAGES_CHAT_SESSIONS_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [CHAT_SESSIONS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [AREAS] (
        [Id] int NOT NULL IDENTITY,
        [GovernorateId] int NOT NULL,
        [NameAr] nvarchar(100) NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AREAS] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AREAS_GOVERNORATES_GovernorateId] FOREIGN KEY ([GovernorateId]) REFERENCES [GOVERNORATES] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [SERVICES] (
        [Id] int NOT NULL IDENTITY,
        [CategoryId] int NOT NULL,
        [NameAr] nvarchar(150) NOT NULL,
        [NameEn] nvarchar(150) NOT NULL,
        [DescriptionAr] nvarchar(1000) NULL,
        [DescriptionEn] nvarchar(1000) NULL,
        [PricingUnit] nvarchar(10) NOT NULL,
        [BasePrice] decimal(12,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL DEFAULT N'EGP',
        [IsActive] bit NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SERVICES] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SERVICES_BasePrice] CHECK ([BasePrice] > 0),
        CONSTRAINT [CK_SERVICES_PricingUnit] CHECK ([PricingUnit] IN ('DAY', 'METER', 'PIECE', 'FIXED')),
        CONSTRAINT [FK_SERVICES_SERVICE_CATEGORIES_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [SERVICE_CATEGORIES] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [AVAILABILITY_SLOTS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [DayOfWeek] int NOT NULL,
        [StartTime] time NOT NULL,
        [EndTime] time NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AVAILABILITY_SLOTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AVAILABILITY_SLOTS_DayOfWeek] CHECK ([DayOfWeek] BETWEEN 0 AND 6),
        CONSTRAINT [FK_AVAILABILITY_SLOTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [COMMUNITY_POSTS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [Tags] nvarchar(200) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ModeratedByAdminId] int NULL,
        [ModerationReason] nvarchar(500) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMMUNITY_POSTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMMUNITY_POSTS_Status] CHECK ([Status] IN ('Visible', 'Hidden', 'Deleted')),
        CONSTRAINT [FK_COMMUNITY_POSTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [TECHNICIAN_SKILLS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [ServiceCategoryId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TECHNICIAN_SKILLS] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TECHNICIAN_SKILLS_SERVICE_CATEGORIES_ServiceCategoryId] FOREIGN KEY ([ServiceCategoryId]) REFERENCES [SERVICE_CATEGORIES] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TECHNICIAN_SKILLS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [TECHNICIAN_VERIFICATION_DOCS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [DocType] nvarchar(30) NOT NULL,
        [StoragePath] nvarchar(300) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [OriginalFileName] nvarchar(200) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TECHNICIAN_VERIFICATION_DOCS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TECHNICIAN_VERIFICATION_DOCS_DocType] CHECK ([DocType] IN ('PROFILE_PHOTO', 'NATIONAL_ID_FRONT', 'NATIONAL_ID_BACK', 'CERTIFICATE')),
        CONSTRAINT [FK_TECHNICIAN_VERIFICATION_DOCS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [CUSTOMERS] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [NormalizedEmail] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(512) NOT NULL,
        [Phone] nvarchar(20) NULL,
        [PreferredLanguage] nvarchar(2) NOT NULL,
        [GovernorateId] int NULL,
        [AreaId] int NULL,
        [Address] nvarchar(300) NULL,
        [Status] nvarchar(40) NOT NULL,
        [BlockReason] nvarchar(1000) NULL,
        [BlockedAt] datetime2 NULL,
        [DeletedAt] datetime2 NULL,
        [DeleteReason] nvarchar(1000) NULL,
        [FailedLoginAttempts] int NOT NULL,
        [LockoutEndUtc] datetime2 NULL,
        [PasswordChangedAt] datetime2 NULL,
        [LastLoginAt] datetime2 NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CUSTOMERS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CUSTOMERS_Status] CHECK ([Status] IN ('Active', 'Blocked')),
        CONSTRAINT [FK_CUSTOMERS_AREAS_AreaId] FOREIGN KEY ([AreaId]) REFERENCES [AREAS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CUSTOMERS_GOVERNORATES_GovernorateId] FOREIGN KEY ([GovernorateId]) REFERENCES [GOVERNORATES] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [TECHNICIAN_AREAS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [AreaId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TECHNICIAN_AREAS] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TECHNICIAN_AREAS_AREAS_AreaId] FOREIGN KEY ([AreaId]) REFERENCES [AREAS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TECHNICIAN_AREAS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [COMMUNITY_COMMENTS] (
        [Id] int NOT NULL IDENTITY,
        [PostId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [Content] nvarchar(2000) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ModeratedByAdminId] int NULL,
        [ModerationReason] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMMUNITY_COMMENTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMMUNITY_COMMENTS_Status] CHECK ([Status] IN ('Visible', 'Hidden', 'Deleted')),
        CONSTRAINT [FK_COMMUNITY_COMMENTS_COMMUNITY_POSTS_PostId] FOREIGN KEY ([PostId]) REFERENCES [COMMUNITY_POSTS] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_COMMUNITY_COMMENTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [FAVORITES] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_FAVORITES] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FAVORITES_CUSTOMERS_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [CUSTOMERS] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_FAVORITES_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [SERVICE_REQUESTS] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [CategoryId] int NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [GovernorateId] int NOT NULL,
        [AreaId] int NOT NULL,
        [Address] nvarchar(300) NOT NULL,
        [Latitude] decimal(9,6) NULL,
        [Longitude] decimal(9,6) NULL,
        [PreferredDate] datetime2 NOT NULL,
        [IsUrgent] bit NOT NULL,
        [Quantity] decimal(9,2) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SERVICE_REQUESTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SERVICE_REQUESTS_Quantity] CHECK ([Quantity] > 0),
        CONSTRAINT [CK_SERVICE_REQUESTS_Status] CHECK ([Status] IN ('Open', 'Booked', 'Completed', 'Cancelled')),
        CONSTRAINT [FK_SERVICE_REQUESTS_AREAS_AreaId] FOREIGN KEY ([AreaId]) REFERENCES [AREAS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SERVICE_REQUESTS_CUSTOMERS_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [CUSTOMERS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SERVICE_REQUESTS_GOVERNORATES_GovernorateId] FOREIGN KEY ([GovernorateId]) REFERENCES [GOVERNORATES] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SERVICE_REQUESTS_SERVICES_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [SERVICES] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SERVICE_REQUESTS_SERVICE_CATEGORIES_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [SERVICE_CATEGORIES] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [AI_ANALYSES] (
        [Id] int NOT NULL IDENTITY,
        [ServiceRequestId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [PredictedCategory] nvarchar(50) NULL,
        [PredictedCategoryId] int NULL,
        [Confidence] decimal(5,4) NOT NULL,
        [ClarificationAnswers] nvarchar(max) NULL,
        [AiSummary] nvarchar(1000) NULL,
        [ModelVersion] nvarchar(100) NOT NULL,
        [Provider] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AI_ANALYSES] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AI_ANALYSES_Confidence] CHECK ([Confidence] >= 0 AND [Confidence] <= 1),
        CONSTRAINT [CK_AI_ANALYSES_Status] CHECK ([Status] IN ('Completed', 'Unavailable', 'Failed')),
        CONSTRAINT [FK_AI_ANALYSES_SERVICE_REQUESTS_ServiceRequestId] FOREIGN KEY ([ServiceRequestId]) REFERENCES [SERVICE_REQUESTS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [BOOKINGS] (
        [Id] int NOT NULL IDENTITY,
        [ServiceRequestId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ServiceId] int NOT NULL,
        [ServiceNameAr] nvarchar(150) NOT NULL,
        [ServiceNameEn] nvarchar(150) NOT NULL,
        [PricingUnit] nvarchar(10) NOT NULL,
        [UnitPrice] decimal(12,2) NOT NULL,
        [Quantity] decimal(9,2) NOT NULL,
        [BaseAmount] decimal(12,2) NOT NULL,
        [IsUrgent] bit NOT NULL,
        [UrgentRate] decimal(5,4) NOT NULL,
        [UrgentFee] decimal(12,2) NOT NULL,
        [TotalAmount] decimal(12,2) NOT NULL,
        [CommissionRate] decimal(5,4) NOT NULL,
        [CommissionAmount] decimal(12,2) NOT NULL,
        [TechnicianPayout] decimal(12,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [AcceptedAt] datetime2 NULL,
        [DeclinedAt] datetime2 NULL,
        [DeclineReason] nvarchar(500) NULL,
        [CancelledAt] datetime2 NULL,
        [CancelReason] nvarchar(500) NULL,
        [OnTheWayAt] datetime2 NULL,
        [ArrivedAt] datetime2 NULL,
        [StartedAt] datetime2 NULL,
        [CompletedAt] datetime2 NULL,
        [ClosedAt] datetime2 NULL,
        [ClosedByAdminId] int NULL,
        [TrackingConsentAt] datetime2 NULL,
        [TrackingActive] bit NOT NULL,
        [TrackingStoppedAt] datetime2 NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BOOKINGS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BOOKINGS_Amounts] CHECK ([UnitPrice] > 0 AND [BaseAmount] >= 0 AND [UrgentFee] >= 0 AND [TotalAmount] >= 0 AND [CommissionAmount] >= 0 AND [TechnicianPayout] >= 0),
        CONSTRAINT [CK_BOOKINGS_PricingUnit] CHECK ([PricingUnit] IN ('DAY', 'METER', 'PIECE', 'FIXED')),
        CONSTRAINT [CK_BOOKINGS_Quantity] CHECK ([Quantity] > 0),
        CONSTRAINT [CK_BOOKINGS_Status] CHECK ([Status] IN ('REQUESTED', 'ACCEPTED', 'DECLINED', 'CANCELLED', 'ON_THE_WAY', 'ARRIVED', 'IN_PROGRESS', 'COMPLETED', 'CLOSED')),
        CONSTRAINT [FK_BOOKINGS_CUSTOMERS_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [CUSTOMERS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BOOKINGS_SERVICE_REQUESTS_ServiceRequestId] FOREIGN KEY ([ServiceRequestId]) REFERENCES [SERVICE_REQUESTS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BOOKINGS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [REQUEST_IMAGES] (
        [Id] int NOT NULL IDENTITY,
        [ServiceRequestId] int NOT NULL,
        [StoragePath] nvarchar(300) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_REQUEST_IMAGES] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_REQUEST_IMAGES_SERVICE_REQUESTS_ServiceRequestId] FOREIGN KEY ([ServiceRequestId]) REFERENCES [SERVICE_REQUESTS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [COMPLAINTS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [Subject] nvarchar(150) NOT NULL,
        [Description] nvarchar(3000) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ResolutionAction] nvarchar(30) NULL,
        [ResolutionNote] nvarchar(2000) NULL,
        [RefundAmount] decimal(12,2) NULL,
        [ResolvedAt] datetime2 NULL,
        [ResolvedByAdminId] int NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMPLAINTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMPLAINTS_ResolutionAction] CHECK ([ResolutionAction] IS NULL OR [ResolutionAction] IN ('REFUND', 'TECHNICIAN_PENALTY', 'BLOCK_TECHNICIAN')),
        CONSTRAINT [CK_COMPLAINTS_Status] CHECK ([Status] IN ('OPEN', 'UNDER_REVIEW', 'RESOLVED')),
        CONSTRAINT [FK_COMPLAINTS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_COMPLAINTS_CUSTOMERS_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [CUSTOMERS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_COMPLAINTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [LOCATION_LOGS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [Latitude] decimal(9,6) NOT NULL,
        [Longitude] decimal(9,6) NOT NULL,
        [AccuracyMeters] decimal(8,1) NULL,
        [RecordedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_LOCATION_LOGS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LOCATION_LOGS_Coordinates] CHECK ([Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180),
        CONSTRAINT [FK_LOCATION_LOGS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [MESSAGES] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [SenderRole] nvarchar(20) NOT NULL,
        [SenderId] int NOT NULL,
        [Content] nvarchar(2000) NOT NULL,
        [SentAt] datetime2 NOT NULL,
        [ReadAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_MESSAGES] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MESSAGES_SenderRole] CHECK ([SenderRole] IN ('Customer', 'Technician', 'Admin')),
        CONSTRAINT [FK_MESSAGES_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [PAYMENTS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [Method] nvarchar(20) NOT NULL,
        [Status] nvarchar(40) NOT NULL,
        [Amount] decimal(12,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [ProviderName] nvarchar(40) NOT NULL,
        [ProviderReference] nvarchar(100) NULL,
        [CustomerCashConfirmedAt] datetime2 NULL,
        [ConfirmedAt] datetime2 NULL,
        [ConfirmedByAdminId] int NULL,
        [RejectedAt] datetime2 NULL,
        [RejectedByAdminId] int NULL,
        [RejectionReason] nvarchar(500) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PAYMENTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PAYMENTS_Amount] CHECK ([Amount] >= 0),
        CONSTRAINT [CK_PAYMENTS_Method] CHECK ([Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')),
        CONSTRAINT [CK_PAYMENTS_Status] CHECK ([Status] IN ('PENDING_PAYMENT', 'PROOF_SUBMITTED', 'CASH_CONFIRMED_BY_CUSTOMER', 'CONFIRMED', 'REJECTED')),
        CONSTRAINT [FK_PAYMENTS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [REVIEWS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_REVIEWS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_REVIEWS_Rating] CHECK ([Rating] BETWEEN 1 AND 5),
        CONSTRAINT [FK_REVIEWS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_REVIEWS_CUSTOMERS_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [CUSTOMERS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_REVIEWS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [WORK_PHOTOS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [Type] nvarchar(10) NOT NULL,
        [StoragePath] nvarchar(300) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_WORK_PHOTOS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_WORK_PHOTOS_Type] CHECK ([Type] IN ('BEFORE', 'AFTER')),
        CONSTRAINT [FK_WORK_PHOTOS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [COMPLAINT_EVIDENCE] (
        [Id] int NOT NULL IDENTITY,
        [ComplaintId] int NOT NULL,
        [StoragePath] nvarchar(300) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [OriginalFileName] nvarchar(200) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMPLAINT_EVIDENCE] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_COMPLAINT_EVIDENCE_COMPLAINTS_ComplaintId] FOREIGN KEY ([ComplaintId]) REFERENCES [COMPLAINTS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [PAYMENT_PROOFS] (
        [Id] int NOT NULL IDENTITY,
        [PaymentId] int NOT NULL,
        [StoragePath] nvarchar(300) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [OriginalFileName] nvarchar(200) NULL,
        [Note] nvarchar(500) NULL,
        [TransferReference] nvarchar(100) NULL,
        [IsSuperseded] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PAYMENT_PROOFS] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PAYMENT_PROOFS_PAYMENTS_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [PAYMENTS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE TABLE [PAYOUTS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [PaymentId] int NOT NULL,
        [TotalAmount] decimal(12,2) NOT NULL,
        [CommissionAmount] decimal(12,2) NOT NULL,
        [PayoutAmount] decimal(12,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [PaidAt] datetime2 NULL,
        [PaidByAdminId] int NULL,
        [BankTransferReference] nvarchar(100) NULL,
        [Note] nvarchar(500) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PAYOUTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PAYOUTS_Amounts] CHECK ([TotalAmount] >= 0 AND [CommissionAmount] >= 0 AND [PayoutAmount] >= 0),
        CONSTRAINT [CK_PAYOUTS_Status] CHECK ([Status] IN ('PENDING', 'PAID')),
        CONSTRAINT [FK_PAYOUTS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PAYOUTS_PAYMENTS_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [PAYMENTS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PAYOUTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ADMINS_NormalizedEmail] ON [ADMINS] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AI_ANALYSES_ServiceRequestId] ON [AI_ANALYSES] ([ServiceRequestId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AREAS_GovernorateId] ON [AREAS] ([GovernorateId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AREAS_GovernorateId_NameEn] ON [AREAS] ([GovernorateId], [NameEn]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AUDIT_LOGS_AdminId] ON [AUDIT_LOGS] ([AdminId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AUDIT_LOGS_CreatedAt] ON [AUDIT_LOGS] ([CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AUDIT_LOGS_EntityType_EntityId] ON [AUDIT_LOGS] ([EntityType], [EntityId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AVAILABILITY_SLOTS_TechnicianId_DayOfWeek] ON [AVAILABILITY_SLOTS] ([TechnicianId], [DayOfWeek]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BOOKINGS_CustomerId_Status] ON [BOOKINGS] ([CustomerId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BOOKINGS_ServiceRequestId] ON [BOOKINGS] ([ServiceRequestId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BOOKINGS_Status_CreatedAt] ON [BOOKINGS] ([Status], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BOOKINGS_TechnicianId_Status] ON [BOOKINGS] ([TechnicianId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CHAT_MESSAGES_SessionId_CreatedAt] ON [CHAT_MESSAGES] ([SessionId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CHAT_SESSIONS_LastActivityAt] ON [CHAT_SESSIONS] ([LastActivityAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CHAT_SESSIONS_OwnerRole_OwnerId] ON [CHAT_SESSIONS] ([OwnerRole], [OwnerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMMUNITY_COMMENTS_PostId_CreatedAt] ON [COMMUNITY_COMMENTS] ([PostId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMMUNITY_COMMENTS_TechnicianId] ON [COMMUNITY_COMMENTS] ([TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMMUNITY_POSTS_Status_CreatedAt] ON [COMMUNITY_POSTS] ([Status], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMMUNITY_POSTS_TechnicianId] ON [COMMUNITY_POSTS] ([TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMPLAINT_EVIDENCE_ComplaintId] ON [COMPLAINT_EVIDENCE] ([ComplaintId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMPLAINTS_BookingId_Status] ON [COMPLAINTS] ([BookingId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMPLAINTS_CustomerId] ON [COMPLAINTS] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMPLAINTS_Status_CreatedAt] ON [COMPLAINTS] ([Status], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_COMPLAINTS_TechnicianId] ON [COMPLAINTS] ([TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CUSTOMERS_AreaId] ON [CUSTOMERS] ([AreaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CUSTOMERS_DeletedAt] ON [CUSTOMERS] ([DeletedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CUSTOMERS_GovernorateId] ON [CUSTOMERS] ([GovernorateId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CUSTOMERS_NormalizedEmail] ON [CUSTOMERS] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EMAIL_REGISTRY_NormalizedEmail] ON [EMAIL_REGISTRY] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EMAIL_REGISTRY_Role_AccountId] ON [EMAIL_REGISTRY] ([Role], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FAVORITES_CustomerId_TechnicianId] ON [FAVORITES] ([CustomerId], [TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_FAVORITES_TechnicianId] ON [FAVORITES] ([TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GOVERNORATES_Code] ON [GOVERNORATES] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IDEMPOTENCY_KEYS_ExpiresAt] ON [IDEMPOTENCY_KEYS] ([ExpiresAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IDEMPOTENCY_KEYS_Role_AccountId_Key] ON [IDEMPOTENCY_KEYS] ([Role], [AccountId], [Key]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LOCATION_LOGS_BookingId_RecordedAt] ON [LOCATION_LOGS] ([BookingId], [RecordedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LOCATION_LOGS_RecordedAt] ON [LOCATION_LOGS] ([RecordedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_MESSAGES_BookingId_SentAt] ON [MESSAGES] ([BookingId], [SentAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NOTIFICATIONS_RecipientRole_RecipientId_IsRead_CreatedAt] ON [NOTIFICATIONS] ([RecipientRole], [RecipientId], [IsRead], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PASSWORD_RESET_TOKENS_Role_AccountId] ON [PASSWORD_RESET_TOKENS] ([Role], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PASSWORD_RESET_TOKENS_TokenHash] ON [PASSWORD_RESET_TOKENS] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PAYMENT_PROOFS_PaymentId] ON [PAYMENT_PROOFS] ([PaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PAYMENTS_BookingId] ON [PAYMENTS] ([BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PAYMENTS_Status_UpdatedAt] ON [PAYMENTS] ([Status], [UpdatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PAYOUTS_BookingId] ON [PAYOUTS] ([BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PAYOUTS_PaymentId] ON [PAYOUTS] ([PaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PAYOUTS_TechnicianId_Status] ON [PAYOUTS] ([TechnicianId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PLATFORM_SETTINGS_Key] ON [PLATFORM_SETTINGS] ([Key]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_REFRESH_TOKENS_ExpiresAt] ON [REFRESH_TOKENS] ([ExpiresAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_REFRESH_TOKENS_FamilyId] ON [REFRESH_TOKENS] ([FamilyId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_REFRESH_TOKENS_Role_AccountId_RevokedAt] ON [REFRESH_TOKENS] ([Role], [AccountId], [RevokedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_REFRESH_TOKENS_TokenHash] ON [REFRESH_TOKENS] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_REQUEST_IMAGES_ServiceRequestId] ON [REQUEST_IMAGES] ([ServiceRequestId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_REVIEWS_BookingId] ON [REVIEWS] ([BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_REVIEWS_CustomerId] ON [REVIEWS] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_REVIEWS_TechnicianId_CreatedAt] ON [REVIEWS] ([TechnicianId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICE_CATEGORIES_IsActive_SortOrder] ON [SERVICE_CATEGORIES] ([IsActive], [SortOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SERVICE_CATEGORIES_Slug] ON [SERVICE_CATEGORIES] ([Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICE_REQUESTS_AreaId] ON [SERVICE_REQUESTS] ([AreaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICE_REQUESTS_CategoryId_AreaId_Status] ON [SERVICE_REQUESTS] ([CategoryId], [AreaId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICE_REQUESTS_CustomerId_Status] ON [SERVICE_REQUESTS] ([CustomerId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICE_REQUESTS_GovernorateId] ON [SERVICE_REQUESTS] ([GovernorateId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICE_REQUESTS_ServiceId] ON [SERVICE_REQUESTS] ([ServiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICES_CategoryId_IsActive] ON [SERVICES] ([CategoryId], [IsActive]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SERVICES_IsActive] ON [SERVICES] ([IsActive]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TECHNICIAN_AREAS_AreaId] ON [TECHNICIAN_AREAS] ([AreaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TECHNICIAN_AREAS_TechnicianId_AreaId] ON [TECHNICIAN_AREAS] ([TechnicianId], [AreaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TECHNICIAN_SKILLS_ServiceCategoryId] ON [TECHNICIAN_SKILLS] ([ServiceCategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TECHNICIAN_SKILLS_TechnicianId_ServiceCategoryId] ON [TECHNICIAN_SKILLS] ([TechnicianId], [ServiceCategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TECHNICIAN_VERIFICATION_DOCS_TechnicianId_DocType] ON [TECHNICIAN_VERIFICATION_DOCS] ([TechnicianId], [DocType]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TECHNICIANS_NormalizedEmail] ON [TECHNICIANS] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TECHNICIANS_VerificationStatus_Status_DeletedAt] ON [TECHNICIANS] ([VerificationStatus], [Status], [DeletedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WORK_PHOTOS_BookingId_Type] ON [WORK_PHOTOS] ([BookingId], [Type]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109131336_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261109131336_InitialCreate', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYOUTS] DROP CONSTRAINT [CK_PAYOUTS_Status];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYMENTS] DROP CONSTRAINT [CK_PAYMENTS_Status];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [NOTIFICATIONS] DROP CONSTRAINT [CK_NOTIFICATIONS_Type];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYOUTS] ADD [AvailableAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYOUTS] ADD [Method] nvarchar(20) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYOUTS] ADD [RowVersion] rowversion NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYMENTS] ADD [CashReceivedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    ALTER TABLE [PAYMENTS] ADD [CashReceivedByTechnicianId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE TABLE [COMMISSION_DEBTS] (
        [Id] int NOT NULL IDENTITY,
        [BookingId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [PaymentId] int NOT NULL,
        [Amount] decimal(12,2) NOT NULL,
        [SettledAmount] decimal(12,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [SettledAt] datetime2 NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMMISSION_DEBTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMMISSION_DEBTS_Amounts] CHECK ([Amount] >= 0 AND [SettledAmount] >= 0 AND [SettledAmount] <= [Amount]),
        CONSTRAINT [CK_COMMISSION_DEBTS_Status] CHECK ([Status] IN ('OUTSTANDING', 'SETTLED')),
        CONSTRAINT [FK_COMMISSION_DEBTS_BOOKINGS_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [BOOKINGS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_COMMISSION_DEBTS_PAYMENTS_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [PAYMENTS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_COMMISSION_DEBTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE TABLE [COMMISSION_SETTLEMENTS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [DeclaredAmount] decimal(12,2) NOT NULL,
        [VerifiedAmount] decimal(12,2) NULL,
        [Currency] nvarchar(3) NOT NULL,
        [Method] nvarchar(20) NOT NULL,
        [TransferReference] nvarchar(100) NOT NULL,
        [Note] nvarchar(500) NULL,
        [ReceiptStoragePath] nvarchar(300) NULL,
        [ReceiptContentType] nvarchar(100) NULL,
        [ReceiptSizeBytes] bigint NULL,
        [ReceiptFileName] nvarchar(200) NULL,
        [Status] nvarchar(30) NOT NULL,
        [SubmittedAt] datetime2 NOT NULL,
        [ReviewedAt] datetime2 NULL,
        [ReviewedByAdminId] int NULL,
        [RejectionReason] nvarchar(500) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMMISSION_SETTLEMENTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMMISSION_SETTLEMENTS_Amounts] CHECK ([DeclaredAmount] > 0 AND ([VerifiedAmount] IS NULL OR [VerifiedAmount] >= 0)),
        CONSTRAINT [CK_COMMISSION_SETTLEMENTS_Method] CHECK ([Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')),
        CONSTRAINT [CK_COMMISSION_SETTLEMENTS_Status] CHECK ([Status] IN ('PENDING_VERIFICATION', 'VERIFIED', 'REJECTED')),
        CONSTRAINT [FK_COMMISSION_SETTLEMENTS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE TABLE [COMMISSION_SETTLEMENT_ALLOCATIONS] (
        [Id] int NOT NULL IDENTITY,
        [SettlementId] int NOT NULL,
        [DebtId] int NOT NULL,
        [Amount] decimal(12,2) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMMISSION_SETTLEMENT_ALLOCATIONS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMMISSION_SETTLEMENT_ALLOCATIONS_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_COMMISSION_SETTLEMENT_ALLOCATIONS_COMMISSION_DEBTS_DebtId] FOREIGN KEY ([DebtId]) REFERENCES [COMMISSION_DEBTS] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_COMMISSION_SETTLEMENT_ALLOCATIONS_COMMISSION_SETTLEMENTS_SettlementId] FOREIGN KEY ([SettlementId]) REFERENCES [COMMISSION_SETTLEMENTS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    UPDATE PAYMENTS SET Status = 'AWAITING_VERIFICATION' WHERE Status = 'PROOF_SUBMITTED';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    UPDATE PAYMENTS SET Status = 'PAID' WHERE Status = 'CONFIRMED';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    UPDATE PAYMENTS SET Status = 'PENDING_PAYMENT' WHERE Status = 'CASH_CONFIRMED_BY_CUSTOMER';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    UPDATE PAYOUTS SET Status = 'AVAILABLE', AvailableAt = (SELECT b.CompletedAt FROM BOOKINGS b WHERE b.Id = PAYOUTS.BookingId) WHERE Status = 'PENDING' AND EXISTS (SELECT 1 FROM BOOKINGS b WHERE b.Id = PAYOUTS.BookingId AND b.Status IN ('COMPLETED', 'CLOSED')) AND EXISTS (SELECT 1 FROM PAYMENTS p WHERE p.Id = PAYOUTS.PaymentId AND p.Method <> 'CASH');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    EXEC(N'ALTER TABLE [PAYOUTS] ADD CONSTRAINT [CK_PAYOUTS_Method] CHECK ([Method] IS NULL OR [Method] IN (''CASH'', ''BANK_TRANSFER'', ''INSTAPAY''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    EXEC(N'ALTER TABLE [PAYOUTS] ADD CONSTRAINT [CK_PAYOUTS_Status] CHECK ([Status] IN (''PENDING'', ''PAID'', ''AVAILABLE''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE INDEX [IX_PAYMENTS_CashReceivedByTechnicianId] ON [PAYMENTS] ([CashReceivedByTechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    EXEC(N'ALTER TABLE [PAYMENTS] ADD CONSTRAINT [CK_PAYMENTS_Status] CHECK ([Status] IN (''PENDING_PAYMENT'', ''AWAITING_VERIFICATION'', ''PAID'', ''REJECTED''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    EXEC(N'ALTER TABLE [NOTIFICATIONS] ADD CONSTRAINT [CK_NOTIFICATIONS_Type] CHECK ([Type] IN (''BookingRequested'', ''BookingAccepted'', ''BookingDeclined'', ''BookingCancelled'', ''BookingStatusChanged'', ''TechnicianOnTheWay'', ''PaymentProofSubmitted'', ''PaymentConfirmed'', ''PaymentRejected'', ''CashReceivedConfirmed'', ''ComplaintStatusUpdated'', ''VerificationApproved'', ''VerificationRejected'', ''NewMessage'', ''PayoutPaid'', ''BookingClosed'', ''ReviewReceived'', ''AccountBlocked'', ''SettlementSubmitted'', ''SettlementVerified'', ''SettlementRejected'', ''CashConfirmedByCustomer''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE UNIQUE INDEX [IX_COMMISSION_DEBTS_BookingId] ON [COMMISSION_DEBTS] ([BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE UNIQUE INDEX [IX_COMMISSION_DEBTS_PaymentId] ON [COMMISSION_DEBTS] ([PaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE INDEX [IX_COMMISSION_DEBTS_TechnicianId_Status] ON [COMMISSION_DEBTS] ([TechnicianId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE INDEX [IX_COMMISSION_SETTLEMENT_ALLOCATIONS_DebtId] ON [COMMISSION_SETTLEMENT_ALLOCATIONS] ([DebtId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE UNIQUE INDEX [IX_COMMISSION_SETTLEMENT_ALLOCATIONS_SettlementId_DebtId] ON [COMMISSION_SETTLEMENT_ALLOCATIONS] ([SettlementId], [DebtId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE INDEX [IX_COMMISSION_SETTLEMENTS_Status_SubmittedAt] ON [COMMISSION_SETTLEMENTS] ([Status], [SubmittedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE INDEX [IX_COMMISSION_SETTLEMENTS_TechnicianId_Status] ON [COMMISSION_SETTLEMENTS] ([TechnicianId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    CREATE UNIQUE INDEX [IX_COMMISSION_SETTLEMENTS_TechnicianId_TransferReference] ON [COMMISSION_SETTLEMENTS] ([TechnicianId], [TransferReference]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114201638_PaymentRedesign'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114201638_PaymentRedesign', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    ALTER TABLE [NOTIFICATIONS] DROP CONSTRAINT [CK_NOTIFICATIONS_Type];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE TABLE [COMPLAINT_RESPONSES] (
        [Id] int NOT NULL IDENTITY,
        [ComplaintId] int NOT NULL,
        [SenderRole] nvarchar(20) NOT NULL,
        [SenderId] int NOT NULL,
        [Content] nvarchar(2000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_COMPLAINT_RESPONSES] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_COMPLAINT_RESPONSES_SenderRole] CHECK ([SenderRole] IN ('Customer', 'Technician', 'Admin')),
        CONSTRAINT [FK_COMPLAINT_RESPONSES_COMPLAINTS_ComplaintId] FOREIGN KEY ([ComplaintId]) REFERENCES [COMPLAINTS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE TABLE [PAYOUT_DESTINATION_SNAPSHOTS] (
        [Id] int NOT NULL IDENTITY,
        [PayoutId] int NOT NULL,
        [TechnicianId] int NOT NULL,
        [Method] nvarchar(20) NOT NULL,
        [Source] nvarchar(30) NOT NULL,
        [HolderName] nvarchar(120) NOT NULL,
        [BankName] nvarchar(100) NULL,
        [AccountIdentifierEncrypted] nvarchar(600) NOT NULL,
        [AccountIdentifierMasked] nvarchar(120) NOT NULL,
        [IbanEncrypted] nvarchar(400) NULL,
        [IbanMasked] nvarchar(40) NULL,
        [MobileEncrypted] nvarchar(400) NULL,
        [MobileMasked] nvarchar(40) NULL,
        [TransferReference] nvarchar(100) NOT NULL,
        [RecordedAt] datetime2 NOT NULL,
        [RecordedByAdminId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PAYOUT_DESTINATION_SNAPSHOTS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PAYOUT_DESTINATION_SNAPSHOTS_Method] CHECK ([Method] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')),
        CONSTRAINT [CK_PAYOUT_DESTINATION_SNAPSHOTS_Source] CHECK ([Source] IN ('TECHNICIAN_PROFILE', 'ADMIN_ENTERED')),
        CONSTRAINT [FK_PAYOUT_DESTINATION_SNAPSHOTS_PAYOUTS_PayoutId] FOREIGN KEY ([PayoutId]) REFERENCES [PAYOUTS] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE TABLE [TECHNICIAN_PAYOUT_DETAILS] (
        [Id] int NOT NULL IDENTITY,
        [TechnicianId] int NOT NULL,
        [PreferredMethod] nvarchar(20) NOT NULL,
        [InstaPayIdentifierEncrypted] nvarchar(600) NULL,
        [InstaPayIdentifierMasked] nvarchar(120) NULL,
        [InstaPayMobileEncrypted] nvarchar(400) NULL,
        [InstaPayMobileMasked] nvarchar(40) NULL,
        [InstaPayHolderName] nvarchar(120) NULL,
        [BankName] nvarchar(100) NULL,
        [BankBeneficiaryName] nvarchar(120) NULL,
        [BankAccountNumberEncrypted] nvarchar(400) NULL,
        [BankAccountNumberMasked] nvarchar(40) NULL,
        [BankIbanEncrypted] nvarchar(400) NULL,
        [BankIbanMasked] nvarchar(40) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TECHNICIAN_PAYOUT_DETAILS] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TECHNICIAN_PAYOUT_DETAILS_PreferredMethod] CHECK ([PreferredMethod] IN ('CASH', 'BANK_TRANSFER', 'INSTAPAY')),
        CONSTRAINT [FK_TECHNICIAN_PAYOUT_DETAILS_TECHNICIANS_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [TECHNICIANS] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    EXEC(N'ALTER TABLE [NOTIFICATIONS] ADD CONSTRAINT [CK_NOTIFICATIONS_Type] CHECK ([Type] IN (''BookingRequested'', ''BookingAccepted'', ''BookingDeclined'', ''BookingCancelled'', ''BookingStatusChanged'', ''TechnicianOnTheWay'', ''PaymentProofSubmitted'', ''PaymentConfirmed'', ''PaymentRejected'', ''CashReceivedConfirmed'', ''ComplaintStatusUpdated'', ''VerificationApproved'', ''VerificationRejected'', ''NewMessage'', ''PayoutPaid'', ''BookingClosed'', ''ReviewReceived'', ''AccountBlocked'', ''SettlementSubmitted'', ''SettlementVerified'', ''SettlementRejected'', ''CashConfirmedByCustomer'', ''ComplaintResponseAdded''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE INDEX [IX_COMPLAINT_RESPONSES_ComplaintId_CreatedAt] ON [COMPLAINT_RESPONSES] ([ComplaintId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PAYOUT_DESTINATION_SNAPSHOTS_PayoutId] ON [PAYOUT_DESTINATION_SNAPSHOTS] ([PayoutId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE INDEX [IX_PAYOUT_DESTINATION_SNAPSHOTS_TechnicianId] ON [PAYOUT_DESTINATION_SNAPSHOTS] ([TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TECHNICIAN_PAYOUT_DETAILS_TechnicianId] ON [TECHNICIAN_PAYOUT_DETAILS] ([TechnicianId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261118140314_TechnicianPayoutDetailsAndComplaintResponses', N'8.0.11');
END;
GO

COMMIT;
GO

