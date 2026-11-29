SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    -- This file is intentionally restricted to the researched local target.
    IF CONVERT(nvarchar(128), SERVERPROPERTY(N'MachineName')) <> N'DESKTOP-NA7T2EQ'
    BEGIN
        THROW 51000, N'Preflight failed: the SQL Server machine is not DESKTOP-NA7T2EQ.', 1;
    END;

    IF DB_NAME() <> N'Finnova'
    BEGIN
        THROW 51001, N'Preflight failed: the active database is not Finnova.', 1;
    END;

    IF OBJECT_ID(N'dbo.lookup_values', N'U') IS NULL
       OR OBJECT_ID(N'dbo.assets', N'U') IS NULL
       OR OBJECT_ID(N'dbo.class_codes', N'U') IS NULL
       OR OBJECT_ID(N'dbo.type_codes', N'U') IS NULL
       OR OBJECT_ID(N'dbo.make_codes', N'U') IS NULL
       OR OBJECT_ID(N'dbo.model_codes', N'U') IS NULL
    BEGIN
        THROW 51002, N'Preflight failed: the lookup or asset dependency tables do not exist.', 1;
    END;

    DECLARE @LookupObjectId int = OBJECT_ID(N'dbo.lookup_values', N'U');
    DECLARE @AssetObjectId int = OBJECT_ID(N'dbo.assets', N'U');

    DECLARE @ExpectedLookupColumns table
    (
        ColumnName sysname NOT NULL PRIMARY KEY,
        TypeName sysname NOT NULL,
        IsNullable bit NOT NULL
    );

    INSERT INTO @ExpectedLookupColumns (ColumnName, TypeName, IsNullable)
    VALUES
        (N'Id',             N'uniqueidentifier', 0),
        (N'Module',         N'nvarchar',          0),
        (N'LookupType',     N'nvarchar',          0),
        (N'Code',           N'nvarchar',          0),
        (N'Value',          N'nvarchar',          0),
        (N'DisplayOrder',   N'int',              0),
        (N'IsActive',       N'bit',              0),
        (N'IsSystemLocked', N'bit',              0),
        (N'CreatedAt',      N'datetime2',        0),
        (N'UpdatedAt',      N'datetime2',        0);

    IF (SELECT COUNT(*) FROM sys.columns WHERE object_id = @LookupObjectId) <> (SELECT COUNT(*) FROM @ExpectedLookupColumns)
       OR EXISTS
       (
           SELECT 1
           FROM @ExpectedLookupColumns AS e
           LEFT JOIN sys.columns AS c
               ON c.object_id = @LookupObjectId
              AND c.name = e.ColumnName
           LEFT JOIN sys.types AS t
               ON t.user_type_id = c.user_type_id
              AND t.system_type_id = c.system_type_id
           WHERE c.object_id IS NULL
              OR t.name <> e.TypeName
              OR c.is_nullable <> e.IsNullable
              OR c.is_identity <> 0
              OR c.is_computed <> 0
       )
    BEGIN
        THROW 51003, N'Preflight failed: dbo.lookup_values does not match the expected live schema.', 1;
    END;

    IF NOT EXISTS
       (
           SELECT 1
           FROM sys.indexes AS i
           WHERE i.object_id = @LookupObjectId
             AND i.is_primary_key = 1
             AND i.is_unique = 1
             AND i.is_disabled = 0
             AND
             (
                 SELECT COUNT(*)
                 FROM sys.index_columns AS ic
                 WHERE ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                   AND ic.key_ordinal > 0
             ) = 1
             AND EXISTS
             (
                 SELECT 1
                 FROM sys.index_columns AS ic
                 INNER JOIN sys.columns AS c
                     ON c.object_id = ic.object_id
                    AND c.column_id = ic.column_id
                 WHERE ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                   AND ic.key_ordinal = 1
                   AND c.name = N'Id'
             )
       )
    BEGIN
        THROW 51004, N'Preflight failed: dbo.lookup_values must have a single-column primary key on Id.', 1;
    END;

    -- The asset row is already live and is not a pending seed row. Retain this
    -- metadata preflight so the documented live dbo.assets contract remains explicit.
    DECLARE @ExpectedAssetColumns table
    (
        ColumnName sysname NOT NULL PRIMARY KEY,
        TypeName sysname NOT NULL,
        IsNullable bit NOT NULL,
        PrecisionValue tinyint NULL,
        ScaleValue tinyint NULL
    );

    INSERT INTO @ExpectedAssetColumns (ColumnName, TypeName, IsNullable, PrecisionValue, ScaleValue)
    VALUES
        (N'Id',                       N'uniqueidentifier', 0, NULL, NULL),
        (N'AssetCode',                N'nvarchar',          0, NULL, NULL),
        (N'Description',              N'nvarchar',          0, NULL, NULL),
        (N'ClassCodeId',              N'uniqueidentifier', 0, NULL, NULL),
        (N'TypeCodeId',               N'uniqueidentifier', 0, NULL, NULL),
        (N'MakeCodeId',               N'uniqueidentifier', 1, NULL, NULL),
        (N'ModelCodeId',              N'uniqueidentifier', 1, NULL, NULL),
        (N'BookDepreciationCategory', N'nvarchar',          0, NULL, NULL),
        (N'BookDepreciationRate',     N'decimal',            0, 5, 2),
        (N'StockDepreciationCategory',N'nvarchar',          0, NULL, NULL),
        (N'StockDepreciationRate',    N'decimal',            0, 5, 2),
        (N'GuidelineLimit',           N'decimal',            0, 18, 2),
        (N'IsActive',                 N'bit',                0, NULL, NULL),
        (N'CreatedAt',                N'datetime2',          0, NULL, 7),
        (N'UpdatedAt',                N'datetime2',          0, NULL, 7);

    IF (SELECT COUNT(*) FROM sys.columns WHERE object_id = @AssetObjectId) <> (SELECT COUNT(*) FROM @ExpectedAssetColumns)
       OR EXISTS
       (
           SELECT 1
           FROM @ExpectedAssetColumns AS e
           LEFT JOIN sys.columns AS c
               ON c.object_id = @AssetObjectId
              AND c.name = e.ColumnName
           LEFT JOIN sys.types AS t
               ON t.user_type_id = c.user_type_id
              AND t.system_type_id = c.system_type_id
           WHERE c.object_id IS NULL
              OR t.name <> e.TypeName
              OR c.is_nullable <> e.IsNullable
              OR c.is_identity <> 0
              OR c.is_computed <> 0
              OR (e.PrecisionValue IS NOT NULL AND c.precision <> e.PrecisionValue)
              OR (e.ScaleValue IS NOT NULL AND c.scale <> e.ScaleValue)
       )
    BEGIN
        THROW 51050, N'Preflight failed: dbo.assets does not match the supplied live schema.', 1;
    END;

    IF NOT EXISTS
       (
           SELECT 1
           FROM sys.indexes AS i
           WHERE i.object_id = @AssetObjectId
             AND i.is_primary_key = 1
             AND i.is_unique = 1
             AND i.is_disabled = 0
             AND
             (
                 SELECT COUNT(*)
                 FROM sys.index_columns AS ic
                 WHERE ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                   AND ic.key_ordinal > 0
             ) = 1
             AND EXISTS
             (
                 SELECT 1
                 FROM sys.index_columns AS ic
                 INNER JOIN sys.columns AS c
                     ON c.object_id = ic.object_id
                    AND c.column_id = ic.column_id
                 WHERE ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                   AND ic.key_ordinal = 1
                   AND c.name = N'Id'
             )
       )
       OR NOT EXISTS
       (
           SELECT 1
           FROM sys.indexes AS i
           WHERE i.object_id = @AssetObjectId
             AND i.is_unique = 1
             AND i.is_disabled = 0
             AND i.is_hypothetical = 0
             AND i.has_filter = 0
             AND
             (
                 SELECT COUNT(*)
                 FROM sys.index_columns AS ic
                 WHERE ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                   AND ic.key_ordinal > 0
             ) = 1
             AND EXISTS
             (
                 SELECT 1
                 FROM sys.index_columns AS ic
                 INNER JOIN sys.columns AS c
                     ON c.object_id = ic.object_id
                    AND c.column_id = ic.column_id
                 WHERE ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                   AND ic.key_ordinal = 1
                   AND c.name = N'AssetCode'
             )
       )
    BEGIN
        THROW 51051, N'Preflight failed: dbo.assets must have primary key Id and unique AssetCode keys.', 1;
    END;

    -- Verify the four live FK dependencies without inserting or checking an asset row.
    DECLARE @ExpectedAssetForeignKeys table
    (
        ForeignKeyColumn sysname NOT NULL PRIMARY KEY,
        ReferencedTable sysname NOT NULL
    );

    INSERT INTO @ExpectedAssetForeignKeys (ForeignKeyColumn, ReferencedTable)
    VALUES
        (N'ClassCodeId', N'class_codes'),
        (N'TypeCodeId',  N'type_codes'),
        (N'MakeCodeId',  N'make_codes'),
        (N'ModelCodeId', N'model_codes');

    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedAssetForeignKeys AS expected
           WHERE NOT EXISTS
           (
               SELECT 1
               FROM sys.foreign_key_columns AS fkc
               INNER JOIN sys.foreign_keys AS fk
                   ON fk.object_id = fkc.constraint_object_id
               INNER JOIN sys.tables AS parent_table
                   ON parent_table.object_id = fk.referenced_object_id
               INNER JOIN sys.columns AS child_column
                   ON child_column.object_id = fkc.parent_object_id
                  AND child_column.column_id = fkc.parent_column_id
               INNER JOIN sys.columns AS parent_column
                   ON parent_column.object_id = fkc.referenced_object_id
                  AND parent_column.column_id = fkc.referenced_column_id
               WHERE fkc.parent_object_id = @AssetObjectId
                 AND child_column.name = expected.ForeignKeyColumn
                 AND parent_table.name = expected.ReferencedTable
                 AND SCHEMA_NAME(parent_table.schema_id) = N'dbo'
                 AND parent_column.name = N'Id'
                 AND fk.delete_referential_action = 0
           )
       )
    BEGIN
        THROW 51054, N'Preflight failed: dbo.assets does not have every required restrictive FK to the asset code masters.', 1;
    END;

    DECLARE @ExpectedRows table
    (
        Module nvarchar(100) NOT NULL,
        LookupType nvarchar(200) NOT NULL,
        Code nvarchar(100) NOT NULL,
        Value nvarchar(400) NOT NULL,
        DisplayOrder int NOT NULL,
        IsActive bit NOT NULL,
        IsSystemLocked bit NOT NULL,
        PRIMARY KEY (Module, LookupType, Code)
    );

    INSERT INTO @ExpectedRows
        (Module, LookupType, Code, Value, DisplayOrder, IsActive, IsSystemLocked)
    VALUES
        -- Explicit story authority. Read-only inspection confirmed this row is absent.
        (N'ApplicationProcessing', N'View', N'VIEW', N'View', 1, 1, 0);

    -- A table-level serializable lock is intentional: the live table has no required
    -- composite (Module, LookupType, Code) unique index. The script never creates one.
    IF EXISTS
       (
           SELECT Module, LookupType, Code
           FROM dbo.lookup_values WITH (TABLOCKX, HOLDLOCK)
           GROUP BY Module, LookupType, Code
           HAVING COUNT(*) > 1
       )
    BEGIN
        THROW 51006, N'Preflight failed: duplicate natural keys already exist in dbo.lookup_values.', 1;
    END;

    -- Existing rows are rejected if their natural-key fields conflict. An exact existing
    -- row is left untouched so this script remains safe to rerun.
    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedRows AS expected
           INNER JOIN dbo.lookup_values AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
               ON actual.Module = expected.Module
              AND actual.LookupType = expected.LookupType
              AND actual.Code = expected.Code
           WHERE actual.Value <> expected.Value
              OR actual.DisplayOrder <> expected.DisplayOrder
              OR actual.IsActive <> expected.IsActive
              OR actual.IsSystemLocked <> expected.IsSystemLocked
       )
    BEGIN
        THROW 51020, N'Preflight failed: the pending lookup natural key has conflicting catalog fields.', 1;
    END;

    DECLARE @UnresolvedModules table
    (
        Module nvarchar(100) NOT NULL,
        LookupType nvarchar(200) NULL,
        Evidence nvarchar(1000) NOT NULL,
        Reason nvarchar(1200) NOT NULL
    );

    INSERT INTO @UnresolvedModules (Module, LookupType, Evidence, Reason)
    VALUES
        (N'ApplicationProcessing', N'PRODUCT',
         N'Finnova.AccountsService/appsettings.Development.json; ApplicationReferenceValidator; UI applicationProcessing service',
         N'Required by application validation and dropdown calls, but no authoritative PRODUCT Code/Value rows exist in migrations, seed data, UI real data, or the inspected live catalog.'),
        (N'ApplicationProcessing', N'SCHEME',
         N'Finnova.AccountsService/appsettings.Development.json; ApplicationReferenceValidator; UI applicationProcessing service',
         N'Required by application validation and dropdown calls, but no authoritative SCHEME Code/Value rows exist in migrations, seed data, UI real data, or the inspected live catalog.'),
        (N'ApplicationProcessing', N'REPAYMENT_FREQUENCY',
         N'Finnova.Models/Domain/Enums/RepaymentFrequency.cs; UI ApplicationProcessing.tsx form options',
         N'Monthly, Quarterly, Half-Yearly, and Annual are enum/UI values, not a confirmed dbo.lookup_values catalog. No seed row is inserted; product confirmation is required before changing the storage model.'),
        (N'SystemAdmin', N'DOC_CATEGORY',
         N'Finnova.Service/Document/Ports/DocumentPortAdapters.cs; UI DocumentMaster.tsx',
         N'The adapter and screen identify this lookup type, but no authoritative Code/Value rows were found.'),
        (N'SystemAdmin', N'APPLICABLE_ENTITY',
         N'Finnova.Service/Document/Ports/DocumentPortAdapters.cs; UI DocumentFormDialog.tsx',
         N'The adapter and form identify this lookup type, but no authoritative Code/Value rows were found.'),
        (N'SystemAdmin', N'CONSTITUTION',
         N'Finnova.Service/Document/Ports/DocumentPortAdapters.cs',
         N'The adapter identifies this lookup type, but no authoritative Code/Value rows were found.'),
        (N'SystemAdmin', N'VALIDATION_ENGINE',
         N'Finnova.Service/Document/Ports/DocumentPortAdapters.cs',
         N'The adapter identifies this lookup type, but no authoritative Code/Value rows were found.'),
        (N'Customer', NULL,
         N'Finnova.Service/Customers/References/CustomerLookupTypes.cs; CustomerMasterReferenceValidator.cs',
         N'The Customer module and Group, Industry, Constitution, Title, business-type, sector, subtype, track, and entity-role type names remain RESOLVE markers. No rows were inserted.'),
        (N'Customer', N'MARITAL_STATUS',
         N'Finnova.Service/Customers/References/CustomerLookupTypes.cs',
         N'Reusing Origination/MARITAL_STATUS under Customer requires product confirmation; no Customer rows were inserted.'),
        (N'Customer', N'NATIONALITY',
         N'NationalityConfiguration.cs; inspected dbo.nationalities',
         N'The dedicated nationalities table is empty and the repository has no authoritative India-only catalog. No row was inserted.'),
        (N'Receipts', N'RECEIPT_COMPONENT',
         N'Finnova.Models/Domain/Receipts/ReceiptMessages.cs (ReceiptLookup); Finnova.Repository/Repositories/ReceiptReferenceRepository.cs (GetActiveComponentsAsync); Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs (GetReceiptComponentsQuery); Finnova.Tests/Receipts/ReceiptTestData.cs',
         N'The screen requests active dbo.lookup_values rows for ReceiptLookup.Module/ComponentType. INSTALLMENT_INFLOW and ODI occur only in test fixtures; no production migration, seed, or live row defines authoritative display metadata.'),
        (N'Receipts', N'DRAWEY_BANK_AND_BRANCH',
         N'Finnova.Repository/Repositories/ReceiptReferenceRepository.cs (GetActiveDraweeBanksAsync, GetDraweeBranchesAsync); Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs (GetReceiptDraweeBanksQuery, GetReceiptDraweeBranchesQuery)',
         N'Dedicated dbo.drawee_banks and dbo.drawee_branches references are empty in the inspected catalog and have no authoritative production seed rows.'),
        (N'Receipts', N'FA_BANK_ACCOUNT',
         N'Finnova.Repository/Repositories/ReceiptReferenceRepository.cs (GetActiveFaBankAccountsAsync); Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs (GetReceiptBankAccountsQuery)',
         N'Dedicated dbo.fa_bank_accounts was empty in the inspected catalog and has no authoritative production seed rows.'),
        (N'Receipts', N'RECEIPT_TYPE_MODE_SOURCE',
         N'Finnova.Models/Domain/Enums/ReceiptEnums.cs (ReceiptType, ReceiptMode, ReceiptFrom); UI ReceiptProcessing.tsx',
         N'Temporary/Regular/ThirdParty, Cash/Cheque/BankTransfer, and Customer/Guarantor/ThirdParty are enum/UI values, not generic lookup rows. No seed row is inserted; product confirmation is required before changing the model.'),
        (N'Receipts', N'CASH_DENOMINATION',
         N'Finnova.Models/Domain/Receipts/CashDenominationCatalog.cs; Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs (GetCashDenominationsQuery); UI ReceiptProcessing.tsx',
         N'The Indian denomination list is a code catalog returned by the service, not dbo.lookup_values. No seed row is inserted.'),
        (N'DemandProcessing', NULL,
         N'Finnova.Data.Seeder/DemandSample/SampleDataCatalog.cs; Finnova.Data.Seeder/DemandSample/SampleDataSeeder.cs; Finnova.Data.Seeder/DemandSample/SampleOwnershipStore.cs; Demand Processing UI/service',
         N'The values are sample-dataset or runtime fixture metadata, not a production lookup catalog. No row is inserted.'),
        (N'Collections', N'CHALLAN_REFERENCE_DATA',
         N'Finnova.Repository/Repositories/ReceiptReferenceRepository.cs (GetActiveBranchAsync, GetActiveFaBankAccountAsync); Finnova.Repository/Repositories/ChallanRuleSetRepository.cs (GetActiveForResolutionAsync); Challan generation and rule-set UI pages',
         N'Challan references use dedicated locations, FA bank accounts, drawee banks, and rule-set tables. The inspected catalog has no complete authoritative missing seed set; no generic lookup rows are inserted.'),
        (N'Collections', N'CHALLAN_FILTERS',
         N'Challan generation UI filter values: Receipt Type All/Cash/Cheque/PDC and Instrument Type All/Local/Outstation/DD',
         N'UI-only filter values have no confirmed backend lookup catalog. No seed row is inserted; product confirmation is required before persisting them as lookups.'),
        (N'Locations', NULL,
         N'LocationConfiguration.cs; inspected dbo.locations; Finnova.Repository/Repositories/ReceiptReferenceRepository.cs (GetActiveBranchAsync); application, receipt, and challan reference adapters',
         N'The repository has 13 historical rows while the live catalog has 21 rows with additional hierarchy and different stable IDs. The catalog cannot be safely reconstructed without an authoritative ID/parent decision.'),
        (N'Programs', NULL,
         N'ScreenProgramConfiguration.cs; UserManagement reference handlers',
         N'All nine authoritative program rows already exist in the inspected database. This lookup-data repair does not rewrite existing navigation/program rows or role assignments.');

    DECLARE @NowUtc datetime2(7) = SYSUTCDATETIME();

    -- Only the one absent lookup row is executable seed data. LOB, code-master, and
    -- asset rows were removed after read-only evidence showed that all are already live.
    IF NOT EXISTS
       (
           SELECT 1
           FROM dbo.lookup_values AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
           INNER JOIN @ExpectedRows AS expected
               ON actual.Module = expected.Module
              AND actual.LookupType = expected.LookupType
              AND actual.Code = expected.Code
       )
    BEGIN
        INSERT INTO dbo.lookup_values
        (
            Id, Module, LookupType, Code, Value, DisplayOrder,
            IsActive, IsSystemLocked, CreatedAt, UpdatedAt
        )
        SELECT NEWID(), expected.Module, expected.LookupType, expected.Code, expected.Value,
               expected.DisplayOrder, expected.IsActive, expected.IsSystemLocked, @NowUtc, @NowUtc
        FROM @ExpectedRows AS expected;
    END;

    -- Postflight asserts the one retained pending row and every retained catalog field.
    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedRows AS expected
           WHERE (SELECT COUNT(*)
                  FROM dbo.lookup_values AS actual WITH (TABLOCKX, HOLDLOCK)
                  WHERE actual.Module = expected.Module
                    AND actual.LookupType = expected.LookupType
                    AND actual.Code = expected.Code) <> 1
              OR NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.lookup_values AS actual WITH (TABLOCKX, HOLDLOCK)
                  WHERE actual.Module = expected.Module
                    AND actual.LookupType = expected.LookupType
                    AND actual.Code = expected.Code
                    AND actual.Value = expected.Value
                    AND actual.DisplayOrder = expected.DisplayOrder
                    AND actual.IsActive = expected.IsActive
                    AND actual.IsSystemLocked = expected.IsSystemLocked
              )
       )
    BEGIN
        THROW 51007, N'Postflight failed: the pending lookup row is missing, duplicated, or incorrect.', 1;
    END;

    COMMIT TRANSACTION;

    SELECT
        N'Pending lookup rows present after seed' AS Report,
        actual.Id, actual.Module, actual.LookupType, actual.Code, actual.Value,
        actual.DisplayOrder, actual.IsActive, actual.IsSystemLocked, actual.CreatedAt, actual.UpdatedAt
    FROM dbo.lookup_values AS actual
    INNER JOIN @ExpectedRows AS expected
        ON expected.Module = actual.Module
       AND expected.LookupType = actual.LookupType
       AND expected.Code = actual.Code
    ORDER BY actual.Module, actual.LookupType, actual.DisplayOrder, actual.Code;

    SELECT
        N'Unresolved modules, values, and catalogs; no rows inserted' AS Report,
        unresolved.Module, unresolved.LookupType, unresolved.Evidence, unresolved.Reason
    FROM @UnresolvedModules AS unresolved
    ORDER BY unresolved.Module, unresolved.LookupType;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
    BEGIN
        ROLLBACK TRANSACTION;
    END;

    THROW;
END CATCH;
