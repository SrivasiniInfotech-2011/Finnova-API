# Migration reconciliation investigation plan

## Status

**Investigation only. Deployment was stopped before any migration generation, source edit, build, test, staging, commit, or database update.** Safe deployment is not currently established. The target database has a migration-head and schema state that differs from the task brief, and the pending migration artifacts contain a missing prerequisite plus duplicate and unrelated operations.

## Scope and preservation

- Backend checkout: `e:\Finnova\Finnova-API` on branch `main`.
- Confirmed connection string in `Finnova.SystemAdminService/appsettings.json` and `appsettings.Development.json`: `Data Source=DESKTOP-NA7T2EQ;Database=Finnova;Integrated Security=True;TrustServerCertificate=True;`.
- Existing working-tree changes were preserved. `git status --short --branch` showed branch `main...origin/main [ahead 6]`, many pre-existing modified files, and untracked feature/migration files. No existing file was edited, staged, reset, cleaned, or committed.
- The only file written by this investigation is this findings file.

## Database evidence

The database was queried read-only with Windows authentication using `sqlcmd.exe`:

```powershell
sqlcmd.exe -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -W -s ' | ' -Q $query
```

The migration-history query returned these final rows:

```text
20261018191044_AddGLMaster                 (history sequence shown in the database was inspected)
20261122141520_SeedTamilNaduReferenceLocations
```

The exact complete history output ended at:

```text
20260921160813_InitialCreate
...
20261018191044_AddGLMaster
20261122141520_SeedTamilNaduReferenceLocations
```

There were **no** history rows for `20261123171512_AddReceiptProcessing`, `20261126144343_AddChallanRuleSetDepositBankMapping`, `20261126144421_AddChallanProcessingPayInSlip`, or `20261126164326_AddChallanFeatureSchema`.

This conflicts with the supplied prior-check statement that the target was at `20260930131327_AddCourtAndAudit`. The live database is at least through `20261122141520_SeedTamilNaduReferenceLocations`, so the latter must be treated as the actual baseline unless the owner confirms that the query reached a different database.

The same read-only query checked `sys.tables`, `OBJECT_ID`, columns, indexes, and foreign keys for the role, receipt, and challan objects. The results were:

- `dbo.user_accounts` exists.
- `dbo.app_roles` does not exist (`OBJECT_ID` is `NULL`).
- `dbo.user_account_roles` does not exist (`OBJECT_ID` is `NULL`).
- None of the nine new challan tables exists:
  `challan_rule_sets`, `challan_rule_set_drawee_bank_rows`, `challan_rule_set_audit_entries`, `challan_rule_set_idempotencies`, `challans`, `challan_receipts`, `challan_routing_snapshots`, `challan_audit_entries`, and `challan_generation_idempotencies`.
- The pending receipt tables also do not exist: `fa_bank_accounts`, `receipts`, `receipt_lines`, `receipt_add_less`, `receipt_audit_entries`, `receipt_bank_transfer_details`, `receipt_cash_denominations`, `receipt_cheque_details`, `receipt_authorization_requests`, and `receipt_authorization_audit_entries`.

The existing physical `dbo.user_accounts` table has `UserName nvarchar(60)` and `Role nvarchar(100)`. The current model configuration and snapshot specify `UserName nvarchar(30)` and `Role nvarchar(50)`. This is additional model/schema drift. It must not be silently altered as part of the challan deployment.

## Source and migration evidence

### Current model

`Finnova.Repository/Context/FinnovaDbContext.cs` registers `DbSet<AppRole>`, `DbSet<UserAccountRole>`, all four rule-set entities, and all five processing entities. Configuration is loaded with `ApplyConfigurationsFromAssembly`.

`Finnova.Repository/Configuration/LoanAccountConfigurations.cs` defines `UserAccountRole` as:

- table: `user_account_roles`;
- required columns: `UserAccountId` and `AppRoleId`, both `uniqueidentifier`;
- composite primary key in the order `(UserAccountId, AppRoleId)`;
- an index on `AppRoleId`;
- required FK to `user_accounts(Id)`, `DeleteBehavior.Restrict`;
- required FK to `app_roles(Id)`, `DeleteBehavior.Restrict`;
- no role-assignment seed rows.

