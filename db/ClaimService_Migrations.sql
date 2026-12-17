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
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE TABLE [ApiLogs] (
        [ApiLogId] bigint NOT NULL IDENTITY,
        [TraceId] varchar(64) NULL,
        [HttpMethod] varchar(10) NULL,
        [RequestPath] nvarchar(500) NULL,
        [QueryString] nvarchar(2000) NULL,
        [RequestBody] nvarchar(max) NULL,
        [ResponseBody] nvarchar(max) NULL,
        [StatusCode] int NOT NULL,
        [RequestHeaders] nvarchar(max) NULL,
        [ResponseHeaders] nvarchar(max) NULL,
        [ClientIp] varchar(64) NULL,
        [UserAgent] nvarchar(500) NULL,
        [UserName] nvarchar(256) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [DurationMs] bigint NOT NULL,
        CONSTRAINT [PK_ApiLogs] PRIMARY KEY ([ApiLogId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE TABLE [SendOtp] (
        [OtpId] uniqueidentifier NOT NULL,
        [OtpTo] varchar(20) NOT NULL,
        [OtpCodeHash] varchar(64) NOT NULL,
        [RefCode] varchar(10) NULL,
        [OtpType] int NULL,
        [Channel] varchar(10) NOT NULL,
        [IsUsed] bit NOT NULL,
        [IsVerify] bit NOT NULL,
        [Attempts] int NOT NULL,
        [LockedUntil] datetime2 NULL,
        [UserId] uniqueidentifier NULL,
        [CreateBy] nvarchar(50) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [ExpiresDate] datetime2 NOT NULL,
        [UpdateDate] datetime2 NULL,
        [ConcurrencyStamp] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_SendOtp] PRIMARY KEY ([OtpId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE TABLE [SmsLogs] (
        [SmsLogId] uniqueidentifier NOT NULL,
        [TraceId] varchar(64) NULL,
        [MessageType] varchar(20) NOT NULL,
        [OtpId] uniqueidentifier NULL,
        [MobileNo] varchar(20) NOT NULL,
        [Message] nvarchar(1000) NULL,
        [IsSuccess] bit NOT NULL,
        [HttpStatusCode] int NULL,
        [ProviderStatus] varchar(20) NULL,
        [ProviderMessageId] varchar(100) NULL,
        [ProviderTaskId] varchar(100) NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [DurationMs] bigint NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_SmsLogs] PRIMARY KEY ([SmsLogId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApiLogs_CreatedAt] ON [ApiLogs] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApiLogs_TraceId] ON [ApiLogs] ([TraceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SendOtp_OtpTo_CreatedDate] ON [SendOtp] ([OtpTo], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SendOtp_OtpTo_LockedUntil] ON [SendOtp] ([OtpTo], [LockedUntil]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SmsLogs_MobileNo_CreatedDate] ON [SmsLogs] ([MobileNo], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SmsLogs_OtpId] ON [SmsLogs] ([OtpId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SmsLogs_TraceId] ON [SmsLogs] ([TraceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214081843_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214081843_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214091521_AddNotificationLogs'
)
BEGIN
    CREATE TABLE [NotificationLogs] (
        [NotificationLogId] uniqueidentifier NOT NULL,
        [TraceId] varchar(64) NULL,
        [BatchId] uniqueidentifier NOT NULL,
        [SendType] varchar(20) NOT NULL,
        [Target] varchar(4096) NOT NULL,
        [Title] nvarchar(200) NULL,
        [Body] nvarchar(1000) NULL,
        [Data] nvarchar(4000) NULL,
        [IsSuccess] bit NOT NULL,
        [ProviderMessageId] varchar(200) NULL,
        [ErrorCode] varchar(50) NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [DurationMs] bigint NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_NotificationLogs] PRIMARY KEY ([NotificationLogId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214091521_AddNotificationLogs'
)
BEGIN
    CREATE INDEX [IX_NotificationLogs_BatchId] ON [NotificationLogs] ([BatchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214091521_AddNotificationLogs'
)
BEGIN
    CREATE INDEX [IX_NotificationLogs_CreatedDate] ON [NotificationLogs] ([CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214091521_AddNotificationLogs'
)
BEGIN
    CREATE INDEX [IX_NotificationLogs_TraceId] ON [NotificationLogs] ([TraceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214091521_AddNotificationLogs'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214091521_AddNotificationLogs', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    CREATE TABLE [BroadcastNotifications] (
        [BroadcastId] uniqueidentifier NOT NULL,
        [BroadcastType] varchar(20) NOT NULL,
        [Topic] varchar(900) NULL,
        [TotalCount] int NOT NULL,
        [SuccessCount] int NOT NULL,
        [FailureCount] int NOT NULL,
        [ProviderMessageId] varchar(200) NULL,
        [ErrorCode] varchar(50) NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [ImageUrl] nvarchar(1000) NULL,
        [IconUrl] nvarchar(1000) NULL,
        [ClickUrl] nvarchar(1000) NULL,
        [ClickLabel] nvarchar(30) NULL,
        [Reference] nvarchar(50) NULL,
        [Category] varchar(30) NULL,
        [Data] nvarchar(4000) NULL,
        [Priority] varchar(10) NOT NULL,
        [Status] varchar(20) NOT NULL,
        [TraceId] varchar(64) NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_BroadcastNotifications] PRIMARY KEY ([BroadcastId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    CREATE TABLE [PersonalNotifications] (
        [NotificationId] uniqueidentifier NOT NULL,
        [UserId] nvarchar(100) NULL,
        [Token] varchar(4096) NOT NULL,
        [ProviderMessageId] varchar(200) NULL,
        [ErrorCode] varchar(50) NULL,
        [IsRead] bit NOT NULL,
        [ReadDate] datetime2 NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [ImageUrl] nvarchar(1000) NULL,
        [IconUrl] nvarchar(1000) NULL,
        [ClickUrl] nvarchar(1000) NULL,
        [ClickLabel] nvarchar(30) NULL,
        [Reference] nvarchar(50) NULL,
        [Category] varchar(30) NULL,
        [Data] nvarchar(4000) NULL,
        [Priority] varchar(10) NOT NULL,
        [Status] varchar(20) NOT NULL,
        [TraceId] varchar(64) NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_PersonalNotifications] PRIMARY KEY ([NotificationId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    CREATE INDEX [IX_BroadcastNotifications_BroadcastType_CreatedDate] ON [BroadcastNotifications] ([BroadcastType], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    CREATE INDEX [IX_BroadcastNotifications_CreatedDate] ON [BroadcastNotifications] ([CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    CREATE INDEX [IX_PersonalNotifications_CreatedDate] ON [PersonalNotifications] ([CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    CREATE INDEX [IX_PersonalNotifications_UserId_CreatedDate] ON [PersonalNotifications] ([UserId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215041347_AddPersonalAndBroadcastNotifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215041347_AddPersonalAndBroadcastNotifications', N'10.0.16');
END;

COMMIT;
GO

