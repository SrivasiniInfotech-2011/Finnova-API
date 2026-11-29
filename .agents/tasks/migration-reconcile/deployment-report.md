# Migration reconciliation and deployment report

## Status

**Deployment stopped after the established EF update command failed.** No migration was recorded as applied by this attempt, and no destructive database operation was run. The required `user_account_roles` and challan tables remain absent because the failed migration was rolled back.

## Confirmed target and baseline

Read-only verification used Windows authentication against:

- Server: `DESKTOP-NA7T2EQ`
- Database: `Finnova`
- Connection source: `Finnova.SystemAdminService/appsettings.json` and `appsettings.Development.json`

Command:

```powershell
$query = @'
SET NOCOUNT ON;
SELECT DB_NAME() AS DatabaseName, @@SERVERNAME AS ServerName;
SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
...
'@
sqlcmd.exe -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -W -s ' | ' -Q $query
```

The live migration head is:

```text
20261122141520_SeedTamilNaduReferenceLocations
```

The database also contains the earlier applied migrations through `20260930131327_AddCourtAndAudit`. The supplied statement that the database was currently at the September migration was incomplete; the actual live head above was used for SQL generation and deployment.

Before the attempted update, these objects were absent:

- `app_roles`
- `user_account_roles`
- `challan_rule_sets`
- `challan_rule_set_drawee_bank_rows`
- `challan_rule_set_audit_entries`
- `challan_rule_set_idempotencies`
- `challans`
- `challan_receipts`
- `challan_routing_snapshots`
- `challan_audit_entries`
- `challan_generation_idempotencies`

The baseline also has no `Customers` table, and the pending receipt migration has no earlier migration in the live history that creates it.

## Reconciled migration artifacts

Changed only EF migration files:

- `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs`
  - Creates `app_roles` exactly once.
  - Creates `user_account_roles` exactly once.
  - Defines the composite key `(UserAccountId, AppRoleId)`.
  - Defines the `AppRoleId` index.
  - Defines Restrict foreign keys to `app_roles(Id)` and `user_accounts(Id)`.
  - Seeds the complete six-row deterministic role catalog after creating `app_roles`.
  - Retains the existing receipt-processing table operations.
- `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs`
  - Replaced the duplicated mixed migration body with only the four rule-set tables:
    `challan_rule_sets`, `challan_rule_set_drawee_bank_rows`, `challan_rule_set_audit_entries`, and `challan_rule_set_idempotencies`.
  - Retains only their intended indexes and the cascade mapping-row foreign key.
  - Contains no receipt, authorization, appropriation, rename, alter, or drop operations.
- `Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.cs`
  - Replaced the duplicated mixed migration body with only the five processing tables:
    `challans`, `challan_receipts`, `challan_routing_snapshots`, `challan_audit_entries`, and `challan_generation_idempotencies`.
  - Retains only their intended indexes and cascade foreign keys.
  - Contains no receipt, authorization, appropriation, rename, alter, or drop operations.
- `Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.cs`
  - Remained the ordered delta for the six current-model columns. It was not changed.

The existing migration designers and model snapshot were not changed. They already carry the current model metadata and matching migration IDs. No application source, frontend, specification, or test file was changed.

## SQL inspection before deployment

Command:

```powershell
dotnet ef migrations script 20261122141520_SeedTamilNaduReferenceLocations 20261126164326_AddChallanFeatureSchema `
  --project Finnova.Repository/Finnova.Repository.csproj `
  --startup-project Finnova.SystemAdminService/Finnova.SystemAdminService.csproj
```

The command completed successfully. The generated SQL showed:

- One `CREATE TABLE [app_roles]`.
- One `CREATE TABLE [user_account_roles]`.
- One create for each of the nine challan tables.
- One create for each required role/challan index.
- The role composite key and both Restrict foreign keys.
- The three cascade challan child foreign keys.
- The six feature-delta columns added once by `20261126164326_AddChallanFeatureSchema`.
- Zero `DROP TABLE`, `DROP COLUMN`, or `DROP DATABASE` operations.
- No receipt authorization or appropriation operations in either reconciled challan migration.

The generated range also necessarily included the pre-existing pending `AddReceiptProcessing` receipt tables. That migration was inspected separately and exposed the deployment blocker below.

## EF commands and results

The initial EF command failed because the running local service held the output DLLs. The process was confirmed as:

```text
PID 12816
Finnova.SystemAdminService.exe
E:\Finnova\Finnova-API\Finnova.SystemAdminService\bin\Debug\net10.0\Finnova.SystemAdminService.exe
```

The locally running service was stopped with the parent-session authorization to release the lock. After that:

```powershell
dotnet ef migrations list --project Finnova.Repository/Finnova.Repository.csproj --startup-project Finnova.SystemAdminService/Finnova.SystemAdminService.csproj
```

completed successfully and listed these pending migrations:

```text
20261123171512_AddReceiptProcessing (Pending)
20261126144343_AddChallanRuleSetDepositBankMapping (Pending)
20261126144421_AddChallanProcessingPayInSlip (Pending)
20261126164326_AddChallanFeatureSchema (Pending)
```

The established deployment command was then run exactly as required:

```powershell
dotnet ef database update --project Finnova.Repository/Finnova.Repository.csproj --startup-project Finnova.SystemAdminService/Finnova.SystemAdminService.csproj
```

EF began `20261123171512_AddReceiptProcessing`. It created `app_roles` and `user_account_roles` inside the migration transaction, then failed while creating `receipts`:

