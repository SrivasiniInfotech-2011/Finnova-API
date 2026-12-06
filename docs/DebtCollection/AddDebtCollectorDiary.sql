BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE TABLE [debt_collector_diaries] (
        [Id] uniqueidentifier NOT NULL,
        [DiaryNumber] nvarchar(100) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [AccountNumber] nvarchar(100) NOT NULL,
        [CustomerName] nvarchar(300) NOT NULL,
        [BranchId] uniqueidentifier NULL,
        [LineOfBusinessId] uniqueidentifier NULL,
        [LastRemarkSequence] int NOT NULL,
        [CreatedByUserId] uniqueidentifier NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_debt_collector_diaries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE TABLE [debt_collector_remark_events] (
        [Id] uniqueidentifier NOT NULL,
        [RemarkId] uniqueidentifier NOT NULL,
        [DiaryId] uniqueidentifier NOT NULL,
        [EventType] nvarchar(20) NOT NULL,
        [ActorUserId] uniqueidentifier NOT NULL,
        [FromUserId] uniqueidentifier NULL,
        [ToUserId] uniqueidentifier NULL,
        [Note] nvarchar(500) NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_debt_collector_remark_events] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE TABLE [debt_collector_remarks] (
        [Id] uniqueidentifier NOT NULL,
        [DiaryId] uniqueidentifier NOT NULL,
        [Sequence] int NOT NULL,
        [ReferenceNumber] nvarchar(110) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [RemarkType] nvarchar(30) NOT NULL,
        [RemarkSubType] nvarchar(30) NOT NULL,
        [Comments] nvarchar(500) NOT NULL,
        [ActionType] nvarchar(20) NOT NULL,
        [Visibility] nvarchar(20) NOT NULL,
        [SenderUserId] uniqueidentifier NOT NULL,
        [AssignedBranchId] uniqueidentifier NULL,
        [AssignedUserId] uniqueidentifier NULL,
        [NextActionStartDate] date NULL,
        [NextActionEndDate] date NULL,
        [NextActionDate] date NULL,
        [ChequeNumber] nvarchar(20) NULL,
        [ParentRemarkId] uniqueidentifier NULL,
        [TaskStatus] nvarchar(20) NOT NULL,
        [ClosedAtUtc] datetime2 NULL,
        [ClosedByUserId] uniqueidentifier NULL,
        [IdempotencyKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_debt_collector_remarks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_debt_collector_remarks_debt_collector_diaries_DiaryId] FOREIGN KEY ([DiaryId]) REFERENCES [debt_collector_diaries] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'DisplayName', N'IsActive', N'Module', N'ProgramName', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[programs]'))
        SET IDENTITY_INSERT [programs] ON;
    EXEC(N'INSERT INTO [programs] ([Id], [CreatedAt], [DisplayName], [IsActive], [Module], [ProgramName], [UpdatedAt])
    VALUES (''00000000-0000-0000-0001-000000000031'', ''2024-01-01T00:00:00.0000000Z'', N''Debt Collector Diary & Remarks'', CAST(1 AS bit), N''Collections'', N''DebtCollectorDiary'', ''2024-01-01T00:00:00.0000000Z'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'DisplayName', N'IsActive', N'Module', N'ProgramName', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[programs]'))
        SET IDENTITY_INSERT [programs] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_diaries_AccountId] ON [debt_collector_diaries] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_diaries_AccountNumber] ON [debt_collector_diaries] ([AccountNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_diaries_DiaryNumber] ON [debt_collector_diaries] ([DiaryNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remark_events_DiaryId] ON [debt_collector_remark_events] ([DiaryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remark_events_RemarkId_OccurredAtUtc] ON [debt_collector_remark_events] ([RemarkId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remarks_AccountId] ON [debt_collector_remarks] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remarks_AssignedUserId_TaskStatus_NextActionDate] ON [debt_collector_remarks] ([AssignedUserId], [TaskStatus], [NextActionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_remarks_DiaryId_Sequence] ON [debt_collector_remarks] ([DiaryId], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_remarks_ReferenceNumber] ON [debt_collector_remarks] ([ReferenceNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remarks_SenderUserId_CreatedAtUtc] ON [debt_collector_remarks] ([SenderUserId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_debt_collector_remarks_SenderUserId_IdempotencyKey] ON [debt_collector_remarks] ([SenderUserId], [IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206140516_AddDebtCollectorDiary'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206140516_AddDebtCollectorDiary', N'10.0.0');
END;

COMMIT;
GO

