# Requirements Document: Receipt/Challan Database Repair

## Introduction

This specification defines a controlled, non-destructive repair of the receipt/challan and Customer Onboarding EF Core migration chain in the Finnova backend checkout. The repair covers migration metadata, migration ownership, dependency ordering, exact SQL inspection, and application of the safe migration range to SQL Server `DESKTOP-NA7T2EQ`, database `Finnova`.

The scope is explicitly backend-only. The user requested direct work in `e:\Finnova\Finnova-API`, prohibited frontend/spec/test-file changes for the implementation run, and deferred creation of a separate deployment script until a later run. This document is the implementation plan required by the workspace workflow; it does not itself apply migrations or alter the database.

The safe deployment range ends at `20261126164326_AddChallanFeatureSchema`. The migration `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation` remains unapplied and out of scope. All existing data must remain intact. No migration-history rows may be inserted manually.

## Dependencies and Assumptions

- **Assumption A1 — Target:** The only permitted database target is SQL Server `DESKTOP-NA7T2EQ`, database `Finnova`, using the existing approved connection mechanism. No other server or database may be contacted.
- **Assumption A2 — Baseline:** Before application, the operator must re-read the checkout and live schema/history. Prior reports are evidence only. Baseline counts must be captured immediately before deployment.
- **Assumption A3 — Current head:** The verified live migration head is `20261122160000_AddCustomerOnboarding`. The repair must not assume this remains true without checking.
- **Assumption A4 — Parent schema:** `dbo.Customers` is owned by `20261122160000_AddCustomerOnboarding`; receipt creation may retain `Receipt.CustomerId -> dbo.Customers.Id` only after that parent is verified.
- **Assumption A5 — Confirmed scope decisions:** Receipt/challan cross-FKs remain absent; `dbo.fa_bank_accounts` is empty, unseeded, and has no FK; loan-account origination references remain scalar/indexed and have no FK to absent parent tables; receipt authorization/appropriation remains deferred.
- **Assumption A6 — Safe ownership:** The safe range owns exactly 18 requested tables and six nullable challan feature columns, in dependency order:
  - `20261123171512_AddReceiptProcessing`: nine tables, including `loan_accounts` before receipt FKs.
  - `20261126144343_AddChallanRuleSetDepositBankMapping`: four rule-set tables.
  - `20261126144421_AddChallanProcessingPayInSlip`: five challan/processing tables.
  - `20261126164326_AddChallanFeatureSchema`: six nullable columns only.
- **Assumption A7 — Deferred migration:** `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation` must not be applied, and its tables must not appear in the safe SQL or safe post-deployment schema.
- **Assumption A8 — Working tree:** Existing unrelated modifications, untracked files, and ignored build output belong to the operator and must be preserved. No reset, clean, staging, commit, worktree, or unrelated refactor is permitted.
- **Assumption A9 — Deployment script:** The later standalone deployment script is deliberately excluded from this repair. No deployment script file is to be created.
- **Assumption A10 — Localization:** Finnova remains India-only and English-only. This database repair adds no bilingual columns, Arabic/non-English values, RTL behavior, or localization scaffolding.
- **Dependency:** The EF model is the current `FinnovaDbContext` plus its existing configurations. Receipt/challan mappings must not be removed merely to make historical metadata checks pass.
- **Dependency:** EF tooling, the backend solution, and an approved integrated-security connection to the target database are available to the operator.

## Glossary

- **Safe range:** The four migrations from `20261123171512_AddReceiptProcessing` through `20261126164326_AddChallanFeatureSchema`, inclusive.
- **Deferred migration:** `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation`, which owns receipt authorization and appropriation tables and must remain unapplied.
- **Historical designer:** The `.Designer.cs` model metadata file associated with one migration.
- **Current snapshot:** `Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs`, representing the complete current local model, including deferred entities when those mappings remain in `FinnovaDbContext`.
- **Ownership:** The migration in whose `Up` method a table, column, key, index, check constraint, or FK is first created.
- **Scalar/no-FK reference:** A stored identifier or code that is not enforced by a database FK because its parent schema is outside this deployment scope.
- **Non-destructive:** A forward operation that does not drop, delete, truncate, update, recreate, or overwrite existing business data.
- **Baseline count:** A row count captured immediately before application for existing tables and for any already-present prerequisite objects.
- **Expected object:** A table, column, key, index, check constraint, FK, or migration-history row explicitly listed in this document and the design.

