BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [aging_bucket_configs] (
        [Id] uniqueidentifier NOT NULL,
        [LineOfBusinessId] uniqueidentifier NULL,
        [BranchId] uniqueidentifier NULL,
        [VersionNumber] int NOT NULL,
        [IsCurrent] bit NOT NULL,
        [Remarks] nvarchar(500) NULL,
        [CreatedBy] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_aging_bucket_configs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_allocation_rules] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [DebtCollectorId] uniqueidentifier NOT NULL,
        [DaySlabCode] nvarchar(20) NOT NULL,
        [Severity] int NULL,
        [LineOfBusinessId] uniqueidentifier NULL,
        [BranchId] uniqueidentifier NULL,
        [RegionId] uniqueidentifier NULL,
        [Priority] int NOT NULL,
        [MaxActiveAccounts] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [CreatedBy] nvarchar(100) NOT NULL,
        [UpdatedBy] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_debt_collector_allocation_rules] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_assignment_history] (
        [Id] uniqueidentifier NOT NULL,
        [AssignmentId] uniqueidentifier NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [PreviousDebtCollectorId] uniqueidentifier NULL,
        [NewDebtCollectorId] uniqueidentifier NULL,
        [Action] int NOT NULL,
        [Source] int NOT NULL,
        [ReasonCode] nvarchar(40) NOT NULL,
        [Remarks] nvarchar(500) NULL,
        [RunId] uniqueidentifier NULL,
        [ActorId] nvarchar(100) NOT NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        [DaySlabCode] nvarchar(20) NULL,
        [OverdueDays] int NULL,
        [TransferId] uniqueidentifier NULL,
        [EffectiveDate] date NULL,
        [OverdueAmount] decimal(19,2) NULL,
        CONSTRAINT [PK_debt_collector_assignment_history] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_assignment_runs] (
        [Id] uniqueidentifier NOT NULL,
        [IdempotencyKey] nvarchar(200) NOT NULL,
        [Trigger] int NOT NULL,
        [Status] int NOT NULL,
        [LineOfBusinessId] uniqueidentifier NOT NULL,
        [BranchId] uniqueidentifier NULL,
        [PeriodYear] int NOT NULL,
        [PeriodMonth] int NOT NULL,
        [AsOfDate] date NOT NULL,
        [DemandSourceKey] nvarchar(64) NOT NULL,
        [BucketConfigVersion] int NOT NULL,
        [Evaluated] int NOT NULL,
        [Assigned] int NOT NULL,
        [Reassigned] int NOT NULL,
        [Unchanged] int NOT NULL,
        [Released] int NOT NULL,
        [Unassigned] int NOT NULL,
        [ActorId] nvarchar(100) NOT NULL,
        [CorrelationId] nvarchar(100) NOT NULL,
        [StartedAtUtc] datetime2 NOT NULL,
        [CompletedAtUtc] datetime2 NULL,
        [FailureReason] nvarchar(300) NULL,
        CONSTRAINT [PK_debt_collector_assignment_runs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_assignments] (
        [Id] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [BranchId] uniqueidentifier NOT NULL,
        [LineOfBusinessId] uniqueidentifier NOT NULL,
        [DebtCollectorId] uniqueidentifier NOT NULL,
        [DaySlabCode] nvarchar(20) NOT NULL,
        [Severity] int NOT NULL,
        [OverdueDays] int NOT NULL,
        [OverdueAmount] decimal(19,2) NOT NULL,
        [DemandPeriodYear] int NOT NULL,
        [DemandPeriodMonth] int NOT NULL,
        [Status] int NOT NULL,
        [Source] int NOT NULL,
        [RuleId] uniqueidentifier NULL,
        [AssignmentRunId] uniqueidentifier NULL,
        [BucketConfigVersion] int NOT NULL,
        [AssignedAtUtc] datetime2 NOT NULL,
        [ReleasedAtUtc] datetime2 NULL,
        [AssignedBy] nvarchar(100) NOT NULL,
        [CategoryOverride] int NULL,
        CONSTRAINT [PK_debt_collector_assignments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_due_transfers] (
        [Id] uniqueidentifier NOT NULL,
        [IdempotencyKey] nvarchar(200) NOT NULL,
        [LineOfBusinessId] uniqueidentifier NOT NULL,
        [BranchId] uniqueidentifier NULL,
        [FromDebtCollectorId] uniqueidentifier NOT NULL,
        [ToDebtCollectorId] uniqueidentifier NULL,
        [ToCategory] int NULL,
        [DemandPeriodYear] int NOT NULL,
        [DemandPeriodMonth] int NOT NULL,
        [EffectiveDate] date NOT NULL,
        [Remarks] nvarchar(500) NOT NULL,
        [AccountCount] int NOT NULL,
        [TotalAmount] decimal(19,2) NOT NULL,
        [ActorId] nvarchar(100) NOT NULL,
        [CorrelationId] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_debt_collector_due_transfers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_master_audit] (
        [Id] uniqueidentifier NOT NULL,
        [CollectorId] uniqueidentifier NOT NULL,
        [Action] int NOT NULL,
        [OldValues] nvarchar(2000) NULL,
        [NewValues] nvarchar(2000) NULL,
        [Summary] nvarchar(300) NOT NULL,
        [ChangedBy] nvarchar(100) NOT NULL,
        [ChangedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_debt_collector_master_audit] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_masters] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        [EntityId] uniqueidentifier NOT NULL,
        [CollectorType] int NOT NULL,
        [UserAccountId] uniqueidentifier NULL,
        [Name] nvarchar(100) NOT NULL,
        [Address] nvarchar(200) NULL,
        [LineOfBusinessId] uniqueidentifier NULL,
        [BranchId] uniqueidentifier NULL,
        [NextLevelUserId] uniqueidentifier NULL,
        [SuperLevelUserId] uniqueidentifier NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [CreatedBy] nvarchar(100) NOT NULL,
        [UpdatedBy] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_debt_collector_masters] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_rule_audit] (
        [Id] uniqueidentifier NOT NULL,
        [RuleId] uniqueidentifier NOT NULL,
        [Action] int NOT NULL,
        [OldValues] nvarchar(2000) NULL,
        [NewValues] nvarchar(2000) NULL,
        [Summary] nvarchar(300) NOT NULL,
        [ChangedBy] nvarchar(100) NOT NULL,
        [ChangedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_debt_collector_rule_audit] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [aging_day_slabs] (
        [Id] uniqueidentifier NOT NULL,
        [ConfigId] uniqueidentifier NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Description] nvarchar(50) NOT NULL,
        [FromDay] int NOT NULL,
        [ToDay] int NOT NULL,
        [Category] int NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_aging_day_slabs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_aging_day_slabs_aging_bucket_configs_ConfigId] FOREIGN KEY ([ConfigId]) REFERENCES [aging_bucket_configs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [aging_value_slabs] (
        [Id] uniqueidentifier NOT NULL,
        [ConfigId] uniqueidentifier NOT NULL,
        [Severity] int NOT NULL,
        [FromValue] bigint NOT NULL,
        [ToValue] bigint NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_aging_value_slabs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_aging_value_slabs_aging_bucket_configs_ConfigId] FOREIGN KEY ([ConfigId]) REFERENCES [aging_bucket_configs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE TABLE [debt_collector_targets] (
        [Id] uniqueidentifier NOT NULL,
        [CollectorId] uniqueidentifier NOT NULL,
        [Period] int NOT NULL,
        [LineOfBusinessId] uniqueidentifier NULL,
        [TargetAmount] decimal(19,2) NOT NULL,
        [CommissionPercent] decimal(5,2) NOT NULL,
        [SpecialCommissionPercent] decimal(5,2) NULL,
        CONSTRAINT [PK_debt_collector_targets] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_debt_collector_targets_debt_collector_masters_CollectorId] FOREIGN KEY ([CollectorId]) REFERENCES [debt_collector_masters] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'DisplayName', N'IsActive', N'Module', N'ProgramName', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[programs]'))
        SET IDENTITY_INSERT [programs] ON;
    EXEC(N'INSERT INTO [programs] ([Id], [CreatedAt], [DisplayName], [IsActive], [Module], [ProgramName], [UpdatedAt])
    VALUES (''00000000-0000-0000-0001-000000000026'', ''2024-01-01T00:00:00.0000000Z'', N''Aging Bucket Master'', CAST(1 AS bit), N''Collections'', N''AgingBucketMaster'', ''2024-01-01T00:00:00.0000000Z''),
    (''00000000-0000-0000-0001-000000000027'', ''2024-01-01T00:00:00.0000000Z'', N''Debt Collector Allocation Rules'', CAST(1 AS bit), N''Collections'', N''DebtCollectorAllocationRule'', ''2024-01-01T00:00:00.0000000Z''),
    (''00000000-0000-0000-0001-000000000028'', ''2024-01-01T00:00:00.0000000Z'', N''Debt Collector Assignments'', CAST(1 AS bit), N''Collections'', N''DebtCollectorAssignment'', ''2024-01-01T00:00:00.0000000Z''),
    (''00000000-0000-0000-0001-000000000029'', ''2024-01-01T00:00:00.0000000Z'', N''Debt Collector Master'', CAST(1 AS bit), N''Collections'', N''DebtCollectorMaster'', ''2024-01-01T00:00:00.0000000Z''),
    (''00000000-0000-0000-0001-000000000030'', ''2024-01-01T00:00:00.0000000Z'', N''Debt Collector Dues Reassignment'', CAST(1 AS bit), N''Collections'', N''DebtCollectorTransfer'', ''2024-01-01T00:00:00.0000000Z'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'DisplayName', N'IsActive', N'Module', N'ProgramName', N'UpdatedAt') AND [object_id] = OBJECT_ID(N'[programs]'))
        SET IDENTITY_INSERT [programs] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_aging_bucket_configs_current_scope] ON [aging_bucket_configs] ([LineOfBusinessId], [BranchId]) WHERE [IsCurrent] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_aging_bucket_configs_LineOfBusinessId_BranchId_VersionNumber] ON [aging_bucket_configs] ([LineOfBusinessId], [BranchId], [VersionNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_aging_day_slabs_ConfigId_Code] ON [aging_day_slabs] ([ConfigId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_aging_value_slabs_ConfigId_Severity] ON [aging_value_slabs] ([ConfigId], [Severity]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_allocation_rules_Code] ON [debt_collector_allocation_rules] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_allocation_rules_DaySlabCode_IsActive] ON [debt_collector_allocation_rules] ([DaySlabCode], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_allocation_rules_DebtCollectorId_DaySlabCode_Severity_LineOfBusinessId_BranchId_RegionId] ON [debt_collector_allocation_rules] ([DebtCollectorId], [DaySlabCode], [Severity], [LineOfBusinessId], [BranchId], [RegionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_assignment_history_AccountId_OccurredAtUtc] ON [debt_collector_assignment_history] ([AccountId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_assignment_history_RunId_Action] ON [debt_collector_assignment_history] ([RunId], [Action]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_assignment_history_TransferId] ON [debt_collector_assignment_history] ([TransferId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_assignment_runs_IdempotencyKey] ON [debt_collector_assignment_runs] ([IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_assignment_runs_LineOfBusinessId_StartedAtUtc] ON [debt_collector_assignment_runs] ([LineOfBusinessId], [StartedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_debt_collector_assignments_AccountId] ON [debt_collector_assignments] ([AccountId]) WHERE [Status] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_assignments_DebtCollectorId_Status] ON [debt_collector_assignments] ([DebtCollectorId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_assignments_LineOfBusinessId_BranchId_Status] ON [debt_collector_assignments] ([LineOfBusinessId], [BranchId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_due_transfers_FromDebtCollectorId] ON [debt_collector_due_transfers] ([FromDebtCollectorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_due_transfers_IdempotencyKey] ON [debt_collector_due_transfers] ([IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_due_transfers_LineOfBusinessId_CreatedAtUtc] ON [debt_collector_due_transfers] ([LineOfBusinessId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_due_transfers_ToDebtCollectorId] ON [debt_collector_due_transfers] ([ToDebtCollectorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_master_audit_CollectorId_ChangedAtUtc] ON [debt_collector_master_audit] ([CollectorId], [ChangedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_masters_Code] ON [debt_collector_masters] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_masters_EntityId] ON [debt_collector_masters] ([EntityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_masters_LineOfBusinessId_BranchId_IsActive] ON [debt_collector_masters] ([LineOfBusinessId], [BranchId], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_debt_collector_masters_UserAccountId] ON [debt_collector_masters] ([UserAccountId]) WHERE [UserAccountId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE INDEX [IX_debt_collector_rule_audit_RuleId_ChangedAtUtc] ON [debt_collector_rule_audit] ([RuleId], [ChangedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_debt_collector_targets_CollectorId_LineOfBusinessId_Period] ON [debt_collector_targets] ([CollectorId], [LineOfBusinessId], [Period]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206133632_AddDebtCollectionFeatures'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206133632_AddDebtCollectionFeatures', N'10.0.0');
END;

COMMIT;
GO

