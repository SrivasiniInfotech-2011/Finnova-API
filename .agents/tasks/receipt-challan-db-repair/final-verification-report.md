# Receipt/challan and Customer Onboarding final verification report

## Status and provenance warning

A separate rerunnable deployment script was created at:

```text
.agents/tasks/receipt-challan-db-repair/deploy-safe-receipt-challan-range.ps1
```

The script was not executed. No migration, `sqlcmd`, `dotnet ef database update`, build, test, or database command was run in this final step. No database object, row, migration-history row, migration file, frontend file, specification file, or test file was changed by this step.

The prior review remains `CHANGES_REQUESTED` because the successful historical EF application output for the four safe migrations is unavailable. The user explicitly accepted proceeding with the deployment script while recording this provenance gap. The existing live-schema and history evidence is preserved; this report does not claim to recreate that missing output.

## Target and script behavior

The script is restricted to Windows Integrated Security against:

```text
Server:   DESKTOP-NA7T2EQ
Database: Finnova
```

It refuses other target values, requires `-ConfirmApply`, and requires the operator to confirm a current backup with `-BackupConfirmed`. It is rerunnable in either of these states:

- Baseline: `20261122160000_AddCustomerOnboarding` is the current head, all four safe-range migrations are absent, and all 18 target tables are absent.
- Complete: `20261126164326_AddChallanFeatureSchema` is the current head, all four safe-range migrations and all 18 target tables exist, and the deferred migration remains absent. The script performs no EF update in this state.

Any partial history/schema state, unexpected migration after the baseline, missing prerequisite, target mismatch, row-count change, unexpected key/index/FK, or deferred object causes refusal.

The explicit safe migration allowlist is:

```text
20261123171512_AddReceiptProcessing
20261126144343_AddChallanRuleSetDepositBankMapping
20261126144421_AddChallanProcessingPayInSlip
20261126164326_AddChallanFeatureSchema
```

The required existing history is:

```text
20261122141520_SeedTamilNaduReferenceLocations
20261122150000_AddApplicationRoles
20261122160000_AddCustomerOnboarding
```

The script explicitly excludes and refuses:

```text
20261126183347_AddDeferredReceiptAuthorizationAndAppropriation
```

## Existing migration and live-state evidence

The migration files already changed before this final step were:

```text
Finnova.Repository/Migrations/20261122150000_AddApplicationRoles.cs
Finnova.Repository/Migrations/20261122150000_AddApplicationRoles.Designer.cs
Finnova.Repository/Migrations/20261122160000_AddCustomerOnboarding.cs
Finnova.Repository/Migrations/20261122160000_AddCustomerOnboarding.Designer.cs
Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs
Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.Designer.cs
Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs
Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.Designer.cs
Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.cs
Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.Designer.cs
Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.cs
Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.Designer.cs
Finnova.Repository/Migrations/20261126183347_AddDeferredReceiptAuthorizationAndAppropriation.cs
Finnova.Repository/Migrations/20261126183347_AddDeferredReceiptAuthorizationAndAppropriation.Designer.cs
Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs
```

This step did not edit those files.

The recorded live evidence identifies the applied history through:

```text
20261122141520_SeedTamilNaduReferenceLocations
20261122150000_AddApplicationRoles
20261122160000_AddCustomerOnboarding
20261123171512_AddReceiptProcessing
20261126144343_AddChallanRuleSetDepositBankMapping
20261126144421_AddChallanProcessingPayInSlip
20261126164326_AddChallanFeatureSchema
```

The deferred migration was recorded absent from `dbo.__EFMigrationsHistory`. The recorded target identity was `DESKTOP-NA7T2EQ` / `Finnova`.

## SQL safety and execution controls

When run from the baseline, the script first generates the exact EF SQL range from `20261122160000_AddCustomerOnboarding` through `20261126164326_AddChallanFeatureSchema`. Before applying it, the script refuses SQL containing:

```text
DROP TABLE, DROP INDEX, DROP COLUMN, DROP DATABASE,
TRUNCATE TABLE, DELETE FROM, UPDATE [
```

It also requires exactly one `CREATE TABLE` for each of the 18 target tables and rejects deferred authorization/appropriation tokens. The application command is:

