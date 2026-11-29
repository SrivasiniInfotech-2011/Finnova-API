# Receipt/challan and Customer Onboarding database repair review

**Verdict: CHANGES_REQUESTED.** Static inspection of the current migration bodies, safe-range designers, current snapshot, `FinnovaDbContext`, and receipt/challan configurations found the approved ownership and dependency shape. The recorded live evidence identifies `DESKTOP-NA7T2EQ/Finnova`, the four safe migration IDs, all 18 tables, the expected keys/indexes/FKs, absence of deferred tables, preservation of the recorded row counts, and all four scope decisions. The working-tree status also shows the broad unrelated changes were preserved, and no deployment script was created.

The safe bodies inspected were `20261122150000_AddApplicationRoles`, `20261122160000_AddCustomerOnboarding`, `20261123171512_AddReceiptProcessing`, `20261126144343_AddChallanRuleSetDepositBankMapping`, `20261126144421_AddChallanProcessingPayInSlip`, and `20261126164326_AddChallanFeatureSchema`, with their designers and `FinnovaDbContextModelSnapshot.cs`. The deferred migration remains separate and pending. No forward destructive operation, forbidden FK, receipt/challan cross-FK, `fa_bank_accounts` FK, loan-origination FK, or deferred object was found in the safe range.

## Blocking finding

### Successful EF application of the safe range is not recorded

**Location:** `.agents/tasks/receipt-challan-db-repair/deployment-report.md`, the `Bounded EF application and preservation check` and `Final evidence pass` sections; related prior record `.agents/tasks/migration-reconcile/deployment-report.md`.

**Evidence:** The current report records only a bounded `dotnet ef database update ... 20261126164326_AddChallanFeatureSchema --no-build` that exited successfully because the database was already current. Its final evidence pass explicitly says that no migration or database-update command was run in that pass. The earlier recorded EF update failed at `FK_receipts_Customers_CustomerId` and rolled back. The live history proves that the four safe migration IDs now exist, but the supplied records contain no successful EF update output showing those four rows being applied after the failure. Therefore the evidence does not establish that the current history was written by the authorized EF application rather than an unrecorded/manual action, despite the report stating that no manual insertion occurred.

**Consequence:** The repair meets the observed live schema state, but the required non-manual application and execution provenance cannot be approved from the recorded evidence. This is material because the task explicitly prohibits hand-written migration-history rows and requires EF application only through the safe head.

**Correction:** Provide a contemporaneous recorded successful EF application result for `DESKTOP-NA7T2EQ/Finnova` that shows the four safe migration IDs being applied, the deferred migration remaining unapplied, and the target connection used. Do not rerun or alter the database during this review; preserve the existing history, schema, and row-count evidence.

The recorded build passed. The recorded full backend test command had 10 environment-dependent SQL sample/demand failures because `FINNOVA_SAMPLE_SQL_CONNECTION` was unset; no receipt/challan repair test failed, so those unrelated failures are not a separate finding in this review.