The legitimate dependency is therefore `app_roles` plus the already-existing `user_accounts` table. `app_roles` is also configured with table `app_roles`, required `Name nvarchar(50)`, required `Description nvarchar(200)`, `IsSystem bit`, `CreatedAt datetime2`, a unique index on `Name`, and six deterministic catalog rows from `Finnova.Models/Domain/Roles/AppRoleCatalog.cs`.

The current model owns these challan tables:

| Table | Current columns and constraints | Indexes / relationships |
|---|---|---|
| `challan_rule_sets` | `Id`; `LineOfBusinessId`; `BranchId`; `DepositBankCode nvarchar(50)`; `DepositBankAccountId`; `DepositBankNameSnapshot nvarchar(200)`; `AccountNumberSnapshot nvarchar(50)`; nullable `DepositBankBranchSnapshot nvarchar(150)`; nullable `MicrCodeSnapshot`, `GlCodeSnapshot`, `SlCodeSnapshot` as unconstrained strings; `Lifecycle int`; `EffectiveFrom date`; nullable `EffectiveTo date`; `RunningRuleVersion bigint`; `RowVersion rowversion`; `CreatedAtUtc`; `UpdatedAtUtc` | unique filtered index `(LineOfBusinessId, BranchId, DepositBankCode)` with filter `[Lifecycle] = 1`; no FK configured by this feature |
| `challan_rule_set_drawee_bank_rows` | `Id`; `ChallanRuleSetId`; `DraweeBankKey nvarchar(50)`; `IsOthers bit`; `IsActive bit`; `CreatedAtUtc`; `UpdatedAtUtc` | index `(ChallanRuleSetId, DraweeBankKey, IsActive)`; FK to `challan_rule_sets(Id)` with Cascade delete |
| `challan_rule_set_audit_entries` | `Id`; `ChallanRuleSetId`; nullable `MappingRowId`; `Operation nvarchar(50)`; nullable `BeforeSnapshot nvarchar(max)`; nullable `AfterSnapshot nvarchar(max)`; `ChangedBy nvarchar(200)`; `ChangedAtUtc`; `RuleVersion bigint` | index `(ChallanRuleSetId, ChangedAtUtc, Id)`; no FK configured |
| `challan_rule_set_idempotencies` | `Id`; `Operation nvarchar(80)`; `Key nvarchar(100)`; `RequestFingerprint nvarchar(128)`; `ResultJson nvarchar(max)`; `CreatedAtUtc` | unique index `(Operation, Key)` |
| `challans` | `Id`; `ChallanNumber nvarchar(80)`; `LineOfBusinessId`; `BranchId`; `DepositBankId`; `DepositBankNameSnapshot nvarchar(200)`; `ChallanDate date`; `TotalAmountInr decimal(18,2)`; `SelectedReceiptCount`; `Status int`; `PostingStatus int`; nullable `JveRequestId`; nullable `JveSubmissionClaimId`; nullable `JveSubmissionClaimExpiresAtUtc`; nullable `JournalId`; nullable `PostingFailureCode` and `PostingFailureMessage` as unconstrained strings; `CreatedByUserId nvarchar(200)`; `CreatedAtUtc`; `UpdatedAtUtc`; `RowVersion rowversion` | unique index on `ChallanNumber`; no FK configured by this feature |
| `challan_receipts` | `Id`; `ChallanId`; `ReceiptId`; `AmountInr decimal(18,2)`; `InstrumentDate date`; `ReceiptNumberSnapshot nvarchar(100)`; `EntityCustomerCodeSnapshot nvarchar(100)`; `EntityCustomerNameSnapshot nvarchar(200)`; nullable `DraweeBankSnapshot` as an unconstrained string; `LocationSnapshot nvarchar(150)` | index on `ChallanId`; unique index on `ReceiptId`; FK to `challans(Id)` with Cascade delete |
| `challan_routing_snapshots` | `Id`; `ChallanReceiptId`; `RuleSetId`; `RuleVersion bigint`; `MatchedDraweeBankKey nvarchar(100)`; `UsedOthers bit`; `DepositBankAccountId`; `DepositBankCode nvarchar(80)`; `DepositBankName nvarchar(200)`; `AccountNumberSnapshot nvarchar(100)`; nullable `DepositBankBranch nvarchar(200)`; nullable `MicrCode nvarchar(50)`; nullable `GlCode nvarchar(100)`; nullable `SlCode nvarchar(100)`; nullable `DraweeBankClearingGlReference nvarchar(100)`; `ResolvedAtUtc`; `CorrelationId nvarchar(100)` | unique index on `ChallanReceiptId`; FK to `challan_receipts(Id)` with Cascade delete |
| `challan_audit_entries` | `Id`; nullable `ChallanId`; nullable `ReceiptId`; `EventType nvarchar(80)`; `ActorId nvarchar(200)`; `CorrelationId nvarchar(100)`; `OccurredAtUtc`; nullable `SafeDetailsJson nvarchar(max)` | index `(ChallanId, OccurredAtUtc, Id)`; no FK configured |
| `challan_generation_idempotencies` | `Id`; `Operation nvarchar(40)`; `Key nvarchar(120)`; `Fingerprint nvarchar(128)`; `ChallanId`; `CreatedAtUtc` | unique index `(Operation, Key)` |

