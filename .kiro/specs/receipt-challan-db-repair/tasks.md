# Copy-and-Paste Task Plan: Receipt/Challan Database Repair

**Scope:** backend repository only, `e:\Finnova\Finnova-API`  
**Target:** SQL Server `DESKTOP-NA7T2EQ`, database `Finnova`  
**Safe head:** `20261126164326_AddChallanFeatureSchema`  
**Deferred:** `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation`  

This file is a runbook. Apply one task at a time and record the command and result. Do not stage or commit. Do not create the later deployment script. Do not run any command that drops, resets, recreates, truncates, deletes, or updates business data.

The migration designer files are generated artifacts. Their complete contents depend on the final checked-out model, so the replacement payload for each designer is the full file emitted by the repository's EF generation process after reconciliation, not a hand-copied partial snippet. Never use a partial designer edit to conceal a model mismatch.

## Task 1 — Reinspect the checkout and live database

- [ ] 1.1 RUN the following from `e:\Finnova\Finnova-API` and save the console output in the command log, not in a deployment script:

```powershell
$ErrorActionPreference = 'Stop'

Get-Location
if ((Get-Location).Path -ne 'E:\Finnova\Finnova-API') {
    throw 'Wrong checkout. Stop.'
}

git status --short --branch
Get-ChildItem -Path '.agents\tasks\receipt-challan-db-repair' -Force -ErrorAction SilentlyContinue
Get-Content -Raw '.agents\tasks\receipt-challan-db-repair\review.json' -ErrorAction SilentlyContinue

dotnet ef migrations list `
  --project Finnova.Repository `
  --startup-project Finnova.AccountsService `
  --context FinnovaDbContext `
  --connection 'Server=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;TrustServerCertificate=True'
```

Expected result: the checkout is the intended repository, the review document is read, and the current migration list is known. Stop if the target or current head differs from the confirmed state and the difference is not explained by current files.

- [ ] 1.2 RUN this read-only baseline query. Capture all rows as the pre-deployment evidence; do not edit the query to omit non-zero existing tables.

```powershell
sqlcmd -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -Q @'
SET NOCOUNT ON;
SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;

SELECT MigrationId, ProductVersion
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;

SELECT s.name AS schema_name,
       t.name AS table_name,
       SUM(CASE WHEN p.index_id IN (0, 1) THEN p.rows ELSE 0 END) AS row_count
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
LEFT JOIN sys.partitions AS p ON p.object_id = t.object_id
GROUP BY s.name, t.name
ORDER BY s.name, t.name;

SELECT s.name AS schema_name, t.name AS table_name
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
WHERE t.name IN
(
    'Customers', 'loan_accounts', 'fa_bank_accounts', 'receipts',
    'receipt_add_less', 'receipt_audit_entries',
    'receipt_bank_transfer_details', 'receipt_cash_denominations',
    'receipt_cheque_details', 'receipt_lines', 'challan_rule_sets',
    'challan_rule_set_audit_entries', 'challan_rule_set_idempotencies',
    'challan_rule_set_drawee_bank_rows', 'challans',
    'challan_audit_entries', 'challan_generation_idempotencies',
    'challan_receipts', 'challan_routing_snapshots',
    'receipt_authorization_requests', 'receipt_appropriations'
)
ORDER BY s.name, t.name;
'@
```

Expected result: target identity, history, all current row counts, prerequisite state, and absence/presence of every expected or deferred object are recorded.

## Task 2 — Reconcile `AddReceiptProcessing` metadata

- [ ] 2.1 MODIFY `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs` only if its `Up`/`Down` body differs from the confirmed ownership. The `Up` method must create each of these exactly once and in dependency order:

```text
loan_accounts
fa_bank_accounts
receipts
receipt_add_less
receipt_audit_entries
receipt_bank_transfer_details
receipt_cash_denominations
receipt_cheque_details
receipt_lines
```

