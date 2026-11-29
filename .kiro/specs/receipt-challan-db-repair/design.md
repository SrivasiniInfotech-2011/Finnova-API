# Design Document: Receipt/Challan Database Repair

## Overview

The repair is a controlled EF Core migration-chain reconciliation and deployment operation for the backend repository. It does not add application behavior. It makes the checked-in migration bodies, historical designers, current snapshot, and `FinnovaDbContext` agree, then applies only the non-destructive range required to create the receipt/challan schema.

The design deliberately keeps the four confirmed scope decisions:

1. `Receipt.ChallanId` and `ChallanReceipt.ReceiptId` are scalar values without cross-FKs.
2. `fa_bank_accounts` is an empty, unseeded standalone table with no FK.
3. Loan-account origination references remain scalar/indexed values without FKs to absent parent tables.
4. Receipt authorization and appropriation tables belong to a deferred migration and are not deployed here.

The explicit target is SQL Server `DESKTOP-NA7T2EQ`, database `Finnova`. The live migration head must be rechecked immediately before execution. The intended safe head is `20261126164326_AddChallanFeatureSchema`; the local deferred migration `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation` must remain unapplied.

## Scope boundary

### Included

- Re-inspection of the working tree, EF model, migration history, and live schema.
- Reconciliation of migration bodies, historical designers, and the model snapshot.
- Exact-range SQL generation and static safety inspection.
- Baseline and post-application row-count comparison.
- Non-destructive application through the safe migration head.
- Post-application verification of history, objects, relationships, and data preservation.

### Excluded

- Frontend files.
- Test source files and unrelated source refactors.
- Receipt authorization and appropriation migrations.
- Business-row seeding, including F&A bank rows.
- A standalone deployment script. That is a separate later deliverable.
- Any destructive recovery such as drop, reset, recreate, rollback, truncate, delete, or data update.

## What is reused vs what is new

| Area | Reused | New or repaired |
| --- | --- | --- |
| Database | Existing `Finnova` database, `Customers`, application roles, user-role tables, and all existing business data | Missing safe-range receipt/challan/loan objects, only where absent |
| EF model | Existing `FinnovaDbContext` registrations and configuration classes | Corrected historical designers and any required current snapshot regeneration |
| Migration bodies | Existing migration names and intended `Up`/`Down` ownership | Targeted body corrections only if current body ownership or dependency order is inconsistent |
| EF history | EF-managed `__EFMigrationsHistory` | Four normal EF history rows written by migration execution |
| Runtime tooling | Existing .NET solution and EF Core CLI | No new deployment utility in this run |
| Localization | Existing India-only, English-only model | No new language or RTL artifacts |

## Migration ownership and dependency model

The safe chain is:

```text
20261122160000_AddCustomerOnboarding
  -> 20261123171512_AddReceiptProcessing
  -> 20261126144343_AddChallanRuleSetDepositBankMapping
  -> 20261126144421_AddChallanProcessingPayInSlip
  -> 20261126164326_AddChallanFeatureSchema
```

The deferred branch is not part of the deployment:

```text
20261126183347_AddDeferredReceiptAuthorizationAndAppropriation  [deferred]
```

### Safe-range ownership

| Migration | Owned objects | Dependency reason |
| --- | --- | --- |
| `20261123171512_AddReceiptProcessing` | `loan_accounts`, `fa_bank_accounts`, `receipts`, `receipt_add_less`, `receipt_audit_entries`, `receipt_bank_transfer_details`, `receipt_cash_denominations`, `receipt_cheque_details`, `receipt_lines` | `loan_accounts` and existing `Customers` must exist before receipt FKs. `fa_bank_accounts` is standalone. Receipt child tables depend on `receipts`. |
| `20261126144343_AddChallanRuleSetDepositBankMapping` | `challan_rule_sets`, `challan_rule_set_audit_entries`, `challan_rule_set_idempotencies`, `challan_rule_set_drawee_bank_rows` | Drawee rows depend on rule sets. |
| `20261126144421_AddChallanProcessingPayInSlip` | `challans`, `challan_audit_entries`, `challan_generation_idempotencies`, `challan_receipts`, `challan_routing_snapshots` | Receipts depend on challans; routing snapshots depend on challan receipts. |
| `20261126164326_AddChallanFeatureSchema` | Six nullable columns on the already-created challan/rule objects | Column additions must follow the table-creation migrations. |

