# Receipt and challan migration reconciliation

The migration bodies now put `loan_accounts` before the receipt-line foreign keys and split the requested schema into a receipt migration, a rule-set migration, a processing migration, and the six-column feature delta. Static inspection shows one owner for each requested table, the expected child-table dependency order, and no destructive operation in the `Up` methods. The recorded deployment did not succeed, however: the target database remains at `20261122141520_SeedTamilNaduReferenceLocations`, and the update stopped on the `Customers` foreign key. The current worktree now contains an `AddCustomerOnboarding` migration, but the reconciliation report still records the customer ownership decision as unresolved and there is no successful deployment or post-deployment verification.

The migration metadata is also not internally consistent. The model snapshot omits receipt authorization and appropriation entities that remain in `FinnovaDbContext` and configuration, while the receipt designer still contains stale appropriation entities and metadata that disagrees with the migration and current receipt configuration. The processing designer models rule-set tables that its migration body does not create.

**Watch for:** **confirmed** deployment remains unapplied and the recorded `Customers` ownership ambiguity is not explicitly closed; **confirmed** the model snapshot and migration designers do not describe the same EF model as the current `DbContext` and migration bodies.

**Verdict**: NEEDS_CHANGES

## High-level view

The migration bodies now have a clear ownership split: receipt/loan tables, four rule-set tables, five processing tables, and a six-column feature delta. They create each requested object once and order `loan_accounts`, `receipts`, and receipt children safely.

**[confirmed]** The database gate is still open. The deployment report records a failed update at `FK_receipts_Customers_CustomerId`, no applied migration after the live head, and no created receipt or challan tables. Although `20261122160000_AddCustomerOnboarding.cs` is now present before the receipt migration, the report does not record an explicit final ownership decision or a successful run using that chain.

**[confirmed]** The metadata gate is not open. The snapshot omits deferred entities that the current context and configuration still register. The receipt designer retains appropriation entities, and the processing designer includes rule-set tables outside its migration body, so the chain can drift when EF compares or extends it.

<details>
<summary>Issues (4)</summary>

1. **[confirmed] Unresolved Customers deployment dependency** — The recorded update failed because `receipts.CustomerId` references absent `Customers`, and the live history remained at `20261122141520_SeedTamilNaduReferenceLocations`. Explicitly confirm `AddCustomerOnboarding` as the authoritative parent migration, regenerate the affected metadata from that ordered chain, then perform the required deployment and verification before approval.
2. **[confirmed] Snapshot omits active configured entities** — `FinnovaDbContext` and `ReceiptAuthorizationConfiguration.cs` still register receipt authorization, and `ReceiptAppropriationConfigurations.cs` still registers appropriation entities, but `FinnovaDbContextModelSnapshot.cs` contains neither model. Restore a snapshot that matches the actual current model, or remove those model registrations in an explicitly authorized scope rather than leaving silent drift.
3. **[confirmed] Receipt designer does not match the receipt schema** — `20261123171512_AddReceiptProcessing.Designer.cs` still models appropriation entities and uses stale receipt metadata, including unconstrained `fa_bank_accounts` strings and integer/unbounded receipt child fields, while the migration and `ReceiptConfiguration.cs` use bounded strings and string enum conversions. Regenerate the receipt designer from the final model and migration target.
4. **[confirmed] Processing designer has cross-migration ownership drift** — `20261126144421_AddChallanProcessingPayInSlip.Designer.cs` models the rule-set tables even though its `Up` method creates only `challans`, `challan_receipts`, `challan_routing_snapshots`, `challan_audit_entries`, and `challan_generation_idempotencies`. Regenerate the designer so its target model represents the state after its ordered predecessor, then regenerate the final snapshot.

</details>

<details>
<summary>Details</summary>

### Ordered ownership and dependency behavior

The receipt migration adds `loan_accounts` first, with the modeled key, account-number uniqueness, nullable scalar origination references, KYC indexes, and no foreign keys to absent application, customer, line-of-business, or branch tables. It then creates `fa_bank_accounts`, `receipts`, and the receipt children. The receipt foreign key to `Customers` is legitimate according to `ReceiptConfiguration.cs`, and the receipt-line and add/less foreign keys point to the newly created `loan_accounts` table. The `receipts` table is created before those children.

The rule-set migration owns `challan_rule_sets`, its audit and idempotency tables, and `challan_rule_set_drawee_bank_rows`; the mapping-row foreign key follows its parent. The processing migration owns the five processing tables; `challan_receipts` follows `challans`, and `challan_routing_snapshots` follows `challan_receipts`. The current bodies retain scalar references for deposit bank, rule set, receipt, and other absent parent domains except for the explicitly modeled child relationships. This matches the stated requirement to avoid fabricating parent tables.