## Requirements

### Requirement 1: Reinspect the checkout and target before action

**User Story:** As a database operator, I want the current files and live database checked again, so that the repair responds to the actual state rather than stale audit output.

1. **[Ubiquitous]** The operator SHALL inspect the working-tree status, migration files, `FinnovaDbContext`, relevant EF configurations, current model snapshot, and all pending migration identifiers before changing any file or database object.
2. **[Event-driven]** WHEN the review gate `.agents/tasks/receipt-challan-db-repair/review.json` exists, THE operator SHALL read its `reviewDoc` and SHALL address every finding that applies to the current checkout.
3. **[Event-driven]** WHEN the live connection is opened, THE operator SHALL verify the server name, database name, migration history, object existence, current columns, keys, indexes, FKs, and baseline row counts.
4. **[Unwanted-event]** IF the live target differs from `DESKTOP-NA7T2EQ/Finnova`, THEN THE operator SHALL stop before applying or modifying anything.
5. **[Unwanted-event]** IF a required prerequisite or schema owner is ambiguous, THEN the operator SHALL stop before that portion and report the exact object, files, commands, and database state.

### Requirement 2: Preserve unrelated work and scope

1. **[Ubiquitous]** The repair SHALL preserve unrelated tracked and untracked changes in the checkout.
2. **[Ubiquitous]** The repair SHALL not reset, clean, stage, commit, push, create a worktree, modify frontend files, modify test files, or alter unrelated specifications.
3. **[Ubiquitous]** The repair SHALL not create the future deployment script.
4. **[Unwanted-event]** IF a proposed change would remove a current `FinnovaDbContext` mapping solely to avoid a metadata inconsistency, THEN the operator SHALL reject that change and reconcile the migration metadata instead.

### Requirement 3: Reconcile migration ownership and metadata

1. **[Ubiquitous]** Each historical designer SHALL represent the post-migration model owned by its migration and SHALL not model entities, columns, keys, indexes, constraints, or relationships introduced by a later migration.
2. **[Ubiquitous]** `20261123171512_AddReceiptProcessing.Designer.cs` SHALL agree with its migration body and current receipt/loan-account configurations, including lowercase table names, string enum conversions, bounded string lengths, receipt indexes, `Receipt.CustomerId -> Customers.Id`, and receipt-line/add-less `LoanAccountId` relationships.
3. **[Ubiquitous]** `20261126144343_AddChallanRuleSetDepositBankMapping.Designer.cs` SHALL contain only the four rule-set tables introduced by its `Up` method, plus the predecessor model.
4. **[Ubiquitous]** `20261126144421_AddChallanProcessingPayInSlip.Designer.cs` SHALL add only the five processing/challan tables introduced by its `Up` method, plus the predecessor model.
5. **[Ubiquitous]** The customer-onboarding and application-role historical designers SHALL not contain receipt authorization/appropriation entities or other later-owned objects.
6. **[State-driven]** While the deferred entities remain mapped in the current `FinnovaDbContext`, THE current model snapshot SHALL represent those entities as the current local model, but the safe-range historical designers and safe SQL SHALL exclude them.
7. **[Event-driven]** WHEN metadata reconciliation is complete, THE operator SHALL regenerate or produce equivalent EF-generated metadata and SHALL inspect the resulting diff for accidental ownership drift.
8. **[Unwanted-event]** IF a designer cannot be reconciled without changing business mappings or inventing a parent schema, THEN the operator SHALL stop and report the blocker before database application.

### Requirement 4: Resolve prerequisites without fabricated data

1. **[Ubiquitous]** The safe range SHALL retain the receipt-to-customer FK only when `dbo.Customers` exists with the required key and columns from `AddCustomerOnboarding`.
2. **[Ubiquitous]** `loan_accounts` SHALL be created before any receipt child FK references it.
3. **[Ubiquitous]** `fa_bank_accounts` SHALL be created as an empty, unseeded standalone table with no FK.
4. **[Ubiquitous]** Loan-account origination references such as `ApplicationId`, `CustomerId`, `LineOfBusinessId`, and `BranchId` SHALL remain scalar/indexed values without FKs to absent parent tables.
5. **[Ubiquitous]** The repair SHALL not fabricate customer, loan, bank, receipt, challan, authorization, or appropriation business rows.
6. **[Unwanted-event]** IF a required parent table is absent and its ownership is not confirmed by an applied migration in the safe prerequisite chain, THEN the operator SHALL stop before applying the dependent portion.

