# Receipt/challan and Customer Onboarding repair verification

## Scope and target

Verified target: `DESKTOP-NA7T2EQ` / `Finnova` using Windows Integrated Security. No deployment script was created. No source, frontend, specification, or test files were modified by this verification pass. No files were staged or committed.

The checkout was already at the safe migration head before this pass. The bounded EF update therefore performed no schema changes and reported that the database was already current.

## Migration metadata review

Commands:

```text
dotnet ef migrations list --project Finnova.Repository --startup-project Finnova.AccountsService --no-build
dotnet ef migrations has-pending-model-changes --project Finnova.Repository --startup-project Finnova.AccountsService --no-build
```

Both commands exited 0. The migration list showed the four safe migrations applied and only `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation` pending. The model-change check reported no changes since the latest snapshot.

The current safe migration designers contain receipt/challan/loan-account metadata without deferred authorization or appropriation entities. The deferred entities remain in the latest model snapshot because they are part of the current local model and their migration remains pending. The current receipt designer contains the configured string enum conversions, bounded string lengths, receipt indexes, customer FK, and receipt-child/loan-account relationships. The DbContext mappings were retained.

Migration files already changed in the working tree before this pass:

- `Finnova.Repository/Migrations/20261122150000_AddApplicationRoles.cs`
- `Finnova.Repository/Migrations/20261122150000_AddApplicationRoles.Designer.cs`
- `Finnova.Repository/Migrations/20261122160000_AddCustomerOnboarding.cs`
- `Finnova.Repository/Migrations/20261122160000_AddCustomerOnboarding.Designer.cs`
- `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs`
- `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.Designer.cs`
- `Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs`
- `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs`
- `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.Designer.cs`
- `Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.cs`
- `Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.Designer.cs`
- `Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.cs`
- `Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.Designer.cs`
- `Finnova.Repository/Migrations/20261126183347_AddDeferredReceiptAuthorizationAndAppropriation.cs`
- `Finnova.Repository/Migrations/20261126183347_AddDeferredReceiptAuthorizationAndAppropriation.Designer.cs`

This pass did not edit those files.

## Current safe-range SQL inspection

Command:

```text
dotnet ef migrations script 20261122160000_AddCustomerOnboarding 20261126164326_AddChallanFeatureSchema --project Finnova.Repository --startup-project Finnova.AccountsService --no-build --no-transactions
```

The generated current-range SQL was scanned in memory:

- 18 `CREATE TABLE` operations, in dependency order:
  `loan_accounts`, `fa_bank_accounts`, `receipts`, `receipt_add_less`, `receipt_audit_entries`, `receipt_bank_transfer_details`, `receipt_cash_denominations`, `receipt_cheque_details`, `receipt_lines`, `challan_rule_sets`, `challan_rule_set_audit_entries`, `challan_rule_set_idempotencies`, `challan_rule_set_drawee_bank_rows`, `challans`, `challan_audit_entries`, `challan_generation_idempotencies`, `challan_receipts`, `challan_routing_snapshots`.
- Six `ALTER TABLE ... ADD` operations: two nullable `challans` JVE claim columns and four nullable routing snapshot bank-detail columns.
- Four migration-history inserts.
- 34 non-primary-key index creations.
- 30 constraint definitions: 18 primary keys, one receipt amount check, and 11 foreign keys.
- No duplicate table names, index names, or constraint names.
- No `DROP TABLE`, `DROP INDEX`, `DROP COLUMN`, `DELETE FROM`, `TRUNCATE TABLE`, or `UPDATE` in the forward SQL.
- No deferred authorization/appropriation table tokens.
- Foreign keys in the SQL are limited to the approved customer, receipt-child, loan-account child, challan/routing, and rule-set drawee relationships. No receipt/challan cross-FKs, `fa_bank_accounts` FK, or loan-account origination FKs were generated.

## Baseline and live schema evidence

The live identity query returned `DESKTOP-NA7T2EQ` and `Finnova`. The live history contained 29 rows and ended with:

```text
20261122141520_SeedTamilNaduReferenceLocations
20261122150000_AddApplicationRoles
20261122160000_AddCustomerOnboarding
20261123171512_AddReceiptProcessing
20261126144343_AddChallanRuleSetDepositBankMapping
20261126144421_AddChallanProcessingPayInSlip
20261126164326_AddChallanFeatureSchema
```

`20261126183347_AddDeferredReceiptAuthorizationAndAppropriation` was absent.

All 18 target tables existed exactly once and each had zero rows at baseline. Existing nonzero baseline rows were preserved as follows:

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

`Customers` and `user_account_roles` existed with zero rows. The other existing tables were zero or unchanged.

Live schema verification found the expected columns and keys for all 18 tables, the receipt amount check constraint, and the expected 34 non-PK indexes plus primary keys. The live FK list contained exactly these 11 relationships:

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

The explicit forbidden-FK query returned no rows for `fa_bank_accounts`, loan-account origination references, `receipts.ChallanId`, or `challan_receipts.ReceiptId`. The deferred authorization/appropriation tables were absent.

## Bounded EF application and preservation check

Command:

```text
dotnet ef database update 20261126164326_AddChallanFeatureSchema --project Finnova.Repository --startup-project Finnova.AccountsService --connection "Data Source=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;Persist Security Info=False;TrustServerCertificate=True;" --no-build
```

Exit code was 0. EF acquired and released its migration application lock and reported: `No migrations were applied. The database is already up to date.` The deferred migration was not considered by this bounded command.

The command captured counts for all 64 existing tables immediately before and after the bounded update. Both snapshots contained 64 tables and `ROW_COUNT_CHANGES=NONE`. The post-update history and schema checks matched the baseline. No business rows were inserted into any newly created receipt/challan/loan-account table.

A process check returned `NO_REPAIR_PROCESSES_RUNNING`.

## Final evidence pass

Commands run after the review finding, without changing the database or rerunning migrations:

```text
git status --short --branch
sqlcmd -S DESKTOP-NA7T2EQ -d Finnova -E -Q "SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId; ..."
dotnet ef migrations list --project Finnova.Repository --startup-project Finnova.AccountsService --no-build
dotnet build Finnova.Backend.slnx --no-restore
dotnet test Finnova.Tests\\Finnova.Tests.csproj --no-build --logger "console;verbosity=minimal"
```

The live history still contains the four safe migration IDs, in order:

- `20261123171512_AddReceiptProcessing`
- `20261126144343_AddChallanRuleSetDepositBankMapping`
- `20261126144421_AddChallanProcessingPayInSlip`
- `20261126164326_AddChallanFeatureSchema`

`20261126183347_AddDeferredReceiptAuthorizationAndAppropriation` remains pending and absent from `dbo.__EFMigrationsHistory`. The live count query returned 64 tables, with zero rows in all receipt/challan/loan-account tables and the previously recorded non-zero baseline counts unchanged. No migration or database update command was run in this final evidence pass.

`dotnet build Finnova.Backend.slnx --no-restore` succeeded in 13.8 seconds. The full backend test command completed with 778 tests: 768 passed and 10 failed. All ten failures are pre-existing SQL sample/demand tests that require the unset `FINNOVA_SAMPLE_SQL_CONNECTION` environment variable; no receipt/challan repair test failed. The test run used in-memory providers for the passing tests and did not modify the target database. Because the required SQL sample connection was not configured, the full suite is recorded as failed rather than represented as green.

No deployment script was created, consistent with the user's instruction to defer it to a later run.
