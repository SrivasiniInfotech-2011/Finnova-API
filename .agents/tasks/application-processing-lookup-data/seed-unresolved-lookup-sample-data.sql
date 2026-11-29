/*
    NON-AUTHORITATIVE SAMPLE DATA ONLY

    This script is a separate sample-data deliverable. It is not the pending
    production-safe seed script and must not be run against production without
    review and explicit approval. It does not run automatically, delete rows,
    update existing rows, assign permissions, create users, create customers,
    create financial accounts, or create business transactions.

    Researched target: DESKTOP-NA7T2EQ / Finnova.
    The script intentionally does not require or create a composite unique index
    on dbo.lookup_values. Natural-key safety is supplied during this transaction
    by table-level TABLOCKX + HOLDLOCK locking and explicit conflict checks.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    PRINT N'WARNING: This file contains non-authoritative India-specific sample rows. Review before any execution; do not run against production without approval.';

    IF CONVERT(nvarchar(128), SERVERPROPERTY(N'MachineName')) <> N'DESKTOP-NA7T2EQ'
    BEGIN
        THROW 51100, N'Preflight failed: the SQL Server machine is not DESKTOP-NA7T2EQ.', 1;
    END;

    IF DB_NAME() <> N'Finnova'
    BEGIN
        THROW 51101, N'Preflight failed: the active database is not Finnova.', 1;
    END;

    IF OBJECT_ID(N'dbo.lookup_values', N'U') IS NULL
       OR OBJECT_ID(N'dbo.nationalities', N'U') IS NULL
    BEGIN
        THROW 51102, N'Preflight failed: dbo.lookup_values and dbo.nationalities are required.', 1;
    END;

    DECLARE @LookupObjectId int = OBJECT_ID(N'dbo.lookup_values', N'U');
    DECLARE @NationalityObjectId int = OBJECT_ID(N'dbo.nationalities', N'U');

    /*
       Schema preflight deliberately checks names, SQL types, nullability, and
       key shape only. It does not inspect max_length and does not reject a
       database because of string-width metadata.
    */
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
           FROM @ExpectedLookupColumns AS expected
           LEFT JOIN sys.columns AS actual
               ON actual.object_id = @LookupObjectId
              AND actual.name = expected.ColumnName
           LEFT JOIN sys.types AS sql_type
               ON sql_type.user_type_id = actual.user_type_id
              AND sql_type.system_type_id = actual.system_type_id
           WHERE actual.object_id IS NULL
              OR sql_type.name <> expected.TypeName
              OR actual.is_nullable <> expected.IsNullable
              OR actual.is_identity <> 0
              OR actual.is_computed <> 0
       )
    BEGIN
        THROW 51103, N'Preflight failed: dbo.lookup_values does not match the expected live column contract.', 1;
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
        THROW 51104, N'Preflight failed: dbo.lookup_values must have a single-column primary key on Id.', 1;
    END;

    DECLARE @ExpectedNationalityColumns table
    (
        ColumnName sysname NOT NULL PRIMARY KEY,
        TypeName sysname NOT NULL,
        IsNullable bit NOT NULL
    );

    INSERT INTO @ExpectedNationalityColumns (ColumnName, TypeName, IsNullable)
    VALUES
        (N'Id',        N'uniqueidentifier', 0),
        (N'Code',      N'nvarchar',          0),
        (N'Name',      N'nvarchar',          0),
        (N'IsActive',  N'bit',              0),
        (N'CreatedAt', N'datetime2',        0),
        (N'UpdatedAt', N'datetime2',        0);

    IF (SELECT COUNT(*) FROM sys.columns WHERE object_id = @NationalityObjectId) <> (SELECT COUNT(*) FROM @ExpectedNationalityColumns)
       OR EXISTS
       (
           SELECT 1
           FROM @ExpectedNationalityColumns AS expected
           LEFT JOIN sys.columns AS actual
               ON actual.object_id = @NationalityObjectId
              AND actual.name = expected.ColumnName
           LEFT JOIN sys.types AS sql_type
               ON sql_type.user_type_id = actual.user_type_id
              AND sql_type.system_type_id = actual.system_type_id
           WHERE actual.object_id IS NULL
              OR sql_type.name <> expected.TypeName
              OR actual.is_nullable <> expected.IsNullable
              OR actual.is_identity <> 0
              OR actual.is_computed <> 0
       )
    BEGIN
        THROW 51105, N'Preflight failed: dbo.nationalities does not match the expected live column contract.', 1;
    END;

    IF NOT EXISTS
       (
           SELECT 1
           FROM sys.indexes AS i
           WHERE i.object_id = @NationalityObjectId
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
           WHERE i.object_id = @NationalityObjectId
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
                   AND c.name = N'Code'
             )
       )
    BEGIN
        THROW 51106, N'Preflight failed: dbo.nationalities must have primary key Id and unique Code keys.', 1;
    END;

    DECLARE @SampleTimestamp datetime2(7) = '2026-03-31T18:30:00.0000000';

    DECLARE @ExpectedLookupRows table
    (
        Id uniqueidentifier NOT NULL,
        Module nvarchar(100) NOT NULL,
        LookupType nvarchar(200) NOT NULL,
        Code nvarchar(100) NOT NULL,
        Value nvarchar(400) NOT NULL,
        DisplayOrder int NOT NULL,
        IsActive bit NOT NULL,
        IsSystemLocked bit NOT NULL,
        CreatedAt datetime2(7) NOT NULL,
        UpdatedAt datetime2(7) NOT NULL,
        PRIMARY KEY (Module, LookupType, Code),
        UNIQUE (Id)
    );

    /*
       Sample convention:
       - ApplicationProcessing, SystemAdmin, and Receipts use the module/type
         contracts confirmed by current backend configuration and adapters.
       - Customer uses Module = Customer and uppercase type names derived from
         the unresolved CustomerLookupTypes roles.
       - User Management uses Module = UserManagement and DESIGNATION or
         DEPARTMENT. These are sample integration coordinates, not an application
         source-code change; the current UserLookupCatalog remains static code.
    */
    INSERT INTO @ExpectedLookupRows
    (
        Id, Module, LookupType, Code, Value, DisplayOrder,
        IsActive, IsSystemLocked, CreatedAt, UpdatedAt
    )
    VALUES
        -- ApplicationProcessing / PRODUCT and SCHEME
        ('00000000-0000-0000-00F1-000000000001', N'ApplicationProcessing', N'PRODUCT', N'SAMPLE-PL', N'Sample Personal Loan', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000002', N'ApplicationProcessing', N'SCHEME', N'TN-MONTHLY', N'Tamil Nadu Monthly Scheme', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),

        -- Receipts / RECEIPT_COMPONENT (codes observed in receipt test fixtures)
        ('00000000-0000-0000-00F1-000000000003', N'Receipts', N'RECEIPT_COMPONENT', N'INSTALLMENT_INFLOW', N'Installment Inflow', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000004', N'Receipts', N'RECEIPT_COMPONENT', N'ODI', N'Overdue Interest (ODI)', 2, 1, 0, @SampleTimestamp, @SampleTimestamp),

        -- SystemAdmin document lookup types
        ('00000000-0000-0000-00F1-000000000005', N'SystemAdmin', N'DOC_CATEGORY', N'IDENTITY', N'Identity Document', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000006', N'SystemAdmin', N'APPLICABLE_ENTITY', N'INDIVIDUAL', N'Individual', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000007', N'SystemAdmin', N'CONSTITUTION', N'PRIVATE_LIMITED', N'Private Limited Company', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000008', N'SystemAdmin', N'VALIDATION_ENGINE', N'RULE_ENGINE', N'Rule Engine', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),

        -- Customer sample convention: Module = Customer; type names are uppercase.
        ('00000000-0000-0000-00F1-000000000009',  N'Customer', N'GROUP',                    N'SAMPLE_RETAIL_GROUP',    N'Retail Lending Sample Group', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000010',  N'Customer', N'INDUSTRY',                 N'SAMPLE_FIN_SERVICES',    N'Financial Services Sample', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000011',  N'Customer', N'CONSTITUTION',             N'SAMPLE_PRIVATE_LIMITED', N'Private Limited Company', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000012',  N'Customer', N'TITLE',                    N'MR',                    N'Mr', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000013',  N'Customer', N'MARITAL_STATUS',            N'MARRIED',               N'Married', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000014',  N'Customer', N'CUSTOMER_BUSINESS_TYPE',    N'SAMPLE_RETAIL',          N'Retail Trading', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000015',  N'Customer', N'CUSTOMER_BUSINESS_SUBTYPE', N'SAMPLE_GENERAL_TRADE',   N'General Trading', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000016',  N'Customer', N'INDUSTRY_SECTOR',           N'SAMPLE_FINANCE',        N'Financial Services', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000017',  N'Customer', N'SUB_SECTOR',                N'SAMPLE_LENDING',        N'Retail Lending', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000018',  N'Customer', N'TRACK_TYPE',                N'SAMPLE_REVIEW',          N'Periodic Review', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000019',  N'Customer', N'ENTITY_ROLE',               N'SAMPLE_APPLICANT',      N'Applicant', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),

        -- User Management sample convention: Module = UserManagement.
        ('00000000-0000-0000-00F1-000000000020', N'UserManagement', N'DESIGNATION', N'MGR', N'Manager', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000021', N'UserManagement', N'DESIGNATION', N'OFF', N'Officer', 2, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000022', N'UserManagement', N'DESIGNATION', N'CLK', N'Clerk', 3, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000023', N'UserManagement', N'DESIGNATION', N'EXE', N'Executive', 4, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000024', N'UserManagement', N'DEPARTMENT',  N'OPS', N'Operations', 1, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000025', N'UserManagement', N'DEPARTMENT',  N'CRD', N'Credit', 2, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000026', N'UserManagement', N'DEPARTMENT',  N'IT',  N'Information Technology', 3, 1, 0, @SampleTimestamp, @SampleTimestamp),
        ('00000000-0000-0000-00F1-000000000027', N'UserManagement', N'DEPARTMENT',  N'FIN', N'Finance', 4, 1, 0, @SampleTimestamp, @SampleTimestamp);

    DECLARE @ExpectedNationalityRows table
    (
        Id uniqueidentifier NOT NULL,
        Code nvarchar(100) NOT NULL,
        Name nvarchar(200) NOT NULL,
        IsActive bit NOT NULL,
        CreatedAt datetime2(7) NOT NULL,
        UpdatedAt datetime2(7) NOT NULL,
        PRIMARY KEY (Code),
        UNIQUE (Id)
    );

    /*
       This ID matches the repository's DemandSample StableId("Nationality", "IN")
       result for SAMPLE-DP-V1. Matching that existing sample convention avoids a
       false conflict if the Demand sample seeder has already created the row.
    */
    INSERT INTO @ExpectedNationalityRows (Id, Code, Name, IsActive, CreatedAt, UpdatedAt)
    VALUES
        ('54ebd30d-b865-df90-1bf8-671da2fc6399', N'IN', N'Indian', 1, @SampleTimestamp, @SampleTimestamp);

    /* Lock both target tables at table level for the whole transaction. HOLDLOCK
       supplies serializable behavior without assuming a composite lookup index. */
    IF EXISTS
       (
           SELECT Module, LookupType, Code
           FROM dbo.lookup_values WITH (TABLOCKX, HOLDLOCK)
           GROUP BY Module, LookupType, Code
           HAVING COUNT(*) > 1
       )
    BEGIN
        THROW 51107, N'Preflight failed: duplicate natural keys already exist in dbo.lookup_values.', 1;
    END;

    IF EXISTS
       (
           SELECT Code
           FROM dbo.nationalities WITH (TABLOCKX, HOLDLOCK)
           GROUP BY Code
           HAVING COUNT(*) > 1
       )
    BEGIN
        THROW 51108, N'Preflight failed: duplicate Code values already exist in dbo.nationalities.', 1;
    END;

    /* Reject an existing natural-key row unless its deterministic ID and all
       catalog fields agree. Exact rows are retained and never updated. */
    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedLookupRows AS expected
           INNER JOIN dbo.lookup_values AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
               ON actual.Module = expected.Module
              AND actual.LookupType = expected.LookupType
              AND actual.Code = expected.Code
           WHERE actual.Id <> expected.Id
              OR actual.Value <> expected.Value
              OR actual.DisplayOrder <> expected.DisplayOrder
              OR actual.IsActive <> expected.IsActive
              OR actual.IsSystemLocked <> expected.IsSystemLocked
       )
       OR EXISTS
       (
           SELECT 1
           FROM @ExpectedLookupRows AS expected
           INNER JOIN dbo.lookup_values AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
               ON actual.Id = expected.Id
           WHERE actual.Module <> expected.Module
              OR actual.LookupType <> expected.LookupType
              OR actual.Code <> expected.Code
       )
    BEGIN
        THROW 51109, N'Preflight failed: a lookup sample natural key or deterministic Id conflicts with existing data.', 1;
    END;

    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedNationalityRows AS expected
           INNER JOIN dbo.nationalities AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
               ON actual.Code = expected.Code
           WHERE actual.Id <> expected.Id
              OR actual.Name <> expected.Name
              OR actual.IsActive <> expected.IsActive
       )
       OR EXISTS
       (
           SELECT 1
           FROM @ExpectedNationalityRows AS expected
           INNER JOIN dbo.nationalities AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
               ON actual.Id = expected.Id
           WHERE actual.Code <> expected.Code
       )
    BEGIN
        THROW 51110, N'Preflight failed: the nationality sample Code or deterministic Id conflicts with existing data.', 1;
    END;

    INSERT INTO dbo.lookup_values
    (
        Id, Module, LookupType, Code, Value, DisplayOrder,
        IsActive, IsSystemLocked, CreatedAt, UpdatedAt
    )
    SELECT expected.Id, expected.Module, expected.LookupType, expected.Code, expected.Value,
           expected.DisplayOrder, expected.IsActive, expected.IsSystemLocked,
           expected.CreatedAt, expected.UpdatedAt
    FROM @ExpectedLookupRows AS expected
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM dbo.lookup_values AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
        WHERE actual.Module = expected.Module
          AND actual.LookupType = expected.LookupType
          AND actual.Code = expected.Code
    );

    INSERT INTO dbo.nationalities
    (
        Id, Code, Name, IsActive, CreatedAt, UpdatedAt
    )
    SELECT expected.Id, expected.Code, expected.Name, expected.IsActive,
           expected.CreatedAt, expected.UpdatedAt
    FROM @ExpectedNationalityRows AS expected
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM dbo.nationalities AS actual WITH (UPDLOCK, HOLDLOCK, TABLOCKX)
        WHERE actual.Code = expected.Code
    );

    /* Postflight checks run before commit and require exactly one exact row. */
    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedLookupRows AS expected
           WHERE (SELECT COUNT(*)
                  FROM dbo.lookup_values AS actual WITH (TABLOCKX, HOLDLOCK)
                  WHERE actual.Module = expected.Module
                    AND actual.LookupType = expected.LookupType
                    AND actual.Code = expected.Code) <> 1
              OR NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.lookup_values AS actual WITH (TABLOCKX, HOLDLOCK)
                  WHERE actual.Id = expected.Id
                    AND actual.Module = expected.Module
                    AND actual.LookupType = expected.LookupType
                    AND actual.Code = expected.Code
                    AND actual.Value = expected.Value
                    AND actual.DisplayOrder = expected.DisplayOrder
                    AND actual.IsActive = expected.IsActive
                    AND actual.IsSystemLocked = expected.IsSystemLocked
              )
       )
    BEGIN
        THROW 51111, N'Postflight failed: one or more lookup sample rows are missing, duplicated, or incorrect.', 1;
    END;

    IF EXISTS
       (
           SELECT 1
           FROM @ExpectedNationalityRows AS expected
           WHERE (SELECT COUNT(*)
                  FROM dbo.nationalities AS actual WITH (TABLOCKX, HOLDLOCK)
                  WHERE actual.Code = expected.Code) <> 1
              OR NOT EXISTS
              (
                  SELECT 1
                  FROM dbo.nationalities AS actual WITH (TABLOCKX, HOLDLOCK)
                  WHERE actual.Id = expected.Id
                    AND actual.Code = expected.Code
                    AND actual.Name = expected.Name
                    AND actual.IsActive = expected.IsActive
              )
       )
    BEGIN
        THROW 51112, N'Postflight failed: the nationality sample row is missing, duplicated, or incorrect.', 1;
    END;

    COMMIT TRANSACTION;

    SELECT
        N'Non-authoritative sample lookup rows present after seed' AS Report,
        actual.Id, actual.Module, actual.LookupType, actual.Code, actual.Value,
        actual.DisplayOrder, actual.IsActive, actual.IsSystemLocked,
        actual.CreatedAt, actual.UpdatedAt
    FROM dbo.lookup_values AS actual
    INNER JOIN @ExpectedLookupRows AS expected
        ON expected.Id = actual.Id
    ORDER BY actual.Module, actual.LookupType, actual.DisplayOrder, actual.Code;

    SELECT
        N'Non-authoritative sample nationality rows present after seed' AS Report,
        actual.Id, actual.Code, actual.Name, actual.IsActive,
        actual.CreatedAt, actual.UpdatedAt
    FROM dbo.nationalities AS actual
    INNER JOIN @ExpectedNationalityRows AS expected
        ON expected.Id = actual.Id
    ORDER BY actual.Code;

    SELECT
        N'Sample scope summary' AS Report,
        expected.Module,
        expected.LookupType,
        COUNT(*) AS SampleRowCount
    FROM @ExpectedLookupRows AS expected
    GROUP BY expected.Module, expected.LookupType
    ORDER BY expected.Module, expected.LookupType;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
    BEGIN
        ROLLBACK TRANSACTION;
    END;

    THROW;
END CATCH;