The body must retain `receipts.CustomerId -> dbo.Customers.Id`, receipt child FKs, and the configured loan-account FKs. It must not create receipt/challan cross-FKs, `fa_bank_accounts` FKs, loan origination FKs, authorization tables, or appropriation tables. Its `Down` method is metadata only and must not be executed.

- [ ] 2.2 MODIFY `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.Designer.cs` by replacing the complete file with the EF-generated post-migration model for this migration. Verify before accepting the replacement:

```text
- receipt tables use the configured lowercase names
- enum properties use the configured string conversions
- bounded string lengths match ReceiptConfiguration and child configurations
- receipt indexes include CustomerCode, BranchId + DocDate, DocDate + CreatedAtUtc, and ReceiptType + DocNo as configured
- Receipt.CustomerId has the Customers relationship
- ReceiptLine.LoanAccountId and ReceiptAddLess.LoanAccountId have the configured relationships
- no authorization/appropriation entities are present
- no challan tables owned by later migrations are present
```

Do not remove or weaken mappings from `Finnova.Repository/Context/FinnovaDbContext.cs` to make this designer pass.

## Task 3 — Reconcile historical ownership designers

- [ ] 3.1 MODIFY `Finnova.Repository/Migrations/20261122150000_AddApplicationRoles.Designer.cs` by replacing the complete file with the post-`AddApplicationRoles` EF-generated model. It must not contain Customer Onboarding, receipt, challan, authorization, or appropriation entities.

- [ ] 3.2 MODIFY `Finnova.Repository/Migrations/20261122160000_AddCustomerOnboarding.Designer.cs` by replacing the complete file with the post-`AddCustomerOnboarding` EF-generated model. It must contain Customers and its owned indexes/constraints, but must not contain receipt, challan, authorization, or appropriation entities.

- [ ] 3.3 MODIFY `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.Designer.cs` by replacing the complete file with the post-migration model containing the four rule-set tables only:

```text
challan_rule_sets
challan_rule_set_audit_entries
challan_rule_set_idempotencies
challan_rule_set_drawee_bank_rows
```

It must not contain the five processing/challan tables introduced by the next migration or deferred receipt authorization/appropriation entities.

- [ ] 3.4 MODIFY `Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.Designer.cs` by replacing the complete file with the post-migration model that adds only:

```text
challans
challan_audit_entries
challan_generation_idempotencies
challan_receipts
challan_routing_snapshots
```

It must retain the four predecessor rule-set tables and must not contain deferred authorization/appropriation entities.

- [ ] 3.5 MODIFY `Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.Designer.cs` by replacing the complete file with the post-migration model after its six nullable column additions. It must not introduce a table or relationship owned by the deferred migration.

## Task 4 — Reconcile the current model snapshot

- [ ] 4.1 MODIFY `Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs` only after Tasks 2 and 3 are complete. Replace the complete file with the EF-generated current model snapshot for the current `FinnovaDbContext` and all active configurations.

The snapshot must include all entities still registered by the current context, including deferred authorization/appropriation entities if those registrations remain, while preserving the four confirmed no-FK decisions. It must agree with the current configurations and have no pending model changes after generation.

- [ ] 4.2 RUN the following design-time checks. Do not apply a migration from this task.

```powershell
$ErrorActionPreference = 'Stop'

dotnet ef migrations has-pending-model-changes `
  --project Finnova.Repository `
  --startup-project Finnova.AccountsService `
  --context FinnovaDbContext `
  --connection 'Server=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;TrustServerCertificate=True'

dotnet ef migrations list `
  --project Finnova.Repository `
  --startup-project Finnova.AccountsService `
  --context FinnovaDbContext `
  --connection 'Server=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;TrustServerCertificate=True'
```

Expected result: no pending model changes, and the deferred migration remains listed locally but is not applied to the database. If pending changes remain, return to Tasks 2–4; do not apply SQL.

## Task 5 — Verify prerequisites and final ownership

