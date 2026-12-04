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
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [MeetingRequirements] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [ItemCode] nvarchar(max) NULL,
        [ItemName] nvarchar(256) NOT NULL,
        [Category] nvarchar(128) NOT NULL,
        [ServiceCenterCode] nvarchar(128) NOT NULL,
        [DisplayNameItemName] nvarchar(256) NULL,
        [DisplayNameServiceCenter] nvarchar(256) NULL,
        [DisplayNameItemCategory] nvarchar(256) NULL,
        CONSTRAINT [PK_MeetingRequirements] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [Requests] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [RequestType] int NOT NULL,
        [RequestStatus] int NOT NULL,
        [Comment] nvarchar(max) NULL,
        [DocumentSetUrl] nvarchar(2048) NULL,
        [Description] nvarchar(2048) NULL,
        [ServiceId] uniqueidentifier NOT NULL,
        [DocumentMigrationStatus] int NOT NULL,
        [DocumentsPublishedAt] datetime2 NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_Requests] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [ServiceCenters] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [Name] nvarchar(128) NOT NULL,
        [DisplayName] nvarchar(256) NOT NULL,
        [Description] nvarchar(1024) NOT NULL,
        [Code] nvarchar(32) NOT NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_ServiceCenters] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [Services] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [ServiceCenterId] uniqueidentifier NOT NULL,
        [Name] nvarchar(128) NOT NULL,
        [Code] nvarchar(128) NOT NULL,
        [DisplayName] nvarchar(256) NOT NULL,
        [Description] nvarchar(1024) NOT NULL,
        [IsActive] bit NOT NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_Services] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [ServiceWorkflowInstances] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [ServiceWorkflowId] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [CurrentStepId] uniqueidentifier NULL,
        [Status] int NOT NULL,
        [StartedAt] datetime2 NOT NULL,
        [CompletedAt] datetime2 NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_ServiceWorkflowInstances] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [ServiceWorkflows] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [Name] nvarchar(1024) NOT NULL,
        [Code] nvarchar(512) NOT NULL,
        [DisplayName] nvarchar(1024) NOT NULL,
        [LeadTime] nvarchar(128) NOT NULL,
        [LeadTimeType] nvarchar(128) NOT NULL,
        [Description] nvarchar(1024) NOT NULL,
        [IsActive] bit NOT NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_ServiceWorkflows] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [Transcriptions] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [Title] nvarchar(256) NOT NULL,
        [Description] nvarchar(2048) NULL,
        [IsPublic] bit NOT NULL,
        [PublishedToWebCast] bit NOT NULL,
        [DateOfTranscription] datetime2 NOT NULL,
        [EventDate] datetime2 NULL,
        [MediaFile] nvarchar(2048) NULL,
        [Language] nvarchar(16) NOT NULL,
        [InputeFormat] nvarchar(32) NOT NULL,
        [Status] nvarchar(64) NOT NULL,
        [InputSource] int NOT NULL,
        [SourceReferenceId] nvarchar(128) NULL,
        [DocumentData] varbinary(max) NULL,
        [DocumentExtension] nvarchar(32) NULL,
        [Transcript] nvarchar(max) NULL,
        [LinkJson] nvarchar(2048) NULL,
        [LinkSrt] nvarchar(2048) NULL,
        [LinkHtml] nvarchar(2048) NULL,
        [LinkTxt] nvarchar(2048) NULL,
        [LinkDocx] nvarchar(2048) NULL,
        [LinkVerbatimDocx] nvarchar(2048) NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_Transcriptions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [Documents] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [Description] nvarchar(2048) NOT NULL,
        [DocumentUrl] nvarchar(2048) NOT NULL,
        [SharePointDocumentUrl] nvarchar(2048) NULL,
        [SharePointItemId] nvarchar(256) NULL,
        [MigrationStatus] int NOT NULL,
        [LastMigrationError] nvarchar(max) NULL,
        [MigratedAt] datetime2 NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_Documents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Documents_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [Meetings] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [RequestId] uniqueidentifier NULL,
        [Title] nvarchar(256) NOT NULL,
        [DepartureDate] datetime2 NOT NULL,
        [StartDate] datetime2 NOT NULL,
        [EndDate] datetime2 NOT NULL,
        [Type] int NOT NULL,
        [ReferenceNumber] nvarchar(128) NOT NULL,
        [NumberOfParticipants] int NOT NULL,
        [Location] nvarchar(512) NOT NULL,
        [ContactPhone] nvarchar(32) NOT NULL,
        [ContactEmail] nvarchar(256) NOT NULL,
        [ContactName] nvarchar(256) NOT NULL,
        [HostName] nvarchar(256) NOT NULL,
        [HostDesignation] nvarchar(max) NOT NULL,
        [HostPhoneNumber] nvarchar(32) NOT NULL,
        [HostEmail] nvarchar(256) NOT NULL,
        [CoHost1Name] nvarchar(256) NULL,
        [CoHost1Designation] nvarchar(max) NULL,
        [CoHost1PhoneNumber] nvarchar(32) NULL,
        [CoHost1Email] nvarchar(256) NULL,
        [CoHost2Name] nvarchar(256) NULL,
        [CoHost2Designation] nvarchar(max) NULL,
        [CoHost2PhoneNumber] nvarchar(32) NULL,
        [CoHost2Email] nvarchar(256) NULL,
        [GLNumberRefreshments] nvarchar(128) NULL,
        [GLNumberHotel] nvarchar(128) NULL,
        [GLNumberCarHire] nvarchar(128) NULL,
        [GLNumberEquipment] nvarchar(128) NULL,
        [GLNumberLanguageServices] nvarchar(128) NULL,
        [CostCenterNumberRefreshments] nvarchar(128) NULL,
        [CostCenterNumberHotel] nvarchar(128) NULL,
        [CostCenterNumberCarHire] nvarchar(128) NULL,
        [CostCenterNumberEquipment] nvarchar(128) NULL,
        [CostCenterNumberLanguageServices] nvarchar(128) NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_Meetings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Meetings_Requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [Requests] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [ServiceWorkflowHistory] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [ServiceWorkflowInstanceId] uniqueidentifier NOT NULL,
        [ServiceWorkflowStepId] uniqueidentifier NULL,
        [ServiceWorkflowTaskId] uniqueidentifier NULL,
        [Type] int NOT NULL,
        [Action] nvarchar(1024) NOT NULL,
        [Comment] nvarchar(2048) NOT NULL,
        [PerformedByUserId] uniqueidentifier NULL,
        [PerformedAt] datetime2 NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_ServiceWorkflowHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ServiceWorkflowHistory_ServiceWorkflowInstances_ServiceWorkflowInstanceId] FOREIGN KEY ([ServiceWorkflowInstanceId]) REFERENCES [ServiceWorkflowInstances] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [ServiceWorkflowTasks] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [ServiceWorkflowInstanceId] uniqueidentifier NOT NULL,
        [ServiceWorkflowStepId] uniqueidentifier NOT NULL,
        [Title] nvarchar(512) NOT NULL,
        [Description] nvarchar(2048) NOT NULL,
        [AssigneeUserId] uniqueidentifier NULL,
        [Status] int NOT NULL,
        [DueDate] datetime2 NULL,
        [CompletedAt] datetime2 NULL,
        [ExtraProperties] nvarchar(max) NOT NULL,
        [ConcurrencyStamp] nvarchar(40) NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_ServiceWorkflowTasks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ServiceWorkflowTasks_ServiceWorkflowInstances_ServiceWorkflowInstanceId] FOREIGN KEY ([ServiceWorkflowInstanceId]) REFERENCES [ServiceWorkflowInstances] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [ServiceWorkflowSteps] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [ServiceWorkflowId] uniqueidentifier NOT NULL,
        [Name] nvarchar(1024) NOT NULL,
        [Code] nvarchar(512) NOT NULL,
        [Description] nvarchar(1024) NOT NULL,
        [DisplayName] nvarchar(2048) NOT NULL,
        [DisplayNameOutput] nvarchar(2048) NOT NULL,
        [Output] nvarchar(512) NOT NULL,
        [TATType] nvarchar(128) NOT NULL,
        [TATUnit] nvarchar(128) NOT NULL,
        [Order] int NOT NULL,
        [CreationTime] datetime2 NOT NULL,
        [CreatorId] uniqueidentifier NULL,
        [LastModificationTime] datetime2 NULL,
        [LastModifierId] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeleterId] uniqueidentifier NULL,
        [DeletionTime] datetime2 NULL,
        CONSTRAINT [PK_ServiceWorkflowSteps] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ServiceWorkflowSteps_ServiceWorkflows_ServiceWorkflowId] FOREIGN KEY ([ServiceWorkflowId]) REFERENCES [ServiceWorkflows] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE TABLE [MeetingItems] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NULL,
        [MeetingId] uniqueidentifier NOT NULL,
        [ItemName] nvarchar(256) NOT NULL,
        [ItemCode] nvarchar(128) NOT NULL,
        [Category] nvarchar(128) NOT NULL,
        [ServiceCenterCode] nvarchar(128) NOT NULL,
        [QuantityNo] int NOT NULL,
        [PeriodFrom] datetime2 NOT NULL,
        [PeriodTo] datetime2 NOT NULL,
        [Budget] decimal(18,2) NOT NULL,
        [RemarkObservation] nvarchar(2048) NULL,
        CONSTRAINT [PK_MeetingItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MeetingItems_Meetings_MeetingId] FOREIGN KEY ([MeetingId]) REFERENCES [Meetings] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Documents_RequestId] ON [Documents] ([RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Documents_TenantId] ON [Documents] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_MeetingItems_MeetingId] ON [MeetingItems] ([MeetingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_MeetingItems_TenantId] ON [MeetingItems] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_MeetingRequirements_TenantId] ON [MeetingRequirements] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Meetings_ReferenceNumber] ON [Meetings] ([ReferenceNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Meetings_RequestId] ON [Meetings] ([RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Meetings_TenantId] ON [Meetings] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Requests_TenantId] ON [Requests] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceCenters_Code] ON [ServiceCenters] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceCenters_TenantId] ON [ServiceCenters] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Services_Code] ON [Services] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Services_Name] ON [Services] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Services_ServiceCenterId] ON [Services] ([ServiceCenterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Services_TenantId] ON [Services] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowHistory_PerformedAt] ON [ServiceWorkflowHistory] ([PerformedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowHistory_ServiceWorkflowInstanceId] ON [ServiceWorkflowHistory] ([ServiceWorkflowInstanceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowHistory_ServiceWorkflowStepId] ON [ServiceWorkflowHistory] ([ServiceWorkflowStepId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowHistory_ServiceWorkflowTaskId] ON [ServiceWorkflowHistory] ([ServiceWorkflowTaskId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowHistory_TenantId] ON [ServiceWorkflowHistory] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowHistory_Type] ON [ServiceWorkflowHistory] ([Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowInstances_CurrentStepId] ON [ServiceWorkflowInstances] ([CurrentStepId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceWorkflowInstances_RequestId] ON [ServiceWorkflowInstances] ([RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowInstances_ServiceWorkflowId] ON [ServiceWorkflowInstances] ([ServiceWorkflowId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowInstances_Status] ON [ServiceWorkflowInstances] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowInstances_TenantId] ON [ServiceWorkflowInstances] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceWorkflows_Code] ON [ServiceWorkflows] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflows_Name] ON [ServiceWorkflows] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflows_TenantId] ON [ServiceWorkflows] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowSteps_ServiceWorkflowId] ON [ServiceWorkflowSteps] ([ServiceWorkflowId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceWorkflowSteps_ServiceWorkflowId_Order] ON [ServiceWorkflowSteps] ([ServiceWorkflowId], [Order]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowSteps_TenantId] ON [ServiceWorkflowSteps] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowTasks_AssigneeUserId] ON [ServiceWorkflowTasks] ([AssigneeUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowTasks_ServiceWorkflowInstanceId] ON [ServiceWorkflowTasks] ([ServiceWorkflowInstanceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowTasks_ServiceWorkflowStepId] ON [ServiceWorkflowTasks] ([ServiceWorkflowStepId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowTasks_Status] ON [ServiceWorkflowTasks] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceWorkflowTasks_TenantId] ON [ServiceWorkflowTasks] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Transcriptions_SourceReferenceId] ON [Transcriptions] ([SourceReferenceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    CREATE INDEX [IX_Transcriptions_TenantId] ON [Transcriptions] ([TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503185402_Init'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260503185402_Init', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028093732_AddRequestTitle'
)
BEGIN
    ALTER TABLE [Requests] ADD [RequestTitle] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028093732_AddRequestTitle'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261028093732_AddRequestTitle', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203192124_AddUniqueTranscriptionSourceReferenceId'
)
BEGIN
    DROP INDEX [IX_Transcriptions_SourceReferenceId] ON [Transcriptions];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203192124_AddUniqueTranscriptionSourceReferenceId'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Transcriptions_SourceReferenceId] ON [Transcriptions] ([SourceReferenceId]) WHERE [SourceReferenceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203192124_AddUniqueTranscriptionSourceReferenceId'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203192124_AddUniqueTranscriptionSourceReferenceId', N'10.0.5');
END;

COMMIT;
GO