The exact table names must be read from the current migration bodies before execution. The list above is the expected ownership contract, not permission to ignore a current-file discrepancy.

## Requirements-coverage map

| Requirement | Design response |
| --- | --- |
| R1 Reinspect | Task 1 captures current checkout, live history, schema, and counts before edits. |
| R2 Preserve scope | Tasks are limited to migration metadata and the approved target database; no staging, commit, frontend, test, or deployment-script step exists. |
| R3 Reconcile metadata | Tasks 2–4 compare each migration body with its designer and regenerate equivalent EF metadata without removing current mappings. |
| R4 Resolve prerequisites | Task 5 verifies `Customers`, ordering, scalar references, and empty standalone `fa_bank_accounts`. |
| R5 Inspect SQL | Task 6 generates exact-range SQL and checks object counts, forbidden operations, ownership, FKs, and dependency order. |
| R6 Apply safe range | Task 7 applies only through `20261126164326_AddChallanFeatureSchema` using EF. |
| R7 Verify | Task 8 checks history, schema objects, relationships, deferred absence, and counts. |
| R8 Report | Task 9 records commands, results, changed files, applied migrations, evidence, and remaining deployment-script work. |

## Data and schema contracts

### Existing prerequisites

- `dbo.__EFMigrationsHistory` ends at the verified Customer Onboarding migration before deployment.
- `dbo.Customers` exists from `20261122160000_AddCustomerOnboarding` and has the columns/indexes required by the current receipt model.
- `dbo.app_roles` and `dbo.user_account_roles` already exist and are not recreated by this repair.

### Receipt and loan contract

- `receipts.CustomerId` has the intended FK to `dbo.Customers.Id`.
- `receipts.ChallanId` is a scalar column with no FK.
- Receipt children have FKs to `receipts` as defined by the current configuration.
- Receipt line and add/less loan references point to `loan_accounts` only where the current model explicitly owns those FKs.
- Loan-account origination references remain scalar/indexed values without FKs to absent application/customer/LOB/branch parent tables.
- `fa_bank_accounts` has the current model schema, is empty after deployment, and has no FKs.

### Challan contract

- `challan_receipts.ChallanId` has its intended FK to `challans`.
- `challan_receipts.ReceiptId` remains scalar/no-FK.
- `challan_routing_snapshots.ChallanReceiptId` has its intended FK to `challan_receipts` (the implementation must use the exact current table spelling from the files; this document avoids changing names by assumption).
- Rule-set drawee rows point to `challan_rule_sets` as configured.
- No authorization, appropriation, or receipt-family tables from the deferred feature are created.

### History contract

After successful application, `dbo.__EFMigrationsHistory` contains the four safe migration IDs in order and does not contain `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation`.

## Metadata reconciliation approach

1. Read the current model and every affected migration body/designer pair.
2. Compare `Up` operations against the designer's post-migration model. A designer must not contain later-owned entities merely because the latest snapshot contains them.
3. Reconcile the historical model states in dependency order: application roles, customer onboarding, receipt/loan, rule-set mapping, challan processing, challan feature columns, then deferred authorization/appropriation.
4. Keep `FinnovaDbContext` and all active configurations intact. The current snapshot represents the complete local model, including deferred entities, when those entities remain registered.
5. Produce EF-equivalent generated metadata rather than hand-removing model mappings. Inspect table names, string conversions, lengths, indexes, constraints, and FKs after generation.
6. If a historical state cannot be reconstructed from the checked-in bodies and current model without guessing, stop before database application and report the exact ambiguity.

Because EF migration designer files are generated artifacts and can be large, the tasks use the repository's EF generation process to replace complete files. The operator must inspect the complete generated files and must not apply a partial textual patch that leaves stale metadata elsewhere.

## SQL safety contract

The exact-range SQL is safe to apply only if all of these checks pass:

- It contains the four intended migration-history inserts and no manual history manipulation.
- It contains the expected 18 table creations and six nullable column additions, with no duplicates.
- It creates parent tables before dependent FKs.
- It contains no `DROP TABLE`, `DROP INDEX`, `DROP COLUMN`, `DELETE`, `UPDATE`, `TRUNCATE`, table recreation, or unrelated data operation in forward SQL.
- It contains no deferred authorization/appropriation table, no receipt/challan cross-FK, no `fa_bank_accounts` FK, and no loan-account origination FK.
- It contains expected PKs, indexes, check constraints, and FKs once each.
- Its target and source migration IDs are the verified live head and safe head.