- [ ] 5.1 READ the complete current files below and compare `Up`, designer metadata, snapshot, and configuration. Do not change files outside the approved migration metadata set unless an exact dependency blocker is found and reported:

```text
Finnova.Repository/Context/FinnovaDbContext.cs
Finnova.Repository/Configuration/LoanAccountConfiguration.cs
Finnova.Repository/Configuration/ReceiptConfiguration.cs
Finnova.Repository/Configuration/ChallanProcessingConfiguration.cs
Finnova.Repository/Configuration/ChallanRuleSetConfiguration.cs
Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs
Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs
Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.cs
Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.cs
Finnova.Repository/Migrations/20261126183347_AddDeferredReceiptAuthorizationAndAppropriation.cs
```

- [ ] 5.2 RUN this read-only prerequisite query immediately before SQL generation and record the result:

```powershell
sqlcmd -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -Q @'
SET NOCOUNT ON;

SELECT name AS table_name
FROM sys.tables
WHERE object_id = OBJECT_ID(N'dbo.Customers')
   OR object_id = OBJECT_ID(N'dbo.app_roles')
   OR object_id = OBJECT_ID(N'dbo.user_account_roles');

SELECT fk.name AS foreign_key_name,
       OBJECT_SCHEMA_NAME(fk.parent_object_id) + N'.' + OBJECT_NAME(fk.parent_object_id) AS child_table,
       OBJECT_SCHEMA_NAME(fk.referenced_object_id) + N'.' + OBJECT_NAME(fk.referenced_object_id) AS parent_table
FROM sys.foreign_keys AS fk
WHERE fk.parent_object_id IN
(
    OBJECT_ID(N'dbo.receipts'), OBJECT_ID(N'dbo.fa_bank_accounts'),
    OBJECT_ID(N'dbo.loan_accounts'), OBJECT_ID(N'dbo.challan_receipts')
)
   OR fk.referenced_object_id IN
(
    OBJECT_ID(N'dbo.receipts'), OBJECT_ID(N'dbo.fa_bank_accounts'),
    OBJECT_ID(N'dbo.loan_accounts'), OBJECT_ID(N'dbo.challan_receipts')
)
ORDER BY child_table, foreign_key_name;
'@
```

Expected result: `Customers`, `app_roles`, and `user_account_roles` are present before application. Existing target receipt/challan tables must either be absent or be explained by history and exact schema equivalence. Stop on an unexplained object.

## Task 6 — Generate and inspect exact forward SQL

- [ ] 6.1 RUN the following with the verified live head substituted only after Task 1 confirms it. Do not redirect the output to a file and do not create the later deployment script.

```powershell
$ErrorActionPreference = 'Stop'
$verifiedHead = '20261122160000_AddCustomerOnboarding'

if ($verifiedHead -ne '20261122160000_AddCustomerOnboarding') {
    throw 'The verified live head differs. Stop and re-plan the range.'
}

dotnet ef migrations script `
  $verifiedHead `
  20261126164326_AddChallanFeatureSchema `
  --project Finnova.Repository `
  --startup-project Finnova.AccountsService `
  --context FinnovaDbContext `
  --connection 'Server=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;TrustServerCertificate=True'
```

- [ ] 6.2 INSPECT the complete SQL output before continuing. The inspection must confirm all of the following:

```text
- exactly four safe-range migration-history inserts
- exactly 18 expected table creations, with no duplicate table name
- exactly six expected challan feature column additions
- each PK, index, check constraint, and FK is created once
- Customers and loan_accounts precede dependent receipt FKs
- challans precede challan_receipts, and challan_receipts precedes routing snapshots
- no Receipt.ChallanId FK
- no ChallanReceipt.ReceiptId FK
- no fa_bank_accounts FK
- no loan-account origination FKs
- no authorization/appropriation table or object
- no DROP TABLE, DROP INDEX, DROP COLUMN, DELETE, UPDATE, TRUNCATE, or table recreation in forward SQL
- no unrelated table, column, index, constraint, seed, or data operation
```