`20261126164326_AddChallanFeatureSchema.cs` adds six properties that are part of the current model but absent from the initial generated challan tables: `challans.JveSubmissionClaimId`, `challans.JveSubmissionClaimExpiresAtUtc`, and `challan_routing_snapshots.DepositBankBranch`, `MicrCode`, `GlCode`, and `SlCode`. These must be added exactly once, either in the clean processing-table migration or in a subsequent ordered migration.

### Pending migration artifacts

1. `20261123171512_AddReceiptProcessing.cs` is the first unapplied migration at the actual database head. Its `Up()` creates the receipt/fa tables and inserts two rows into `app_roles`, but it does not create `app_roles`. It therefore cannot run against the inspected database until the missing application-role table is owned by an earlier repair migration or the operation is otherwise reconciled. Its designer is also stale relative to the current receipt configuration, as recorded in the prior receipt review: it describes integer enum columns, `varbinary(max)` row versions, and the old PascalCase receipt table names while the current configuration uses string enum conversions, SQL `rowversion`, and underscore table names.
2. `20261126144343_AddChallanRuleSetDepositBankMapping.cs` and `20261126144421_AddChallanProcessingPayInSlip.cs` both contain the same 2,308-line migration body after replacing only the class name. A read-only PowerShell comparison reported `NormalizedBodiesEqual : True`. Their designers are also identical after replacing the migration name/id (`NormalizedDesignersEqual : True`, 7,967 lines each). Each creates both rule-set and processing tables, the receipt-authorization tables, and the same receipt renames/column changes/indexes/foreign keys. Applying them as an ordered pair would repeat `CreateTable`, indexes, and constraints. Their `Down()` methods can also remove tables owned by the other feature.
3. Both duplicate challan migrations include unrelated operations on `receipts`, `receipt_lines`, `receipt_add_less`, `receipt_*` child tables, `fa_bank_accounts`, `receipt_authorization_requests`, `receipt_authorization_audit_entries`, `receipt_appropriations`, and `appropriation_audit_entries`. They rename `Receipts`/child tables, alter enum and row-version storage, add authorization/posting/appropriation columns, and add receipt indexes and constraints. Those operations are outside the two challan feature slices and must not be deployed as part of a reconciled challan chain.
4. `20261126164326_AddChallanFeatureSchema.cs` is only an `AddColumn` delta. It assumes all challan tables already exist, which is false in the inspected database. It cannot be applied until the duplicate pair is replaced with an ordered, single-owner challan chain.
5. No source migration `Up()` contains `CreateTable(name: "app_roles")` or `CreateTable(name: "user_account_roles")`. The model snapshot and migration designers contain these entities because they represent the target model, but that metadata does not create the tables. This explains the reported `Invalid object name 'user_account_roles'` and also exposes the missing `app_roles` prerequisite.

## Ordered reconciliation plan

This is the plan for the implementation/deployment step after the baseline decision is confirmed. It is deliberately not executed in this investigation.

