# Unresolved lookup sample-data deliverable

## Boundary and status

- SQL: `.agents/tasks/application-processing-lookup-data/seed-unresolved-lookup-sample-data.sql`
- Existing production-safe pending script: `.agents/tasks/application-processing-lookup-data/seed-application-processing-view.sql` — **unchanged**
- Target guard in the sample script: SQL Server `DESKTOP-NA7T2EQ`, database `Finnova`
- Purpose: provide non-authoritative, deterministic India-specific English sample rows for unresolved lookup scopes
- Database execution: **not executed**
- SQL execution, database writes, application source changes, frontend changes, migration changes, specification changes, test changes, staging, and commits: **none performed for this deliverable**

These rows are samples for review and local demonstration. They are not product-approved catalog authority. Do not run the script against production without reviewing every row, the module/type mapping, current database contents, and the effect on downstream validation.

The script is separate from `seed-application-processing-view.sql`; it does not alter, append to, or replace that pending-only script.

## Sample-vs-authoritative boundary

The current repository has authoritative coordinates for some generic lookup consumers, but it does not have authoritative values for the unresolved scopes below. The sample script therefore makes no claim that its labels, codes, or selected module/type conventions are final business data.

- Existing backend configuration confirms `ApplicationProcessing/PRODUCT` and `ApplicationProcessing/SCHEME` as the lookup coordinates, but no product or scheme catalog was found.
- `DocumentPortAdapters.LookupValidationAdapter` confirms `SystemAdmin` as the document lookup module and names `DOC_CATEGORY`, `APPLICABLE_ENTITY`, `CONSTITUTION`, and `VALIDATION_ENGINE`; no authoritative rows were found.
- `ReceiptLookup` and `ReceiptReferenceRepository.GetActiveComponentsAsync` confirm `Receipts/RECEIPT_COMPONENT`; the two codes below occur in receipt test fixtures, not production seed authority.
- `CustomerLookupTypes.cs` contains unresolved placeholders for the module and most customer lookup types. This deliverable uses the explicit sample convention `Customer/<UPPERCASE_TYPE>` described below. That convention does not modify the unresolved application constants.
- `UserLookupCatalog.cs` currently returns static code values for `Designation`, `Department`, and the enum-backed `UserType`; it does not read `dbo.lookup_values`. This deliverable uses `UserManagement/DESIGNATION` and `UserManagement/DEPARTMENT` as explicit sample integration coordinates only.
- The nationality row is a dedicated-table sample, not a generic lookup row. Its ID matches the repository DemandSample `StableId("Nationality", "IN")` result for `SAMPLE-DP-V1`, so an existing DemandSample nationality can be recognized rather than silently replaced.

All inserted lookup rows use `IsSystemLocked = 0`. The sample script never updates an existing row. If a deterministic ID, natural key, or catalog field conflicts with existing data, it throws and rolls back instead of reconciling the conflict.

## Every sample row

The lookup table contract is `dbo.lookup_values` with `(Id, Module, LookupType, Code, Value, DisplayOrder, IsActive, IsSystemLocked, CreatedAt, UpdatedAt)`. The following rows are the complete generic sample dataset. All rows are active, not system-locked, and use the deterministic sample timestamp `2026-03-31T18:30:00.0000000` for both timestamps.