```text
Foreign key 'FK_receipts_Customers_CustomerId' references invalid table 'Customers'.
Could not create constraint or index.
```

Exit code: `1`.

## Post-failure verification

Read-only command:

```powershell
$query = @'
SET NOCOUNT ON;
SELECT DB_NAME() AS DatabaseName, @@SERVERNAME AS ServerName;
SELECT name FROM sys.tables WHERE name LIKE '%ustomer%' OR name IN ('app_roles','user_account_roles','fa_bank_accounts','receipts');
SELECT MigrationId FROM dbo.__EFMigrationsHistory WHERE MigrationId >= '20261122141520_SeedTamilNaduReferenceLocations' ORDER BY MigrationId;
SELECT OBJECT_ID(N'dbo.app_roles', N'U') AS AppRolesObjectId,
       OBJECT_ID(N'dbo.user_account_roles', N'U') AS UserAccountRolesObjectId,
       OBJECT_ID(N'dbo.fa_bank_accounts', N'U') AS FaBankAccountsObjectId,
       OBJECT_ID(N'dbo.receipts', N'U') AS ReceiptsObjectId;
'@
sqlcmd.exe -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -W -s ' | ' -Q $query
```

Results:

- The database remained `Finnova` on `DESKTOP-NA7T2EQ`.
- `__EFMigrationsHistory` remained at `20261122141520_SeedTamilNaduReferenceLocations`.
- `app_roles`, `user_account_roles`, `fa_bank_accounts`, and `receipts` were all absent after the failed update, confirming rollback of the failed migration transaction.
- No challan table was created.
- A complete object check returned `NULL` for `app_roles`, `user_account_roles`, and all nine required challan tables.
- `SELECT 1 AS DatabaseSmokeCheck` returned `1`.
- No data deletion, destructive rollback, database reset, or manual history-row insertion occurred.

## Remaining blocker and required decision

Deployment cannot safely continue from the current artifacts because the first pending migration includes a legitimate receipt foreign key to `Customers`, while the confirmed live baseline has no `Customers` table and no pending migration in the chain creates it. Removing that foreign key or marking the receipt migration applied without its receipt schema would create model/schema drift and would violate the migration-history safety condition.

Before retrying deployment, one of these must be explicitly resolved:

1. Provide or confirm the missing customer baseline migration/schema and its safe ordering before `AddReceiptProcessing`; or
2. Re-scope the pending receipt migration ownership so the role/challan chain can be applied without falsely recording receipt schema as applied.

The role/challan SQL itself passed the exact-once and non-destructive inspection. The database update was not successful, so the missing table issue is not claimed as fixed.

## Follow-up independent verification and review gate status

The review gate was re-read before this follow-up. It remains `CHANGES_REQUESTED` with these blocking metadata findings:

- `20261126144343_AddChallanRuleSetDepositBankMapping.Designer.cs` still models all nine challan tables although its migration body owns only the four rule-set tables.
- `20261126144421_AddChallanProcessingPayInSlip.Designer.cs` still models all nine challan tables although its migration body owns only the five processing tables.
- `20261123171512_AddReceiptProcessing.Designer.cs` still maps `Receipts`, `ReceiptLines`, and `FaBankAccounts` while the migration body and current configuration use lowercase names. It also models the `Customers` dependency absent from the confirmed baseline.
- `FinnovaDbContextModelSnapshot.cs` has not been regenerated from a final, ordered ownership chain.

Independent target verification was run again without modifying the database:

```powershell
sqlcmd.exe -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -W -s ' | ' -Q $query
```

Observed results:

- `DB_NAME()` = `Finnova`; `@@SERVERNAME` = `DESKTOP-NA7T2EQ`.
- `__EFMigrationsHistory` still ends at `20261122141520_SeedTamilNaduReferenceLocations`.
- `user_accounts` exists; `app_roles`, `user_account_roles`, `Customers`, and all nine challan tables are absent.
- The physical `user_accounts.UserName` is `nvarchar(60)` and `Role` is `nvarchar(100)`, while the current model metadata uses shorter lengths. This drift was not altered.

The exact pending-range SQL was generated without applying it:

```powershell
dotnet ef migrations script 20261122141520_SeedTamilNaduReferenceLocations 20261126164326_AddChallanFeatureSchema --project Finnova.Repository/Finnova.Repository.csproj --startup-project Finnova.SystemAdminService/Finnova.SystemAdminService.csproj --no-build
```

The command exited `0`. Operation inspection found exactly one `CREATE TABLE` for each of `app_roles`, `user_account_roles`, and the nine challan tables, zero `DROP TABLE`, `DROP COLUMN`, or `DROP DATABASE` operations, and one receipt foreign-key reference named `FK_receipts_Customers_CustomerId`. The script still includes the pending receipt migration before the challan migrations.

No source, frontend, specification, test, or database object was modified during this follow-up. No migration history row was inserted. No deployment retry was run.

The deployment stop remains mandatory. The receipt migration's legitimate `Customers` foreign key has no owning migration in the live chain, and the current model/snapshot metadata is not consistent with the edited migration bodies. Adding or omitting `Customers`, removing the receipt foreign key, or marking receipt history as applied would each be an ownership/model decision with schema or application-visible consequences. The owner must provide the missing customer baseline/schema ownership or explicitly re-scope the pending receipt migration before the designers and snapshot can be safely regenerated and deployment retried.
