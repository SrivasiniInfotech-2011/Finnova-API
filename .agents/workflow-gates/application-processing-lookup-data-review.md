# Pending-only application-processing lookup seed

The working-tree deliverable converts the lookup seed to a pending-only script. The researched live evidence identifies one missing row, `ApplicationProcessing / View / VIEW / View`; the six existing lookup rows, three LOB rows, eleven asset code-master rows, and `LAP-000001` asset mapping are documented as already present and are absent from executable seed data. The SQL retains target and schema preflight, duplicate and conflict checks, transaction rollback, table-level serializable locking without requiring the composite lookup index, and postflight assertions for the retained row. The asset section uses the supplied column names and metadata, checks the four verified restrictive foreign-key dependencies, and performs no asset insert. **Watch for:** no blocking concerns identified in the inspected deliverables.

**Verdict**: APPROVED

## High-level view

The pending boundary is based on existing rows in `DESKTOP-NA7T2EQ / Finnova`, not on whether the untracked task SQL file has an execution record. The task directory contains no separate superseded SQL file, so there is no deletion to perform; the README explicitly records that result and distinguishes live rows from migration history and script-file status.

The executable SQL has one application-table insert source. It protects the natural key with `TABLOCKX, HOLDLOCK`, rejects existing duplicates and conflicting fields, leaves an exact row unchanged on rerun, and rolls back on failure. It does not require or create `(Module, LookupType, Code)` as a database index or constraint.

The README carries the exact retained row, the exact removed lookup/LOB/asset inventories, the live asset schema and FK mapping, unresolved catalog scope, and the explicit no-write statement. The displayed `dbo.assets` string widths remain documented reference evidence rather than rejection criteria, while the valid types, nullability, decimal precision/scale, keys, and dependencies are checked by the script.

<details>
<summary>Issues (0)</summary>

No actionable concerns identified.

</details>

<details>
<summary>Details</summary>

## Live-row pending boundary and task-directory scope

**Confirmed** from the supplied read-only evidence and the current files: `dbo.lookup_values` contains the six historical/live rows `DEBIT`, `CREDIT`, `SIN`, `MAR`, `DIV`, and `LT`; the only researched lookup row absent from the live table is `ApplicationProcessing / View / VIEW / View` with display order `1`, active `1`, and system-locked `0`. The current `@ExpectedRows` table contains only that row, and the only insert into an application table targets `dbo.lookup_values`.

**Confirmed**: all three authoritative LOB rows are present, all eleven asset code-master rows are present, and the authoritative `LAP-000001` asset mapping is present with its verified dependencies. The README names every removed lookup row, LOB catalog, code-master group, and asset mapping and states that live data, rather than the task filename, determined their status. The migration history and source migrations were not treated as files to delete.

The task directory has one SQL file, `seed-application-processing-view.sql`. `README.md`, `review.md`, and `review-gate.json` are documentation/review artifacts; no separate superseded SQL file exists. The README explicitly documents that no task-directory SQL file was deleted, so the request to remove already-executed scripts does not result in removal of the active pending script.

## One-row lookup execution and lock behavior

The SQL validates the target server and database, required tables, the lookup column contract, and the single-column `Id` primary key. Its natural-key duplicate check runs under `TABLOCKX, HOLDLOCK`; the conflict check and conditional insert use the same table-level lock with `UPDLOCK` and `HOLDLOCK`. This supplies serializable table protection without assuming the live database has the composite natural-key index that the request asked to remove.

The transaction uses `XACT_ABORT`, an explicit `TRY`/`CATCH`, and rollback on any preflight, conflict, insert, or postflight error. An existing conflicting row raises an error, while an exact existing row is left untouched. The postflight requires exactly one row for the retained natural key and verifies `Value`, `DisplayOrder`, `IsActive`, and `IsSystemLocked` before commit. No LOB or asset row-level assertions remain because those datasets are not pending.

## Supplied asset contract and unresolved scope

The schema-only asset preflight names exactly the supplied `dbo.assets` columns: `Id`, `AssetCode`, `Description`, `ClassCodeId`, `TypeCodeId`, nullable `MakeCodeId` and `ModelCodeId`, both depreciation category/rate pairs, `GuidelineLimit`, `IsActive`, `CreatedAt`, and `UpdatedAt`. It checks the reported SQL types, nullability, decimal precision/scale, `datetime2(7)` scale, the `Id` primary key, unique `AssetCode`, and restrictive FKs to `dbo.class_codes`, `dbo.type_codes`, `dbo.make_codes`, and `dbo.model_codes`. It does not insert, conflict-check, or postflight an asset row. The documented `nvarchar(30)`, `nvarchar(200)`, and `nvarchar(50)` widths are retained as schema evidence and are not used as width-rejection conditions.

The unresolved report retains Product, Scheme, document, customer, nationality, receipt, demand, challan, location, and other non-authoritative scopes. It also records static or code-backed values such as repayment frequency, receipt type/mode/source, cash denominations, and challan filters without converting them into guessed generic lookup rows. The location conflict between thirteen historical repository rows and twenty-one live rows remains explicit. The README states that no database writes occurred and that no application source, frontend source, migration, specification, test, build, staging, commit, or push was performed.

This review did not execute the seed script, issue SQL, run database suites, run builds or tests, or alter the database.

</details>

<details>
<summary>File map</summary>

- `.agents/tasks/application-processing-lookup-data/seed-application-processing-view.sql` — pending-only lookup insert with live target/schema, locking, conflict, transaction, asset-contract, and postflight safeguards.
- `.agents/tasks/application-processing-lookup-data/README.md` — before/after inventory, live-row evidence, schema alignment, unresolved scope, execution guidance, and no-write record.
- `.agents/tasks/application-processing-lookup-data/review.md` and `review-gate.json` — pre-existing task review artifacts inspected for context; neither is a seed SQL file.

The implementation files are untracked in the current worktree, so Git has no tracked-file diff for them. The working tree also contains unrelated changes outside this task directory; they were not attributed to this deliverable or modified during review.

</details>