1. **Confirm the baseline before touching migration artifacts.** Re-run the history query using the same `DESKTOP-NA7T2EQ / Finnova` connection and obtain confirmation that `20261122141520_SeedTamilNaduReferenceLocations` is the real head. Do not use `20260930131327_AddCourtAndAudit` as the starting point unless a connection/database mismatch is found and confirmed. Never edit or insert rows into `__EFMigrationsHistory` manually.
2. **Reconcile the missing application-role dependency.** Since the current snapshot already contains `app_roles` and `user_account_roles`, ordinary `dotnet ef migrations add` against the current snapshot cannot discover these missing database objects. Either regenerate from a verified model snapshot representing the actual `20261122141520` schema, or obtain explicit approval for a hand-authored repair migration immediately after that migration. The repair must create `app_roles` once, seed the deterministic catalog in an ownership-consistent way, then create `user_account_roles` once with the composite key, `AppRoleId` index, and both Restrict FKs. It must not seed arbitrary user-role assignments. If the existing receipt migration retains the two Cashier/BranchCollectionOfficer inserts, the repair must own only the earlier four catalog roles; otherwise move all six seeds into one owner and remove the duplicate inserts. The final model snapshot and repair designer must be regenerated/updated consistently.
3. **Resolve the receipt baseline as a separate ownership decision.** Keep receipt table creation and receipt-owned columns in a receipt migration, but remove receipt authorization, posting, appropriation, and unrelated receipt drift from the challan migrations. The current database has no receipt tables, while the source model has both base receipt and authorization/posting properties. Before applying any migration, compare the intended receipt contract with the physical database and decide whether to retain `AddReceiptProcessing` as a clean base-receipt migration plus a separate authorization migration, or to regenerate one complete receipt-owned migration. Do not silently drop those pending source changes and do not alter the existing physical `user_accounts` lengths as part of this task.
4. **Replace, do not chain, the duplicate challan pair.** Do not apply either `20261126144343` or `20261126144421` as currently written. Recreate the pending artifacts with one migration owning the four rule-set tables and one later migration owning the five processing tables, or use one single clean challan migration with the same ownership. The selected chain must have no duplicate `CreateTable`, `CreateIndex`, `AddForeignKey`, or constraint names. The rule-set migration must contain only `challan_rule_sets`, `challan_rule_set_drawee_bank_rows`, `challan_rule_set_audit_entries`, and `challan_rule_set_idempotencies`. The processing migration must contain only `challans`, `challan_receipts`, `challan_routing_snapshots`, `challan_audit_entries`, and `challan_generation_idempotencies`, including the six current-model columns from `AddChallanFeatureSchema` exactly once. No receipt, authorization, appropriation, or unrelated `Drop*`, `Rename*`, or destructive operation may remain in either challan migration.
5. **Regenerate metadata consistently.** After the source model and ownership decisions are fixed, use EF tooling to regenerate each migration designer and `Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs`. The final snapshot must include `AppRole`, `UserAccountRole`, all nine challan tables, current receipt-owned properties, correct key/index/FK/delete-action metadata, and no model changes that are not represented by the ordered migration operations. Do not hand-edit the applied migrations or fabricate a history row.
6. **Generate and inspect SQL before deployment.** Use the repository's EF project/startup pairing and generate a SQL script for the exact pending range. Review every operation. The script must show exactly one application-role table, exactly one `user_account_roles` table, exactly one create for each of the nine challan tables, the expected six current-model columns, the composite role key, `AppRoleId` index, both Restrict role FKs, the three Cascade challan child FKs, and the expected unique/filtered indexes. It must show no duplicate table/index/constraint names, no `DROP DATABASE`, no table/data deletion, no destructive rollback, and no unrelated receipt/authorization/appropriation operations in the challan slice.
7. **Apply only after the SQL gate passes.** The established repository command is:

   ```powershell
   dotnet ef database update --project Finnova.Repository/Finnova.Repository.csproj --startup-project Finnova.SystemAdminService/Finnova.SystemAdminService.csproj
   ```

   The shorthand form used by repository documents is `dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService`. Run it from `e:\Finnova\Finnova-API`, with the confirmed target connection, only after the owner resolves the baseline and receipt-scope gates. Do not use `--force`, rollback, reset/recreate, data deletion, or any manual history-row insertion.