| Module | LookupType | Code | Value | Deterministic Id | DisplayOrder |
|---|---|---|---|---|---:|
| ApplicationProcessing | PRODUCT | SAMPLE-PL | Sample Personal Loan | `00000000-0000-0000-00F1-000000000001` | 1 |
| ApplicationProcessing | SCHEME | TN-MONTHLY | Tamil Nadu Monthly Scheme | `00000000-0000-0000-00F1-000000000002` | 1 |
| Receipts | RECEIPT_COMPONENT | INSTALLMENT_INFLOW | Installment Inflow | `00000000-0000-0000-00F1-000000000003` | 1 |
| Receipts | RECEIPT_COMPONENT | ODI | Overdue Interest (ODI) | `00000000-0000-0000-00F1-000000000004` | 2 |
| SystemAdmin | DOC_CATEGORY | IDENTITY | Identity Document | `00000000-0000-0000-00F1-000000000005` | 1 |
| SystemAdmin | APPLICABLE_ENTITY | INDIVIDUAL | Individual | `00000000-0000-0000-00F1-000000000006` | 1 |
| SystemAdmin | CONSTITUTION | PRIVATE_LIMITED | Private Limited Company | `00000000-0000-0000-00F1-000000000007` | 1 |
| SystemAdmin | VALIDATION_ENGINE | RULE_ENGINE | Rule Engine | `00000000-0000-0000-00F1-000000000008` | 1 |
| Customer | GROUP | SAMPLE_RETAIL_GROUP | Retail Lending Sample Group | `00000000-0000-0000-00F1-000000000009` | 1 |
| Customer | INDUSTRY | SAMPLE_FIN_SERVICES | Financial Services Sample | `00000000-0000-0000-00F1-000000000010` | 1 |
| Customer | CONSTITUTION | SAMPLE_PRIVATE_LIMITED | Private Limited Company | `00000000-0000-0000-00F1-000000000011` | 1 |
| Customer | TITLE | MR | Mr | `00000000-0000-0000-00F1-000000000012` | 1 |
| Customer | MARITAL_STATUS | MARRIED | Married | `00000000-0000-0000-00F1-000000000013` | 1 |
| Customer | CUSTOMER_BUSINESS_TYPE | SAMPLE_RETAIL | Retail Trading | `00000000-0000-0000-00F1-000000000014` | 1 |
| Customer | CUSTOMER_BUSINESS_SUBTYPE | SAMPLE_GENERAL_TRADE | General Trading | `00000000-0000-0000-00F1-000000000015` | 1 |
| Customer | INDUSTRY_SECTOR | SAMPLE_FINANCE | Financial Services | `00000000-0000-0000-00F1-000000000016` | 1 |
| Customer | SUB_SECTOR | SAMPLE_LENDING | Retail Lending | `00000000-0000-0000-00F1-000000000017` | 1 |
| Customer | TRACK_TYPE | SAMPLE_REVIEW | Periodic Review | `00000000-0000-0000-00F1-000000000018` | 1 |
| Customer | ENTITY_ROLE | SAMPLE_APPLICANT | Applicant | `00000000-0000-0000-00F1-000000000019` | 1 |
| UserManagement | DESIGNATION | MGR | Manager | `00000000-0000-0000-00F1-000000000020` | 1 |
| UserManagement | DESIGNATION | OFF | Officer | `00000000-0000-0000-00F1-000000000021` | 2 |
| UserManagement | DESIGNATION | CLK | Clerk | `00000000-0000-0000-00F1-000000000022` | 3 |
| UserManagement | DESIGNATION | EXE | Executive | `00000000-0000-0000-00F1-000000000023` | 4 |
| UserManagement | DEPARTMENT | OPS | Operations | `00000000-0000-0000-00F1-000000000024` | 1 |
| UserManagement | DEPARTMENT | CRD | Credit | `00000000-0000-0000-00F1-000000000025` | 2 |
| UserManagement | DEPARTMENT | IT | Information Technology | `00000000-0000-0000-00F1-000000000026` | 3 |
| UserManagement | DEPARTMENT | FIN | Finance | `00000000-0000-0000-00F1-000000000027` | 4 |

### Dedicated nationality sample

| Table | Code | Name | Deterministic Id | IsActive |
|---|---|---|---|---:|
| `dbo.nationalities` | IN | Indian | `54ebd30d-b865-df90-1bf8-671da2fc6399` | 1 |

`dbo.nationalities` has no Module or LookupType. The row is included because Customer onboarding resolves nationality through the dedicated `INationalityReferenceResolver`, not through `dbo.lookup_values`. The repository DemandSample uses the same logical `IN` sample and the same SHA-256-derived identifier. A different existing row for code `IN` is a conflict and causes rollback.

## Contracts and conventions used by the script

### `dbo.lookup_values`

Repository entity/configuration and migration references establish these non-width contracts:

- `Id` is `uniqueidentifier`, required, and the single-column primary key.
- `Module`, `LookupType`, `Code`, and `Value` are required `nvarchar` columns. The migration records widths of 50, 100, 50, and 200 respectively; those widths are documented schema evidence only.
- `DisplayOrder` is required `int`.
- `IsActive` and `IsSystemLocked` are required `bit` columns.
- `CreatedAt` and `UpdatedAt` are required `datetime2` columns.
- The EF configuration and migration declare a composite unique index on `(Module, LookupType, Code)`, but this sample script deliberately does **not** require or create that index. It uses table-level serializable locking and conflict checks instead.
- The script intentionally performs no max-length validation.

### `dbo.nationalities`

The entity, configuration, migration, and model snapshot establish:

