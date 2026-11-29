USE [Finnova];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

DECLARE @LoginEmail nvarchar(120) = N'admin@finnova.com';
DECLARE @RoleName nvarchar(100) = N'Admin';
DECLARE @ExpectedServer sysname = N'DESKTOP-NA7T2EQ';
DECLARE @ExpectedDatabase sysname = N'Finnova';
DECLARE @AdminRoleId uniqueidentifier = '00000000-0000-0000-0003-000000000007';
DECLARE @SeedCreatedAt datetime2(7) = '2024-01-01T00:00:00.0000000';
DECLARE @AdminDescription nvarchar(400) = N'Application administrator.';
DECLARE @UserAccountId uniqueidentifier;
DECLARE @RoleId uniqueidentifier;
DECLARE @BeforeAssignmentCount int;
DECLARE @AfterAssignmentCount int;
DECLARE @RoleCount int;
DECLARE @ActiveAccountCount int;

BEGIN TRY
    BEGIN TRANSACTION;

    IF CAST(SERVERPROPERTY(N'ServerName') AS sysname) <> @ExpectedServer
        THROW 51100, N'Preflight failed: the active SQL Server is not DESKTOP-NA7T2EQ.', 1;

    IF DB_NAME() <> @ExpectedDatabase
        THROW 51101, N'Preflight failed: the active database is not Finnova.', 1;

    SELECT @ActiveAccountCount = COUNT(*)
    FROM dbo.user_accounts WITH (UPDLOCK, HOLDLOCK)
    WHERE Email = @LoginEmail
      AND IsActive = 1;

    IF @ActiveAccountCount <> 1
        THROW 51102, N'Preflight failed: exactly one active account must match admin@finnova.com.', 1;

    SELECT @UserAccountId = Id
    FROM dbo.user_accounts WITH (UPDLOCK, HOLDLOCK)
    WHERE Email = @LoginEmail
      AND IsActive = 1;

    SELECT @RoleCount = COUNT(*), @RoleId = MAX(Id)
    FROM dbo.app_roles WITH (UPDLOCK, HOLDLOCK)
    WHERE Name = @RoleName;

    IF @RoleCount > 1
        THROW 51103, N'Preflight failed: more than one application role named Admin exists.', 1;

    IF @RoleCount = 0
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.app_roles WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @AdminRoleId
        )
            THROW 51104, N'Preflight failed: the reserved Admin role identifier belongs to another role.', 1;

        INSERT INTO dbo.app_roles (Id, Name, Description, IsSystem, CreatedAt)
        VALUES (@AdminRoleId, @RoleName, @AdminDescription, 1, @SeedCreatedAt);

        SET @RoleId = @AdminRoleId;
    END;

    SELECT @RoleCount = COUNT(*), @RoleId = MAX(Id)
    FROM dbo.app_roles WITH (UPDLOCK, HOLDLOCK)
    WHERE Name = @RoleName;

    IF @RoleCount <> 1 OR @RoleId IS NULL
        THROW 51105, N'Post-insert verification failed: exactly one Admin role is required.', 1;

    SELECT @BeforeAssignmentCount = COUNT(*)
    FROM dbo.user_account_roles WITH (UPDLOCK, HOLDLOCK)
    WHERE UserAccountId = @UserAccountId
      AND AppRoleId = @RoleId;

    IF @BeforeAssignmentCount > 1
        THROW 51106, N'Preflight failed: the target user-role assignment is ambiguous.', 1;

    IF @BeforeAssignmentCount = 0
    BEGIN
        INSERT INTO dbo.user_account_roles (UserAccountId, AppRoleId)
        VALUES (@UserAccountId, @RoleId);
    END;

    SELECT @AfterAssignmentCount = COUNT(*)
    FROM dbo.user_account_roles WITH (UPDLOCK, HOLDLOCK)
    WHERE UserAccountId = @UserAccountId
      AND AppRoleId = @RoleId;

    IF @AfterAssignmentCount <> 1
        THROW 51107, N'Postflight failed: the target user-role assignment was not established exactly once.', 1;

    COMMIT TRANSACTION;

    SELECT
        CAST(@ActiveAccountCount AS int) AS ActiveAccountCount,
        @UserAccountId AS UserAccountId,
        @RoleId AS AdminRoleId,
        @BeforeAssignmentCount AS AssignmentCountBefore,
        @AfterAssignmentCount AS AssignmentCountAfter,
        CASE WHEN @BeforeAssignmentCount = 0 THEN N'Inserted' ELSE N'AlreadyPresent' END AS AssignmentAction;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

-- Independent postflight query: confirms the effective Admin role for the exact active account.
SELECT
    ua.Id AS UserAccountId,
    ua.Email,
    ua.IsActive,
    ar.Id AS AppRoleId,
    ar.Name AS RoleName,
    ar.IsSystem,
    COUNT(*) AS AssignmentCount
FROM dbo.user_accounts AS ua
JOIN dbo.user_account_roles AS uar ON uar.UserAccountId = ua.Id
JOIN dbo.app_roles AS ar ON ar.Id = uar.AppRoleId
WHERE ua.Email = N'admin@finnova.com'
  AND ua.IsActive = 1
  AND ar.Name = N'Admin'
GROUP BY ua.Id, ua.Email, ua.IsActive, ar.Id, ar.Name, ar.IsSystem;
