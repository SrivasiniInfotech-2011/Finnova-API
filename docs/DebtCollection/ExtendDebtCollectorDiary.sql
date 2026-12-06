BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    ALTER TABLE [debt_collector_remarks] ADD [RowVersion] rowversion NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    CREATE TABLE [debt_collector_remark_edits] (
        [Id] uniqueidentifier NOT NULL,
        [RemarkId] uniqueidentifier NOT NULL,
        [DiaryId] uniqueidentifier NOT NULL,
        [EditorUserId] uniqueidentifier NOT NULL,
        [OldValuesJson] nvarchar(max) NOT NULL,
        [NewValuesJson] nvarchar(max) NOT NULL,
        [EditedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_debt_collector_remark_edits] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    CREATE TABLE [debt_collector_remark_images] (
        [Id] uniqueidentifier NOT NULL,
        [RemarkId] uniqueidentifier NOT NULL,
        [DiaryId] uniqueidentifier NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [StorageKey] nvarchar(300) NOT NULL,
        [ContentHash] nvarchar(64) NOT NULL,
        [UploadedByUserId] uniqueidentifier NOT NULL,
        [UploadedAtUtc] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        [DeletedAtUtc] datetime2 NULL,
        [DeletedByUserId] uniqueidentifier NULL,
        CONSTRAINT [PK_debt_collector_remark_images] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'DisplayOrder', N'IsActive', N'IsSystemLocked', N'LookupType', N'Module', N'UpdatedAt', N'Value') AND [object_id] = OBJECT_ID(N'[lookup_values]'))
        SET IDENTITY_INSERT [lookup_values] ON;
    EXEC(N'INSERT INTO [lookup_values] ([Id], [Code], [CreatedAt], [DisplayOrder], [IsActive], [IsSystemLocked], [LookupType], [Module], [UpdatedAt], [Value])
    VALUES (''00000000-0000-0000-0001-000000000200'', N''CRS'', ''2024-01-01T00:00:00.0000000Z'', 1, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_TYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''CRS''),
    (''00000000-0000-0000-0001-000000000201'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', 2, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_TYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Collections''),
    (''00000000-0000-0000-0001-000000000202'', N''Delinquency'', ''2024-01-01T00:00:00.0000000Z'', 3, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_TYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Delinquency''),
    (''00000000-0000-0000-0001-000000000203'', N''General'', ''2024-01-01T00:00:00.0000000Z'', 4, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_TYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''General''),
    (''00000000-0000-0000-0001-000000000210'', N''CRS.Query'', ''2024-01-01T00:00:00.0000000Z'', 1, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Query''),
    (''00000000-0000-0000-0001-000000000211'', N''CRS.Complaint'', ''2024-01-01T00:00:00.0000000Z'', 2, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Complaint''),
    (''00000000-0000-0000-0001-000000000212'', N''CRS.Request'', ''2024-01-01T00:00:00.0000000Z'', 3, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Request''),
    (''00000000-0000-0000-0001-000000000213'', N''CRS.Other'', ''2024-01-01T00:00:00.0000000Z'', 4, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Other''),
    (''00000000-0000-0000-0001-000000000214'', N''Collections.PTP'', ''2024-01-01T00:00:00.0000000Z'', 1, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''PTP''),
    (''00000000-0000-0000-0001-000000000215'', N''Collections.Call'', ''2024-01-01T00:00:00.0000000Z'', 2, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Call''),
    (''00000000-0000-0000-0001-000000000216'', N''Collections.Visit'', ''2024-01-01T00:00:00.0000000Z'', 3, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Visit''),
    (''00000000-0000-0000-0001-000000000217'', N''Collections.Notice'', ''2024-01-01T00:00:00.0000000Z'', 4, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Notice''),
    (''00000000-0000-0000-0001-000000000218'', N''Collections.Dispute'', ''2024-01-01T00:00:00.0000000Z'', 5, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Dispute''),
    (''00000000-0000-0000-0001-000000000219'', N''Collections.Other'', ''2024-01-01T00:00:00.0000000Z'', 6, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Other''),
    (''00000000-0000-0000-0001-000000000220'', N''Delinquency.Skip'', ''2024-01-01T00:00:00.0000000Z'', 1, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Skip''),
    (''00000000-0000-0000-0001-000000000221'', N''Delinquency.Repossession'', ''2024-01-01T00:00:00.0000000Z'', 2, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Repossession''),
    (''00000000-0000-0000-0001-000000000222'', N''Delinquency.Legal'', ''2024-01-01T00:00:00.0000000Z'', 3, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Legal''),
    (''00000000-0000-0000-0001-000000000223'', N''Delinquency.Other'', ''2024-01-01T00:00:00.0000000Z'', 4, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Other''),
    (''00000000-0000-0000-0001-000000000224'', N''General.Information'', ''2024-01-01T00:00:00.0000000Z'', 1, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Information''),
    (''00000000-0000-0000-0001-000000000225'', N''General.Other'', ''2024-01-01T00:00:00.0000000Z'', 2, CAST(1 AS bit), CAST(0 AS bit), N''DIARY_REMARK_SUBTYPE'', N''Collections'', ''2024-01-01T00:00:00.0000000Z'', N''Other'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'DisplayOrder', N'IsActive', N'IsSystemLocked', N'LookupType', N'Module', N'UpdatedAt', N'Value') AND [object_id] = OBJECT_ID(N'[lookup_values]'))
        SET IDENTITY_INSERT [lookup_values] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remark_edits_DiaryId] ON [debt_collector_remark_edits] ([DiaryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remark_edits_RemarkId_EditedAtUtc] ON [debt_collector_remark_edits] ([RemarkId], [EditedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remark_images_DiaryId] ON [debt_collector_remark_images] ([DiaryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    CREATE INDEX [IX_debt_collector_remark_images_RemarkId_IsDeleted] ON [debt_collector_remark_images] ([RemarkId], [IsDeleted]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206144143_ExtendDebtCollectorDiary'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206144143_ExtendDebtCollectorDiary', N'10.0.0');
END;

COMMIT;
GO