If any check fails, do not apply. Return to Tasks 2–4 and regenerate metadata.

## Task 7 — Capture final baseline and apply the safe range

- [ ] 7.1 RUN Task 1.2 again immediately before application. The two baseline outputs must be reconciled; if any existing row count changed unexpectedly, stop.

- [ ] 7.2 APPLY only the safe head using EF. The explicit connection prevents an accidental database target. Do not substitute the deferred migration ID.

```powershell
$ErrorActionPreference = 'Stop'

dotnet ef database update `
  20261126164326_AddChallanFeatureSchema `
  --project Finnova.Repository `
  --startup-project Finnova.AccountsService `
  --context FinnovaDbContext `
  --connection 'Server=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;TrustServerCertificate=True'
```

Expected result: EF applies only the pending safe migrations and writes their history rows. If the command fails, stop and run Task 8 read-only verification before considering any retry.

## Task 8 — Verify history, schema, relationships, and counts

- [ ] 8.1 RUN this read-only history/object verification query:

```powershell
sqlcmd -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -Q @'
SET NOCOUNT ON;

SELECT MigrationId, ProductVersion
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;

SELECT ExpectedMigrationId,
       CASE WHEN EXISTS
       (
           SELECT 1 FROM dbo.__EFMigrationsHistory h
           WHERE h.MigrationId = ExpectedMigrationId
       ) THEN 1 ELSE 0 END AS IsApplied
FROM (VALUES
    ('20261123171512_AddReceiptProcessing'),
    ('20261126144343_AddChallanRuleSetDepositBankMapping'),
    ('20261126144421_AddChallanProcessingPayInSlip'),
    ('20261126164326_AddChallanFeatureSchema')
) AS expected(ExpectedMigrationId);

SELECT CASE WHEN EXISTS
(
    SELECT 1 FROM dbo.__EFMigrationsHistory
    WHERE MigrationId = '20261126183347_AddDeferredReceiptAuthorizationAndAppropriation'
) THEN 1 ELSE 0 END AS DeferredMigrationIsApplied;

SELECT s.name AS schema_name, t.name AS table_name
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
WHERE t.name IN
(
    'loan_accounts', 'fa_bank_accounts', 'receipts',
    'receipt_add_less', 'receipt_audit_entries',
    'receipt_bank_transfer_details', 'receipt_cash_denominations',
    'receipt_cheque_details', 'receipt_lines', 'challan_rule_sets',
    'challan_rule_set_audit_entries', 'challan_rule_set_idempotencies',
    'challan_rule_set_drawee_bank_rows', 'challans',
    'challan_audit_entries', 'challan_generation_idempotencies',
    'challan_receipts', 'challan_routing_snapshots',
    'receipt_authorization_requests', 'receipt_appropriations'
)
ORDER BY s.name, t.name;
'@
```

Expected result: all four safe migration IDs are applied, the deferred ID is absent, all 18 expected tables exist once, and deferred tables are absent.

- [ ] 8.2 RUN this read-only structural verification query. Compare the output with the current configurations and the reconciled designers; do not accept an output that merely has the right table names.

```powershell
sqlcmd -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -Q @'
SET NOCOUNT ON;

SELECT OBJECT_SCHEMA_NAME(c.object_id) AS schema_name,
       OBJECT_NAME(c.object_id) AS table_name,
       c.name AS column_name,
       ty.name AS sql_type,
       c.max_length,
       c.is_nullable,
       c.is_identity
FROM sys.columns AS c
JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
WHERE c.object_id IN
(
    SELECT object_id FROM sys.tables
    WHERE name IN
    (
        'loan_accounts', 'fa_bank_accounts', 'receipts',
        'receipt_add_less', 'receipt_audit_entries',
        'receipt_bank_transfer_details', 'receipt_cash_denominations',
        'receipt_cheque_details', 'receipt_lines', 'challan_rule_sets',
        'challan_rule_set_audit_entries', 'challan_rule_set_idempotencies',
        'challan_rule_set_drawee_bank_rows', 'challans',
        'challan_audit_entries', 'challan_generation_idempotencies',
        'challan_receipts', 'challan_routing_snapshots'
    )
)
ORDER BY schema_name, table_name, c.column_id;

