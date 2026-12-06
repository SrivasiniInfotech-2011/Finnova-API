BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE TABLE [cheque_return_events] (
        [Id] uniqueidentifier NOT NULL,
        [ReceiptId] uniqueidentifier NOT NULL,
        [ReceiptDocNo] nvarchar(100) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [AccountNumber] nvarchar(100) NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [CustomerCode] nvarchar(20) NOT NULL,
        [CustomerName] nvarchar(300) NOT NULL,
        [LineOfBusinessId] uniqueidentifier NOT NULL,
        [BranchId] uniqueidentifier NOT NULL,
        [InstrumentNo] nvarchar(20) NOT NULL,
        [InstrumentDate] date NOT NULL,
        [DraweeBankId] uniqueidentifier NOT NULL,
        [DraweeBankName] nvarchar(200) NOT NULL,
        [Amount] decimal(19,2) NOT NULL,
        [ReturnDate] date NOT NULL,
        [ReasonCode] nvarchar(30) NOT NULL,
        [Remarks] nvarchar(300) NULL,
        [ReturnSequence] int NOT NULL,
        [DebtCollectorId] uniqueidentifier NULL,
        [RecordedBy] nvarchar(100) NOT NULL,
        [RecordedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_cheque_return_events] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_cheque_return_events_receipts_ReceiptId] FOREIGN KEY ([ReceiptId]) REFERENCES [receipts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE TABLE [collections_od_snapshots] (
        [Id] uniqueidentifier NOT NULL,
        [LineOfBusinessId] uniqueidentifier NOT NULL,
        [PeriodYear] int NOT NULL,
        [PeriodMonth] int NOT NULL,
        [DemandSourceKey] nvarchar(64) NOT NULL,
        [RunDate] date NOT NULL,
        [AsOfDate] date NOT NULL,
        [IsComplete] bit NOT NULL,
        [AccountCount] int NOT NULL,
        [TotalOverdue] decimal(19,2) NOT NULL,
        [BuiltAtUtc] datetime2 NOT NULL,
        [BuiltBy] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_collections_od_snapshots] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE TABLE [report_schedules] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [ReportKey] nvarchar(40) NOT NULL,
        [FiltersJson] nvarchar(1000) NOT NULL,
        [DatePreset] nvarchar(30) NOT NULL,
        [Frequency] nvarchar(20) NOT NULL,
        [StartDate] date NOT NULL,
        [TimeOfDay] time NOT NULL,
        [Formats] int NOT NULL,
        [IsActive] bit NOT NULL,
        [NextRunUtc] datetime2 NULL,
        [LastRunUtc] datetime2 NULL,
        [LastStatus] nvarchar(20) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [CreatedBy] nvarchar(100) NOT NULL,
        [UpdatedBy] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_report_schedules] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE TABLE [collections_od_snapshot_rows] (
        [Id] uniqueidentifier NOT NULL,
        [SnapshotId] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [BranchId] uniqueidentifier NOT NULL,
        [LineOfBusinessId] uniqueidentifier NOT NULL,
        [AccountNumber] nvarchar(200) NOT NULL,
        [CustomerName] nvarchar(200) NOT NULL,
        [OverdueSinceDate] date NOT NULL,
        [CurrentDue] decimal(19,2) NOT NULL,
        [OverdueAmount] decimal(19,2) NOT NULL,
        [Odi] decimal(19,2) NOT NULL,
        [OtherCharges] decimal(19,2) NOT NULL,
        CONSTRAINT [PK_collections_od_snapshot_rows] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_collections_od_snapshot_rows_collections_od_snapshots_SnapshotId] FOREIGN KEY ([SnapshotId]) REFERENCES [collections_od_snapshots] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE TABLE [report_schedule_runs] (
        [Id] uniqueidentifier NOT NULL,
        [ScheduleId] uniqueidentifier NOT NULL,
        [ScheduledForUtc] datetime2 NOT NULL,
        [Trigger] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [StartedAtUtc] datetime2 NOT NULL,
        [CompletedAtUtc] datetime2 NULL,
        [RowCount] int NOT NULL,
        [Formats] nvarchar(40) NOT NULL,
        [FailureReason] nvarchar(300) NULL,
        [Actor] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_report_schedule_runs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_report_schedule_runs_report_schedules_ScheduleId] FOREIGN KEY ([ScheduleId]) REFERENCES [report_schedules] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE TABLE [report_schedule_run_files] (
        [Id] uniqueidentifier NOT NULL,
        [RunId] uniqueidentifier NOT NULL,
        [Format] nvarchar(20) NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [Content] varbinary(max) NOT NULL,
        CONSTRAINT [PK_report_schedule_run_files] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_report_schedule_run_files_report_schedule_runs_RunId] FOREIGN KEY ([RunId]) REFERENCES [report_schedule_runs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'DisplayName', N'IsActive', N'Module', N'ProgramName', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[programs]'))
        SET IDENTITY_INSERT [programs] ON;
    EXEC(N'INSERT INTO [programs] ([Id], [CreatedAt], [DisplayName], [IsActive], [Module], [ProgramName], [UpdatedAt])
    VALUES (''00000000-0000-0000-0001-000000000032'', ''2024-01-01T00:00:00.0000000Z'', N''Collections Reports'', CAST(1 AS bit), N''Collections'', N''CollectionsReport'', ''2024-01-01T00:00:00.0000000Z''),
    (''00000000-0000-0000-0001-000000000033'', ''2024-01-01T00:00:00.0000000Z'', N''Cheque Return Entry'', CAST(1 AS bit), N''Collections'', N''ChequeReturnEntry'', ''2024-01-01T00:00:00.0000000Z''),
    (''00000000-0000-0000-0001-000000000034'', ''2024-01-01T00:00:00.0000000Z'', N''Collections Report Scheduler'', CAST(1 AS bit), N''Collections'', N''CollectionsReportSchedule'', ''2024-01-01T00:00:00.0000000Z'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'DisplayName', N'IsActive', N'Module', N'ProgramName', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[programs]'))
        SET IDENTITY_INSERT [programs] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_cheque_return_events_AccountId_InstrumentNo_DraweeBankId] ON [cheque_return_events] ([AccountId], [InstrumentNo], [DraweeBankId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_cheque_return_events_ReceiptId_ReturnDate] ON [cheque_return_events] ([ReceiptId], [ReturnDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_cheque_return_events_ReturnDate_LineOfBusinessId_BranchId] ON [cheque_return_events] ([ReturnDate], [LineOfBusinessId], [BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_collections_od_snapshot_rows_AccountId] ON [collections_od_snapshot_rows] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_collections_od_snapshot_rows_SnapshotId_BranchId] ON [collections_od_snapshot_rows] ([SnapshotId], [BranchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_collections_od_snapshots_LineOfBusinessId_AsOfDate] ON [collections_od_snapshots] ([LineOfBusinessId], [AsOfDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_collections_od_snapshots_LineOfBusinessId_PeriodYear_PeriodMonth] ON [collections_od_snapshots] ([LineOfBusinessId], [PeriodYear], [PeriodMonth]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_report_schedule_run_files_RunId_Format] ON [report_schedule_run_files] ([RunId], [Format]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_report_schedule_runs_ScheduleId_ScheduledForUtc] ON [report_schedule_runs] ([ScheduleId], [ScheduledForUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_report_schedule_runs_ScheduleId_StartedAtUtc] ON [report_schedule_runs] ([ScheduleId], [StartedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE INDEX [IX_report_schedules_IsActive_NextRunUtc] ON [report_schedules] ([IsActive], [NextRunUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_report_schedules_Name] ON [report_schedules] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206143126_AddCollectionsReports'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206143126_AddCollectionsReports', N'10.0.0');
END;

COMMIT;
GO