### Requirement 5: Generate and inspect safe SQL

1. **[Event-driven]** WHEN metadata consistency passes, THE operator SHALL generate SQL from the verified live head through `20261126164326_AddChallanFeatureSchema`, using the explicit target connection and the backend startup/project configuration.
2. **[Ubiquitous]** The generated forward SQL SHALL create exactly the 18 expected tables and exactly six challan feature column additions, unless a fresh inspection proves the live database already contains one of those objects and the migration history explains it.
3. **[Ubiquitous]** The generated SQL SHALL include each expected object exactly once, with primary keys, indexes, check constraints, and FKs in dependency-safe order.
4. **[Ubiquitous]** The generated SQL SHALL contain no receipt/challan cross-FKs, no `fa_bank_accounts` FK, no loan-account origination FKs, and no authorization/appropriation objects.
5. **[Unwanted-event]** IF the forward SQL contains `DROP TABLE`, `DROP INDEX`, `DROP COLUMN`, `DELETE`, `UPDATE`, `TRUNCATE`, table recreation, or an unexpected data operation, THEN the operator SHALL not apply it.
6. **[Unwanted-event]** IF duplicate object creation, unrelated drift, or incorrect FK ordering is detected, THEN the operator SHALL repair metadata and regenerate SQL before deployment.

### Requirement 6: Apply only the safe non-destructive range

1. **[Event-driven]** WHEN the metadata, prerequisite, and SQL safety reviews pass and baseline counts are recorded, THE operator SHALL apply migrations only through `20261126164326_AddChallanFeatureSchema`.
2. **[Ubiquitous]** The operator SHALL use EF migration execution so that `__EFMigrationsHistory` is written by EF, not by hand-authored inserts.
3. **[Ubiquitous]** The operator SHALL not invoke an unrestricted update that could apply `20261126183347_AddDeferredReceiptAuthorizationAndAppropriation`.
4. **[Ubiquitous]** The operator SHALL not invoke rollback, drop, reset, recreate, truncate, delete, or data-update commands as part of this repair.
5. **[Unwanted-event]** IF EF application fails, THEN the operator SHALL stop, capture the error and transaction outcome, verify migration history and object state, and SHALL not retry blindly.

### Requirement 7: Verify schema, history, and data preservation

1. **[Event-driven]** WHEN application completes, THE operator SHALL verify that all four safe migration IDs appear in `dbo.__EFMigrationsHistory` in order and that the deferred migration ID is absent.
2. **[Event-driven]** WHEN application completes, THE operator SHALL verify the existence and uniqueness of all 18 expected tables and all expected columns, keys, indexes, check constraints, and FKs.
3. **[Event-driven]** WHEN application completes, THE operator SHALL verify that `Receipt.ChallanId` and `ChallanReceipt.ReceiptId` remain scalar/no-FK references.
4. **[Event-driven]** WHEN application completes, THE operator SHALL verify that `fa_bank_accounts` is empty and has no FKs, and that new receipt/challan/loan tables contain zero business rows.
5. **[Event-driven]** WHEN application completes, THE operator SHALL compare every recorded baseline count with its post-application count and SHALL report any mismatch.
6. **[Unwanted-event]** IF any existing baseline count changes, any deferred object appears, or any expected relationship differs from the confirmed scope, THEN the operator SHALL treat the repair as incomplete and stop further changes.

### Requirement 8: Record the repair outcome

1. **[Ubiquitous]** The final report SHALL list every command run and its result, every migration file changed, every migration applied, SQL safety checks, live schema/history verification, and baseline/post-application data counts.
2. **[Ubiquitous]** The final report SHALL state that no deployment script was created and identify the remaining work for the later deployment-script run.
3. **[Ubiquitous]** The final report SHALL state whether any process remains running; no migration, build, or database process may remain running.
4. **[Unwanted-event]** IF the repair cannot be completed safely, THEN the report SHALL identify the exact blocker, affected files, commands already run, and database state, without claiming successful application.