```text
dotnet ef database update 20261126164326_AddChallanFeatureSchema \
  --project Finnova.Repository/Finnova.Repository.csproj \
  --startup-project Finnova.AccountsService/Finnova.AccountsService.csproj \
  --connection "Data Source=DESKTOP-NA7T2EQ;Initial Catalog=Finnova;Integrated Security=True;Persist Security Info=False;TrustServerCertificate=True;" \
  --no-build
```

EF migration transactions are relied on for the migration currently executing. If EF fails, the script does not issue a destructive rollback or alter migration history. The operator must inspect the resulting history/schema state before any retry. A partial state is refused by the next preflight. A current SQL Server backup and a maintenance window are required before using `-BackupConfirmed`.

## Schema checks in the script

The script checks all expected columns for these 18 tables:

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
challan_rule_sets
challan_rule_set_audit_entries
challan_rule_set_idempotencies
challan_rule_set_drawee_bank_rows
challans
challan_audit_entries
challan_generation_idempotencies
challan_receipts
challan_routing_snapshots
```

It checks the expected primary keys, 34 non-primary-key indexes, the `CK_receipts_doc_amount` check constraint, and exactly these 11 foreign keys:

```text
receipts.CustomerId -> Customers.Id
receipt_add_less.ReceiptId -> receipts.Id
receipt_add_less.LoanAccountId -> loan_accounts.Id
receipt_bank_transfer_details.ReceiptId -> receipts.Id
receipt_cash_denominations.ReceiptId -> receipts.Id
receipt_cheque_details.ReceiptId -> receipts.Id
receipt_lines.ReceiptId -> receipts.Id
receipt_lines.LoanAccountId -> loan_accounts.Id
challan_rule_set_drawee_bank_rows.ChallanRuleSetId -> challan_rule_sets.Id
challan_receipts.ChallanId -> challans.Id
challan_routing_snapshots.ChallanReceiptId -> challan_receipts.Id
```

The four confirmed scope decisions remain encoded and checked:

1. `receipts.ChallanId` and `challan_receipts.ReceiptId` remain scalar columns with no cross-FK.
2. `fa_bank_accounts` is empty and has no FK.
3. Loan-account origination references remain scalar columns with no FK to absent parent tables.
4. Receipt authorization and appropriation remain deferred, including the excluded migration and its tables.

## Data-preservation evidence

The recorded baseline had 64 tables. The recorded non-zero baseline counts were:

```text
app_roles 6
assets 1
class_codes 3
lines_of_business 3
locations 21
lookup_values 6
make_codes 3
model_codes 2
organizations 2
programs 9
type_codes 3
user_access_assignments 12
user_accounts 6
user_branch_associations 2
user_group_members 1
user_groups 1
```

`Customers` and `user_account_roles` were recorded with zero rows. All receipt/challan/loan-account target tables were recorded with zero rows. The prior bounded check recorded no row-count changes. The new script captures all existing dbo table counts before the EF command, requires every pre-existing count to match afterward, and requires every new target table to remain empty.

## Commands and results for this final step

Read-only inspection performed:

```text
Get-ChildItem .agents/tasks/receipt-challan-db-repair
```

Result: the repair task directory existed and contained the prior deployment report and review artifacts.

The following were inspected read-only:

```text
.agents/tasks/receipt-challan-db-repair/review.json
.agents/tasks/receipt-challan-db-repair/review.md
.agents/tasks/receipt-challan-db-repair/deployment-report.md
.agents/tasks/migration-reconcile/deployment-report.md
Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs
Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs
Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.cs
Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.cs
```

No database command or migration command was run. No process was started by this step.

PowerShell parser validation was run against the new script without invoking it:

```text
[System.Management.Automation.Language.Parser]::ParseFile(...deploy-safe-receipt-challan-range.ps1...)
```

Result: `PowerShell parse passed`.

The final working-tree inspection still showed broad pre-existing unrelated changes. They were not staged, committed, reset, cleaned, or modified by this step. No deployment script existed before this step; the only new repair artifact created now is the separate script and this report.

## Remaining work

A later execution may run the new script only after reviewing its generated SQL, taking a current backup, confirming the target, and using both `-ConfirmApply` and `-BackupConfirmed`. The missing historical successful-EF-application output remains a provenance warning and cannot be reconstructed by this step. The later deployment-script run should retain its console output and postflight results with the repair evidence. The deferred authorization/appropriation migration requires a separate owning-feature decision and must not be included in this safe-range deployment.
