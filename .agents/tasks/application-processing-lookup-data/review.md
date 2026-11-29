# Screen-inventory lookup and master-data seed

The requested SQL and README cover the researched generic lookup rows, Lines of Business, asset code masters, and the confirmed asset mapping. The SQL uses target and schema preflight, field-level conflict rejection, serializable key-range locks, transactional insert-only upserts, and postflight assertions; the README records source authority, unresolved catalog scopes, execution commands, and the fact that no execution occurred. Watch for: **confirmed** the receipt, challan, and demand sections still use generic source descriptions for some lookup/dropdown usages, and UI-only/static values are not consistently represented in the unresolved-catalog report.

**Verdict**: NEEDS_CHANGES

## High-level view

The inserted catalog values are evidence-backed. Generic lookup rows come from migration/live data or the explicitly requested story row, while the LOB and asset sections use dedicated keys and fields. Product, Scheme, customer, document, receipt-component, demand, nationality, and location values are withheld where the research did not establish authoritative production data.

The SQL is conservative and non-destructive. It fails on schema, key, identity, or field conflicts, inserts only missing expected rows, preserves existing IDs and timestamps, and rolls back on failure. No role assignment or database execution is included.

The documentation is substantially more traceable than the prior pass, but the evidence standard is uneven. Several receipt/challan/demand rows do not identify the exact frontend file and backend controller/query or repository symbol, and the unresolved report does not explicitly account for static values that have no confirmed backend/catalog definition.

<details>
<summary>Issues (2)</summary>

1. **Incomplete source-level evidence for receipt, challan, and demand usages** — **confirmed** the README rows for receipt components/banks/accounts/customers, challan generation/rule-set references, and Demand Processing use labels such as `GetActiveComponentsAsync`, “Challan pages and receipt reference services,” or “Demand-processing page components” without consistently naming the frontend file/symbol and backend file/controller/query/repository for each lookup or dropdown call. Replace the generic descriptions with exact source paths and symbols, and record the Code/Value or dedicated-table semantics for each usage.
2. **Static UI-only values are omitted from the unresolved-catalog report** — **confirmed** the screen inventory lists repayment frequencies, receipt type/mode/source values, cash denominations, and challan filter values as static values, but the unresolved-catalog table does not list the sets that have no authoritative backend/catalog definition. Add each such set with source evidence and a no-seed/product-confirmation status, or cite the authoritative backend enum/code catalog that makes it intentionally non-lookup data.

</details>

<details>
<summary>Details</summary>

## Authority and seed coverage

The seven `dbo.lookup_values` rows match the cited repository migration/live catalog, except for `ApplicationProcessing/View/VIEW/View`, which is retained as explicit story authority and identified as absent from migration and live data. The three LOB rows match `LineOfBusinessConfiguration` and the migration/live catalog. The eleven asset code rows and `LAP-000001` mapping match `20261010161544_AddAssetMigrations.cs` and `AssetConfiguration.cs`, including the dedicated `Code`, `Description`, active flag, foreign keys, and depreciation fields.

The README keeps Product, Scheme, document, customer, receipt-component, demand-sample, nationality, and location values out of the SQL when no production catalog was found. It distinguishes dedicated masters, code catalogs, test fixtures, and live rows; existing Programs rows are documented as already present, and role assignment remains out of scope.

## Transaction and conflict behavior

The SQL validates the target server and database, exact table shapes, primary keys, and unique natural/business keys before writing. Existing rows are compared across seeded business fields and conflicting values throw before insertion. `UPDLOCK, HOLDLOCK` protects existing keys and missing key ranges during the transaction; inserts are conditional and no deletes or updates are issued. Postflight checks assert exactly one expected row and the expected fields for each generic lookup, LOB, asset code, and asset mapping.

The script has not been executed, and this review did not run SQL, builds, or tests, as required. The SQL and README are the requested task deliverables; unrelated worktree changes were not attributed to this task.

## Evidence gaps in the screen inventory

The receipt rows name backend method fragments without their repository file, the challan row collapses several calls into “Challan pages and receipt reference services,” and Demand Processing names the sample catalog without the concrete page/service symbols that consume the values. The brief requires every lookup-service or dropdown usage to carry a screen/route, module or table, semantics, source file/symbol, and authority result, so these entries need exact evidence before approval.

## Unresolved static values

The inventory records application repayment frequencies; receipt type, mode, and receipt-from choices; the Indian cash denomination code catalog; and challan receipt/instrument filters as static and correctly avoids inserting them into `dbo.lookup_values`. The brief separately requires UI-only values with no backend/catalog definition to appear in the unresolved-catalog report. The report currently covers database scopes and sample catalogs, not all of these UI-only sets. Each set needs either an authoritative enum/code source or an explicit unresolved entry so the absence of SQL rows is deliberate and reviewable.

</details>

<details>
<summary>File map</summary>

- `.agents/tasks/application-processing-lookup-data/seed-application-processing-view.sql` — transactional generic lookup, LOB, asset-code, and asset-mapping seed.
- `.agents/tasks/application-processing-lookup-data/README.md` — route inventory, authority mapping, unresolved catalog report, safety behavior, and execution instructions.
- Full repository status and the two requested deliverables were inspected directly. The task files are untracked in the current worktree, so no tracked-file diff exists for them.

</details>