The separate `20261122150000_AddApplicationRoles.cs` and `20261122160000_AddCustomerOnboarding.cs` files are ordered before `AddReceiptProcessing`. The role migration creates `app_roles` before `user_account_roles` and references the existing `user_accounts` table. The customer migration creates `Customers` before the receipt foreign key. This is the intended dependency order if those untracked migration files are the authoritative files used for deployment.

### Exact-once scope and destructive-operation review

Static inspection of the migration bodies finds nine receipt/loan tables, four rule-set tables, five processing tables, and the six `AddChallanFeatureSchema` columns. Each requested table appears once across the owning `Up` methods. The `Up` methods contain table creation, indexes, foreign keys, seed insertion for the role catalog, and the six column additions; they contain no `DropTable`, `DropColumn`, `Rename`, `AlterColumn`, or raw destructive SQL. The `DropTable` and `DropColumn` calls are confined to `Down` methods and are not part of a forward update.

The reconciliation report says the exact-range SQL contained 18 requested table creations, no destructive SQL, and the required ordering. That claim agrees with the current migration bodies, but the generated SQL is not saved at the task path, so this review relies on the report plus static migration inspection and does not represent a new SQL-generation run.

### Deployment state and ambiguity [confirmed]

The recorded deployment report says the established EF update failed while creating `receipts` because `Customers` did not exist. It also records that the transaction rolled back, migration history remained at `20261122141520_SeedTamilNaduReferenceLocations`, and `app_roles`, `user_account_roles`, all receipt tables, and all nine challan tables were absent afterward. No successful update, schema verification, row-count comparison, or service smoke check is recorded.

The current worktree now has `20261122160000_AddCustomerOnboarding.cs`, which creates `Customers` and its indexes, but the report's final blocker still says that the customer baseline and ownership decision must be explicitly resolved before retry. The evidence is therefore contradictory: the files suggest a parent migration was added, while the deployment record does not establish that it is the confirmed authoritative migration for the target database. That ambiguity blocks a deploy-safety approval.

### Metadata consistency [confirmed]

The snapshot is not the model represented by the current application. `FinnovaDbContext.cs` still exposes `ReceiptAuthorizationRequest`, `ReceiptAuthorizationAuditEntry`, `ReceiptAppropriation`, `ReceiptAllocation`, `AdvanceAccountAllocation`, and related appropriation sets. `ReceiptAuthorizationConfiguration.cs` and `ReceiptAppropriationConfigurations.cs` still map those entities, but searches of `FinnovaDbContextModelSnapshot.cs` find none of them. Removing them only from the snapshot does not remove them from EF's current model and leaves the next migration comparison primed to rediscover them.

The receipt designer has a separate, visible mismatch. It still contains `ReceiptAppropriation`, `ReceiptAllocation`, `AdvanceAccountAllocation`, and appropriation rule entities even though the current snapshot omits them and the receipt migration does not create their tables. It also describes `FaBankAccount` without the configured max lengths, describes receipt child `Kind` properties as integers where the migration/configuration use string conversions, and omits configured bounded metadata and composite indexes in several receipt child models. This is stale target-model metadata, not merely an ownership comment.

The rule-set designer appears narrowed to the four rule-set tables, but the processing designer still includes both its five processing tables and the predecessor rule-set tables. The migration body split is therefore not reflected consistently across the designers. The final snapshot must be generated only after the authoritative migration order and model scope are settled.

### Preservation of unrelated work

The working tree still contains extensive unrelated application, specification, test, and task artifacts, as well as the migration files. No staging or commit was reported, and the reconciliation report says no source, frontend, specification, or test change was made by that step. The review does not treat those existing uncommitted paths as migration changes. Any correction should continue to modify only the migration artifacts and must not clean, reset, stage, or overwrite those paths.

</details>

<details>
<summary>File map</summary>

- `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs` — owns `loan_accounts`, `fa_bank_accounts`, and receipt tables; adds the `Customers` foreign key.
- `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.Designer.cs` — receipt target model with stale deferred entities and schema metadata.
- `Finnova.Repository/Migrations/20261122150000_AddApplicationRoles.cs` — owns role catalog and user-role join table.
- `Finnova.Repository/Migrations/20261122160000_AddCustomerOnboarding.cs` — owns the `Customers` parent table.
- `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs` — owns four rule-set tables.
- `Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.cs` — owns five processing tables.
- `Finnova.Repository/Migrations/20261126144421_AddChallanProcessingPayInSlip.Designer.cs` — models predecessor rule-set tables in addition to processing tables.
- `Finnova.Repository/Migrations/20261126164326_AddChallanFeatureSchema.cs` — adds six challan feature columns.
- `Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs` — final model metadata with the deferred configured entities omitted.
- `.agents/tasks/migration-reconcile/deployment-report.md` — records the failed deployment, rollback, and unresolved customer dependency.

The complete working-tree diff remains available through `git diff` in `e:\Finnova\Finnova-API`.

</details>