SELECT OBJECT_SCHEMA_NAME(i.object_id) AS schema_name,
       OBJECT_NAME(i.object_id) AS table_name,
       i.name AS index_name,
       i.is_unique,
       i.is_primary_key,
       i.is_unique_constraint,
       STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS index_columns
FROM sys.indexes AS i
JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE i.object_id IN
(
    SELECT object_id FROM sys.tables
    WHERE name IN
    (
        'loan_accounts', 'fa_bank_accounts', 'receipts',
        'receipt_add_less', 'receipt_audit_entries',
        'receipt_bank_transfer_details', 'receipt_cash_denominations',
        'receipt_cheque_details', 'receipt_lines', 'challan_rule_sets',
        'challan_rule_set_audit_entries', 'challan_rule_set_idempotencies',
        'challan_rule_set_drawee_bank_rows', 'challans',
        'challan_audit_entries', 'challan_generation_idempotencies',
        'challan_receipts', 'challan_routing_snapshots'
    )
)
GROUP BY i.object_id, i.name, i.is_unique, i.is_primary_key, i.is_unique_constraint
ORDER BY schema_name, table_name, index_name;

SELECT fk.name AS foreign_key_name,
       OBJECT_SCHEMA_NAME(fk.parent_object_id) + '.' + OBJECT_NAME(fk.parent_object_id) AS child_table,
       OBJECT_SCHEMA_NAME(fk.referenced_object_id) + '.' + OBJECT_NAME(fk.referenced_object_id) AS parent_table
FROM sys.foreign_keys AS fk
WHERE fk.parent_object_id IN
(
    SELECT object_id FROM sys.tables
    WHERE name IN
    (
        'loan_accounts', 'fa_bank_accounts', 'receipts',
        'receipt_add_less', 'receipt_audit_entries',
        'receipt_bank_transfer_details', 'receipt_cash_denominations',
        'receipt_cheque_details', 'receipt_lines', 'challan_rule_sets',
        'challan_rule_set_audit_entries', 'challan_rule_set_idempotencies',
        'challan_rule_set_drawee_bank_rows', 'challans',
        'challan_audit_entries', 'challan_generation_idempotencies',
        'challan_receipts', 'challan_routing_snapshots'
    )
)
ORDER BY child_table, foreign_key_name;

SELECT cc.name AS check_constraint_name,
       OBJECT_NAME(cc.parent_object_id) AS table_name,
       cc.definition
FROM sys.check_constraints AS cc
WHERE cc.parent_object_id IN
(
    SELECT object_id FROM sys.tables
    WHERE name IN
    (
        'loan_accounts', 'fa_bank_accounts', 'receipts',
        'receipt_add_less', 'receipt_audit_entries',
        'receipt_bank_transfer_details', 'receipt_cash_denominations',
        'receipt_cheque_details', 'receipt_lines', 'challan_rule_sets',
        'challan_rule_set_audit_entries', 'challan_rule_set_idempotencies',
        'challan_rule_set_drawee_bank_rows', 'challans',
        'challan_audit_entries', 'challan_generation_idempotencies',
        'challan_receipts', 'challan_routing_snapshots'
    )
)
ORDER BY table_name, check_constraint_name;
'@
```

- [ ] 8.3 RUN this read-only count and scope verification query:

```powershell
sqlcmd -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -Q @'
SET NOCOUNT ON;