`Down` methods may contain rollback drops as normal EF metadata. They are not part of the forward safety decision and must never be invoked by this repair.

## Interfaces and commands

### EF tooling interface

The operator uses the existing solution and EF tooling with:

```powershell
dotnet ef migrations script <verified-live-head> 20261126164326_AddChallanFeatureSchema --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
```

The exact syntax must follow the installed EF CLI version and existing repository conventions. The command must target the approved connection when the startup project resolves it. Generated output is inspection evidence, not the later standalone deployment script.

### Application interface

```powershell
dotnet ef database update 20261126164326_AddChallanFeatureSchema --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
```

Before this command, the operator must set or pass the approved `DESKTOP-NA7T2EQ/Finnova` connection through the repository's existing configuration mechanism and verify it. The command must not target the deferred migration.

### SQL verification interface

Verification uses read-only SQL against `sys.tables`, `sys.columns`, `sys.indexes`, `sys.index_columns`, `sys.key_constraints`, `sys.foreign_keys`, `sys.foreign_key_columns`, `sys.check_constraints`, and `dbo.__EFMigrationsHistory`, plus `COUNT_BIG(*)` for baseline/post counts. No verification query writes data.

## Error handling and stop conditions

- **Wrong target:** stop before edits or application.
- **Missing `Customers`:** stop unless the owning Customer Onboarding migration is applied and the schema matches.
- **Metadata mismatch:** regenerate/reconcile; do not remove mappings or apply SQL.
- **Unsafe SQL:** do not apply; record the offending statement and repair the source metadata.
- **EF failure:** do not blindly retry. Capture the exception, transaction state, history, and object state. Continue only after a fresh review proves the next action is safe.
- **Baseline mismatch:** stop and report which table changed.
- **Deferred objects detected:** stop and report the migration or statement that introduced them.
- **Unexpected existing object:** stop unless it is explained by applied history and exact schema equivalence.

## Security and data protection

- Use integrated security and the pre-approved target only. Do not put credentials in source files, logs, generated scripts, or this spec.
- Do not print sensitive connection strings or business row contents. Row counts and schema metadata are sufficient.
- Use read-only SQL for inspection and parameterized/EF-generated SQL for application.
- Preserve transaction behavior supplied by EF. Do not bypass migration history or manually mark migrations applied.
- Do not expose customer, account, instrument, or contact values in the repair report.

## Design decisions and tradeoffs

| Decision | Alternative | Reason |
| --- | --- | --- |
| Repair metadata before applying | Apply structurally safe SQL immediately | A correct database with unreliable historical model metadata would make future migrations unsafe. |
| Keep current `DbContext` mappings | Remove deferred mappings to make the safe designer easier | Removing mappings would change application behavior and hide the ownership problem. |
| Use an explicit safe migration target | Unrestricted `database update` | The unrestricted command could apply the deferred authorization/appropriation migration. |
| Use an empty `fa_bank_accounts` table | Seed a sample bank row | The repair must not fabricate business data; ownership is deferred to the bank master feature. |
| Keep scalar cross-references | Add speculative FKs | Parent ownership is not confirmed, and speculative constraints would block valid deployment. |
| Verify counts before and after | Rely only on a successful transaction | Successful DDL does not prove unrelated data was preserved. |
| Do not generate the deployment script now | Treat inspected SQL as the deployment artifact | The user explicitly requested a separate deployment script later. |

## Implementation-ordered task list

1. Reinspect the current checkout, review gate, live migration history, live schema, and baseline counts.
2. Reconcile `AddReceiptProcessing` body/designer and the current model snapshot without removing mappings.
3. Reconcile historical application-role, customer-onboarding, rule-set, and processing designers so ownership is ordered and later entities are absent.
4. Inspect all four safe-range bodies, the deferred body, `FinnovaDbContext`, and configurations for exact ownership and confirmed scope decisions.
5. Verify direct prerequisites and record the final pre-deployment counts.
6. Generate and statically inspect exact-range forward SQL.
7. Apply only through `20261126164326_AddChallanFeatureSchema` to `DESKTOP-NA7T2EQ/Finnova`.
8. Verify migration history, all 18 tables, six columns, keys/indexes/constraints/FKs, deferred absence, and data counts.
9. Record the final command log and remaining work for the later deployment script. Do not stage or commit.