- `Id` is `uniqueidentifier` and the primary key.
- `Code`, `Name`, `IsActive`, `CreatedAt`, and `UpdatedAt` are required fields with SQL types `nvarchar`, `nvarchar`, `bit`, `datetime2`, and `datetime2` respectively. The migration records `nvarchar(10)` for Code and `nvarchar(100)` for Name; those widths are documentation only.
- `Code` has a unique index and `Name` has a non-unique query index.
- The script checks the primary key and unique `Code` contract, but does not validate max lengths.

### Other contracts inspected

- Application product and scheme are generic lookup values because `ApplicationReferenceValidator` resolves the configured module/type/code through the lookup reference port. The module and type strings come from `Finnova.AccountsService/appsettings.Development.json`.
- Receipt components are generic lookup values because `ReceiptReferenceRepository.GetActiveComponentsAsync` filters `dbo.lookup_values` by `ReceiptLookup.Module = "Receipts"` and `ReceiptLookup.ComponentType = "RECEIPT_COMPONENT"`.
- Customer Group, Industry, Constitution, Title, Marital Status, Customer Business Type, Customer Business Sub-Type, Industry Sector, Sub-Sector, Track Type, and Entity Role are named by `CustomerLookupTypes.cs` and consumed by customer reference validation/projection or document applicability. The module and most type names remain unresolved placeholders in current source, so the sample convention is explicit and provisional. `CustomerTypeCode` and other customer string fields are not included because current source does not identify them as generic lookup scopes. `EntityRole` is passed to the dedicated document applicability repository; its sample `dbo.lookup_values` row is included per the requested Customer catalog convention and must not be treated as proof that the document rule path reads generic lookups.
- User Management `Designation` and `Department` are the current static LOV names in `UserLookupCatalog.cs`. The sample table coordinates are provisional because the current handler does not query `dbo.lookup_values`. `UserType` remains an enum/static catalog and is intentionally excluded.

## Safe exclusions

These scopes were researched but are not inserted by this script.

| Scope | Reason for exclusion |
|---|---|
| Existing `SystemAdmin/SYS_TXN_TYPE` rows and existing `Origination/MARITAL_STATUS` rows | They are already present in the inspected catalog and are not unresolved sample scopes. The production-safe pending script also leaves them out of executable inserts. |
| ApplicationProcessing repayment frequency | `RepaymentFrequency.cs` and the UI provide static values Monthly, Quarterly, Half-Yearly, and Annual. No confirmed generic lookup contract exists. |
| User Management `UserType` | `UserType.cs` is an enum and `UserLookupCatalog` returns Corporate and Branch statically. It is not an unresolved generic `dbo.lookup_values` scope. |
| Receipt type/mode/source and cash denominations | Receipt type, mode, source, and Indian denomination values are enum/code-backed behavior in the service and UI, not confirmed generic lookup rows. |
| Challan Receipt Type and Instrument Type filters | The UI defines All/Cash/Cheque/PDC and All/Local/Outstation/DD as filters. No backend lookup contract was found. |
| Demand Processing lookup rows and `SAMPLE_OWNERSHIP` | `SampleDataCatalog` and `SampleDataSeeder` use these for a fixture dataset and runtime ownership metadata. Demand sample data also includes organizations, locations, customers, loans, accounts, receipts, and financial transactions. The requested boundary excludes those writes. |
| Location hierarchy and branches | `dbo.locations` is a dedicated self-referencing hierarchy with columns `Id`, `Code`, `Name`, `Level`, `ParentId`, `Description`, `IsActive`, `Latitude`, `Longitude`, `CreatedAt`, and `UpdatedAt`; it has a restrictive parent FK and level semantics. The inspected live catalog has 21 rows while repository configuration/migration history contains a different 13-row identity/parent set. No authoritative ID/parent choice is safe for this sample script. |
| Dedicated drawee banks, drawee branches, and FA bank accounts | Receipt and challan code reads dedicated tables, not `dbo.lookup_values`. The inspected tables were empty and no authoritative production sample contract was found. Inserting bank or account records would also create reference data outside the requested generic lookup boundary. |
| Collections/challan reference data and rule sets | Challan resolution depends on dedicated locations, LOBs, FA accounts, drawee banks, and rule-set tables. No complete authoritative missing seed set was found. |
| Programs, LOBs, asset code masters, and the asset mapping | The prior read-only evidence identified the required rows as already present. The existing production-safe script retains only asset schema/FK preflight and performs no asset inserts. |
| GL accounts, courts, entities, organizations, document-number controls, and organization hierarchy | These are dedicated masters or transactional configuration, not confirmed unresolved generic lookup scopes. No authoritative production rows were found that this sample deliverable could safely invent. |
| Customers, user accounts, roles, role assignments, permissions, financial accounts, loans, receipts, and other business transactions | Explicitly outside the request and unsafe to create as generic sample lookup data. |