SELECT 'Customers' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Customers
UNION ALL SELECT 'app_roles', COUNT_BIG(*) FROM dbo.app_roles
UNION ALL SELECT 'user_account_roles', COUNT_BIG(*) FROM dbo.user_account_roles
UNION ALL SELECT 'fa_bank_accounts', COUNT_BIG(*) FROM dbo.fa_bank_accounts
UNION ALL SELECT 'loan_accounts', COUNT_BIG(*) FROM dbo.loan_accounts
UNION ALL SELECT 'receipts', COUNT_BIG(*) FROM dbo.receipts
UNION ALL SELECT 'receipt_add_less', COUNT_BIG(*) FROM dbo.receipt_add_less
UNION ALL SELECT 'receipt_audit_entries', COUNT_BIG(*) FROM dbo.receipt_audit_entries
UNION ALL SELECT 'receipt_bank_transfer_details', COUNT_BIG(*) FROM dbo.receipt_bank_transfer_details
UNION ALL SELECT 'receipt_cash_denominations', COUNT_BIG(*) FROM dbo.receipt_cash_denominations
UNION ALL SELECT 'receipt_cheque_details', COUNT_BIG(*) FROM dbo.receipt_cheque_details
UNION ALL SELECT 'receipt_lines', COUNT_BIG(*) FROM dbo.receipt_lines
UNION ALL SELECT 'challan_rule_sets', COUNT_BIG(*) FROM dbo.challan_rule_sets
UNION ALL SELECT 'challan_rule_set_audit_entries', COUNT_BIG(*) FROM dbo.challan_rule_set_audit_entries
UNION ALL SELECT 'challan_rule_set_idempotencies', COUNT_BIG(*) FROM dbo.challan_rule_set_idempotencies
UNION ALL SELECT 'challan_rule_set_drawee_bank_rows', COUNT_BIG(*) FROM dbo.challan_rule_set_drawee_bank_rows
UNION ALL SELECT 'challans', COUNT_BIG(*) FROM dbo.challans
UNION ALL SELECT 'challan_audit_entries', COUNT_BIG(*) FROM dbo.challan_audit_entries
UNION ALL SELECT 'challan_generation_idempotencies', COUNT_BIG(*) FROM dbo.challan_generation_idempotencies
UNION ALL SELECT 'challan_receipts', COUNT_BIG(*) FROM dbo.challan_receipts
UNION ALL SELECT 'challan_routing_snapshots', COUNT_BIG(*) FROM dbo.challan_routing_snapshots;

SELECT fk.name AS forbidden_fk,
       OBJECT_NAME(fk.parent_object_id) AS child_table,
       OBJECT_NAME(fk.referenced_object_id) AS parent_table
FROM sys.foreign_keys AS fk
WHERE (OBJECT_NAME(fk.parent_object_id) = 'receipts' AND fk.name LIKE '%Challan%')
   OR (OBJECT_NAME(fk.parent_object_id) = 'challan_receipts' AND fk.name LIKE '%Receipt%')
   OR OBJECT_NAME(fk.parent_object_id) = 'fa_bank_accounts'
   OR (OBJECT_NAME(fk.parent_object_id) = 'loan_accounts'
       AND OBJECT_NAME(fk.referenced_object_id) NOT IN ('receipts', 'Customers'));
'@
```

Expected result: all pre-existing baseline counts are unchanged; `fa_bank_accounts` and every new receipt/challan/loan table have zero rows; the forbidden-FK query returns no rows.

## Task 9 — Record completion and stop

- [ ] 9.1 Record in the final repair report:

```text
- every command run and its result
- every migration body/designer/snapshot file changed
- migration names applied, in order
- SQL safety checks and their results
- live history, table, column, key, index, constraint, and FK evidence
- pre- and post-application row counts
- confirmation that no deferred migration or deferred table was applied
- confirmation that no deployment script was created
- remaining work for the later standalone deployment-script run
- confirmation that no process remains running
```

- [ ] 9.2 Do not stage, commit, push, or start a follow-up deployment-script task. If any verification failed, report the blocker and stop rather than guessing.