8. **Verify after deployment.** Run read-only SQL checks against the same target:

   ```sql
   SELECT MigrationId, ProductVersion
   FROM dbo.__EFMigrationsHistory
   ORDER BY MigrationId;

   SELECT OBJECT_ID(N'dbo.user_account_roles', N'U') AS UserAccountRolesObjectId;
   SELECT OBJECT_ID(N'dbo.app_roles', N'U') AS AppRolesObjectId;
   SELECT OBJECT_ID(N'dbo.challan_rule_sets', N'U') AS RuleSetsObjectId;
   SELECT OBJECT_ID(N'dbo.challan_rule_set_drawee_bank_rows', N'U') AS MappingRowsObjectId;
   SELECT OBJECT_ID(N'dbo.challan_rule_set_audit_entries', N'U') AS RuleAuditObjectId;
   SELECT OBJECT_ID(N'dbo.challan_rule_set_idempotencies', N'U') AS RuleIdempotencyObjectId;
   SELECT OBJECT_ID(N'dbo.challans', N'U') AS ChallansObjectId;
   SELECT OBJECT_ID(N'dbo.challan_receipts', N'U') AS ChallanReceiptsObjectId;
   SELECT OBJECT_ID(N'dbo.challan_routing_snapshots', N'U') AS RoutingSnapshotsObjectId;
   SELECT OBJECT_ID(N'dbo.challan_audit_entries', N'U') AS ChallanAuditObjectId;
   SELECT OBJECT_ID(N'dbo.challan_generation_idempotencies', N'U') AS GenerationIdempotencyObjectId;
   ```

   Also inspect `sys.indexes`, `sys.foreign_keys`, and `sys.columns` for the role table and each challan table. Confirm the expected migration IDs are present, every object ID is non-null, and no duplicate physical object is present. Perform the minimal application/database smoke check only after schema verification: the authenticated role lookup path must no longer fail with `Invalid object name 'user_account_roles'`; do not claim a full application build/test because this task did not run those commands.

## Stop conditions

Stop before deployment, and report the exact operation/file, if any of these remains true:

- The live database cannot be confirmed as `DESKTOP-NA7T2EQ / Finnova`, or its actual head remains inconsistent with the owner-confirmed baseline.
- There is no verified model snapshot or explicit decision for repairing missing `app_roles` and `user_account_roles`; EF generation from the current snapshot alone is insufficient.
- The receipt migration still mixes stale receipt metadata or receipt authorization/appropriation changes into a challan migration, or the owner has not decided which receipt-owned migration should be applied.
- Any pending migration still creates a challan table, index, FK, or constraint more than once.
- Generated SQL contains destructive operations, unrelated schema drift, an unguarded data transformation, or a history-row change without its corresponding schema operation.
- Existing data would require a non-null backfill, enum conversion, table rename, or column type change whose mapping and data-preservation plan have not been reviewed.
- The SQL script cannot prove that `user_account_roles` is created exactly once with the key/index/FKs above and that each challan table is created exactly once.

## Commands and verification record

Read-only commands actually run:

```powershell
git status --short --branch
sqlcmd.exe -S 'DESKTOP-NA7T2EQ' -d 'Finnova' -E -b -W -s ' | ' -Q $query
$normalizedBodiesEqual = $firstMigrationBodyAfterClassNameReplacement -eq $secondMigrationBodyAfterClassNameReplacement
$normalizedDesignersEqual = $firstDesignerAfterMigrationNameReplacement -eq $secondDesignerAfterMigrationNameReplacement
```

Observed results:

- Working tree contained substantial pre-existing changes; no source file was changed by this investigation.
- Database history ended at `20261122141520_SeedTamilNaduReferenceLocations`, not the brief's `20260930131327_AddCourtAndAudit`.
- `user_account_roles`, `app_roles`, and all nine new challan tables were absent.
- `NormalizedBodiesEqual : True` for the two challan migration bodies.
- `NormalizedDesignersEqual : True` for the two challan migration designers.
- No `dotnet ef migrations add`, `dotnet ef migrations script`, `dotnet ef database update`, `dotnet build`, or `dotnet test` was run.

## Conclusion

The reported missing `user_account_roles` table is real, but the safe fix is not to apply either existing challan migration. The current artifacts cannot be deployed safely because they omit the `app_roles`/`user_account_roles` create operations, duplicate both challan feature schemas, contain unrelated receipt/authorization/appropriation drift, and are based on a stale model snapshot relative to the actual database. Safe deployment appears possible only after the baseline and receipt ownership decisions above are confirmed, the chain is regenerated/reconciled, and the generated SQL passes the exact-once and non-destructive review.