## Safety behavior and execution guidance

The SQL script:

1. Requires `DESKTOP-NA7T2EQ` and `Finnova`.
2. Preflights the required table names, SQL types, nullability, primary keys, and the dedicated nationality unique-code contract without max-length validation.
3. Uses an explicit transaction with `SET XACT_ABORT ON` and `TRY`/`CATCH` rollback handling.
4. Takes table-level `TABLOCKX, HOLDLOCK` locks on the target tables. It does not depend on a composite unique index on `dbo.lookup_values`.
5. Uses deterministic IDs and a deterministic timestamp.
6. Leaves exact existing rows unchanged.
7. Throws on duplicate natural keys, deterministic-ID collisions, or differing catalog fields. It never silently updates conflicts and never deletes data.
8. Performs postflight exact-row checks before commit, then returns result sets for lookup rows, the nationality row, and the sample scope summary.

If an operator later approves execution, the documented SQL Server command is:

```powershell
sqlcmd.exe -S "DESKTOP-NA7T2EQ" -d "Finnova" -E -b -i "e:\Finnova\Finnova-API\.agents\tasks\application-processing-lookup-data\seed-unresolved-lookup-sample-data.sql"
```

The command is documentation only. It was **not executed** during this investigation.

## Repository references inspected

### Existing task and inventory evidence

- `e:\Finnova\Finnova-API\.agents\tasks\application-processing-lookup-data\seed-application-processing-view.sql` — existing production-safe pending script; left unchanged.
- `e:\Finnova\Finnova-API\.agents\tasks\application-processing-lookup-data\README.md` — prior screen, route, reference-data, live-catalog, and exclusion inventory.
- `e:\Finnova\Finnova-API\.agents\workflow-gates\application-processing-lookup-data-review.md` — prior review of the pending-only boundary and safety controls.
- `e:\Finnova\Finnova-API\.agents\tasks\screen-permissions-review.json` and `screen-permissions-plan.md` — prior screen/program inventory context.

### Backend contracts and source

- `Finnova.AccountsService/appsettings.Development.json`
- `Finnova.Service/Applications/References/ApplicationReferenceValidator.cs`
- `Finnova.Service/Applications/Queries/ReferenceQueries.cs`
- `Finnova.Service/Customers/References/CustomerLookupTypes.cs`
- `Finnova.Service/Customers/References/CustomerMasterReferenceValidator.cs`
- `Finnova.Service/Customers/CustomerProjectionMapper.cs`
- `Finnova.Service/Customers/Commands/CustomerChildCommandHandler.cs`
- `Finnova.Service/Document/Ports/DocumentPortAdapters.cs`
- `Finnova.Models/Domain/Receipts/ReceiptMessages.cs`
- `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs`
- `Finnova.Tests/Receipts/ReceiptTestData.cs`
- `Finnova.Service/UserManagement/Internal/UserLookupCatalog.cs`
- `Finnova.Service/UserManagement/Queries/References/ReferenceQueries.cs`
- `Finnova.Service/UserManagement/Queries/References/ReferenceQueryHandlers.cs`
- `Finnova.Models/Domain/Enums/UserType.cs`
- `Finnova.Data.Seeder/DemandSample/SampleDataCatalog.cs`
- `Finnova.Data.Seeder/DemandSample/SampleDataSeeder.cs`

### Entity/configuration/schema references

- `Finnova.Models/Domain/Entities/LookupValue.cs`
- `Finnova.Repository/Configuration/LookupValueConfiguration.cs`
- `Finnova.Models/Domain/Entities/Nationality.cs`
- `Finnova.Repository/Configuration/NationalityConfiguration.cs`
- `Finnova.Models/Domain/Entities/Location.cs`
- `Finnova.Repository/Configuration/LocationConfiguration.cs`
- `Finnova.Repository/Migrations/20260923135704_AddLookupValues.cs`
- `Finnova.Repository/Migrations/20260923183112_AddNationalityAndAudit.cs`
- `Finnova.Repository/Migrations/20260921175056_ReplaceBranchesWithLocations.cs`
- `Finnova.Repository/Migrations/FinnovaDbContextModelSnapshot.cs`

The two new files were reviewed statically for structure and SQL Server constructs. No SQL parser, `sqlcmd`, SSMS, database connection, build, or test command was run.
