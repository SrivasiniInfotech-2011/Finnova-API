USE [Finnova];
GO

-- Idempotent program-access repair for the confirmed existing System Admin role center.
-- This script is intentionally not executed as part of this task.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

DECLARE @ExpectedServer sysname = N'DESKTOP-NA7T2EQ';
DECLARE @ExpectedDatabase sysname = N'Finnova';
DECLARE @LoginEmail nvarchar(120) = N'admin@finnova.com';
DECLARE @RoleCenterName nvarchar(100) = N'System Admin';
DECLARE @ExpectedActiveProgramCount int = 9;
DECLARE @UserAccountId uniqueidentifier;
DECLARE @LineOfBusinessId uniqueidentifier;
DECLARE @ActiveAccountCount int;
DECLARE @ActiveProgramCount int;
DECLARE @ActiveLineOfBusinessCount int;
DECLARE @ExistingRoleCenterCount int;
DECLARE @BeforeAssignmentCount int;
DECLARE @AfterAssignmentCount int;
DECLARE @InsertedAssignmentCount int;

BEGIN TRY
    BEGIN TRANSACTION;

    IF CAST(SERVERPROPERTY(N'ServerName') AS sysname) <> @ExpectedServer
        THROW 51200, N'Preflight failed: the active SQL Server is not DESKTOP-NA7T2EQ.', 1;

    IF DB_NAME() <> @ExpectedDatabase
        THROW 51201, N'Preflight failed: the active database is not Finnova.', 1;

    -- The role-center catalog is application-defined. There is no role-center table to create or
    -- mutate; this exact existing catalog key is the only role center permitted by this script.
    IF @RoleCenterName <> N'System Admin'
        THROW 51202, N'Preflight failed: only the existing System Admin role center is permitted.', 1;

    SELECT @ActiveAccountCount = COUNT(*)
    FROM dbo.user_accounts WITH (UPDLOCK, HOLDLOCK)
    WHERE Email = @LoginEmail
      AND IsActive = 1;

    IF @ActiveAccountCount <> 1
        THROW 51203, N'Preflight failed: exactly one active account must match admin@finnova.com.', 1;

    SELECT @UserAccountId = Id
    FROM dbo.user_accounts WITH (UPDLOCK, HOLDLOCK)
    WHERE Email = @LoginEmail
      AND IsActive = 1;

    SELECT @ActiveProgramCount = COUNT(*)
    FROM dbo.programs WITH (UPDLOCK, HOLDLOCK)
    WHERE IsActive = 1;

    IF @ActiveProgramCount <> @ExpectedActiveProgramCount
        THROW 51204, N'Preflight failed: the active-program catalog is not the confirmed nine-program scope.', 1;

    -- Existing target assignments identify the one active LOB already selected for this access
    -- profile. Refuse to guess a LOB when the existing target profile is absent or ambiguous.
    SELECT @ActiveLineOfBusinessCount = COUNT(DISTINCT a.LineOfBusinessId)
    FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
    JOIN dbo.lines_of_business AS lob WITH (UPDLOCK, HOLDLOCK)
      ON lob.Id = a.LineOfBusinessId
     AND lob.IsActive = 1
    WHERE a.UserAccountId = @UserAccountId
      AND a.RoleCenterName = @RoleCenterName;

    IF @ActiveLineOfBusinessCount <> 1
        THROW 51205, N'Preflight failed: the target System Admin assignments must resolve to exactly one active LOB.', 1;

    SELECT @LineOfBusinessId = MAX(a.LineOfBusinessId)
    FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
    JOIN dbo.lines_of_business AS lob WITH (UPDLOCK, HOLDLOCK)
      ON lob.Id = a.LineOfBusinessId
     AND lob.IsActive = 1
    WHERE a.UserAccountId = @UserAccountId
      AND a.RoleCenterName = @RoleCenterName;

    -- Verify that the existing target catalog rows use System Admin only. No role center is
    -- created, renamed, or assigned to another user.
    SELECT @ExistingRoleCenterCount = COUNT(DISTINCT a.RoleCenterName)
    FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
    WHERE a.UserAccountId = @UserAccountId;

    IF @ExistingRoleCenterCount <> 1
       OR NOT EXISTS
       (
           SELECT 1
           FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
           WHERE a.UserAccountId = @UserAccountId
             AND a.RoleCenterName = @RoleCenterName
       )
        THROW 51206, N'Preflight failed: the target must already use the existing System Admin role center.', 1;

    SELECT @BeforeAssignmentCount = COUNT(*)
    FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
    JOIN dbo.programs AS p WITH (UPDLOCK, HOLDLOCK) ON p.Id = a.ProgramId AND p.IsActive = 1
    WHERE a.UserAccountId = @UserAccountId
      AND a.LineOfBusinessId = @LineOfBusinessId
      AND a.RoleCenterName = @RoleCenterName;

    IF EXISTS
    (
        SELECT a.ProgramId
        FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
        JOIN dbo.programs AS p WITH (UPDLOCK, HOLDLOCK) ON p.Id = a.ProgramId AND p.IsActive = 1
        WHERE a.UserAccountId = @UserAccountId
          AND a.LineOfBusinessId = @LineOfBusinessId
          AND a.RoleCenterName = @RoleCenterName
        GROUP BY a.ProgramId
        HAVING COUNT(*) > 1
    )
        THROW 51207, N'Preflight failed: a target active program has duplicate assignments.', 1;

    -- Enumerate the live active-program catalog. Program names are deliberately not hard-coded.
    -- Missing rows receive all four rights; existing rows are never updated or removed.
    INSERT INTO dbo.user_access_assignments
    (
        Id,
        UserAccountId,
        UserGroupId,
        LineOfBusinessId,
        RoleCenterName,
        ProgramId,
        RoleCode,
        CanAdd,
        CanModify,
        CanQuery,
        CanDelete
    )
    SELECT
        NEWID(),
        @UserAccountId,
        NULL,
        @LineOfBusinessId,
        @RoleCenterName,
        p.Id,
        UPPER(@RoleCenterName + p.ProgramName),
        1,
        1,
        1,
        1
    FROM dbo.programs AS p WITH (UPDLOCK, HOLDLOCK)
    WHERE p.IsActive = 1
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
          WHERE a.UserAccountId = @UserAccountId
            AND a.LineOfBusinessId = @LineOfBusinessId
            AND a.RoleCenterName = @RoleCenterName
            AND a.ProgramId = p.Id
      );

    SET @InsertedAssignmentCount = @@ROWCOUNT;

    SELECT @AfterAssignmentCount = COUNT(*)
    FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
    JOIN dbo.programs AS p WITH (UPDLOCK, HOLDLOCK) ON p.Id = a.ProgramId AND p.IsActive = 1
    WHERE a.UserAccountId = @UserAccountId
      AND a.LineOfBusinessId = @LineOfBusinessId
      AND a.RoleCenterName = @RoleCenterName;

    IF @AfterAssignmentCount <> @ActiveProgramCount
        THROW 51208, N'Postflight failed: not every active program is assigned to the target.', 1;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.programs AS p WITH (UPDLOCK, HOLDLOCK)
        WHERE p.IsActive = 1
          AND NOT EXISTS
          (
              SELECT 1
              FROM dbo.user_access_assignments AS a WITH (UPDLOCK, HOLDLOCK)
              WHERE a.UserAccountId = @UserAccountId
                AND a.LineOfBusinessId = @LineOfBusinessId
                AND a.RoleCenterName = @RoleCenterName
                AND a.ProgramId = p.Id
          )
    )
        THROW 51209, N'Postflight failed: an active program is missing from the target access profile.', 1;

    COMMIT TRANSACTION;

    SELECT
        @ExpectedServer AS ExpectedServer,
        @ExpectedDatabase AS ExpectedDatabase,
        @ActiveAccountCount AS ActiveAccountCount,
        @UserAccountId AS UserAccountId,
        @RoleCenterName AS RoleCenterName,
        @LineOfBusinessId AS LineOfBusinessId,
        @ActiveProgramCount AS ActiveProgramCount,
        @BeforeAssignmentCount AS AssignmentCountBefore,
        @InsertedAssignmentCount AS InsertedAssignmentCount,
        @AfterAssignmentCount AS AssignmentCountAfter,
        CASE WHEN @InsertedAssignmentCount = 0 THEN N'AlreadyPresent' ELSE N'InsertedMissingOnly' END AS ActionTaken;

    -- Independent postflight detail: one row per active program, with no guessed program names.
    SELECT
        p.Id AS ProgramId,
        p.ProgramName,
        p.DisplayName,
        p.IsActive,
        a.Id AS AssignmentId,
        a.UserAccountId,
        a.LineOfBusinessId,
        a.RoleCenterName,
        a.RoleCode,
        a.CanAdd,
        a.CanModify,
        a.CanQuery,
        a.CanDelete
    FROM dbo.programs AS p
    JOIN dbo.user_access_assignments AS a
      ON a.ProgramId = p.Id
     AND a.UserAccountId = @UserAccountId
     AND a.LineOfBusinessId = @LineOfBusinessId
     AND a.RoleCenterName = @RoleCenterName
    WHERE p.IsActive = 1
    ORDER BY p.ProgramName;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
