# Lookup and master-data repair seed script

## Scope and status

- Script: `.agents/tasks/application-processing-lookup-data/seed-application-processing-view.sql`
- Target server: `DESKTOP-NA7T2EQ`
- Target database: `Finnova`
- UI repository inspected: `E:\Finnova\Finnova-UI\Finnova-UI`
- API repository inspected: `e:\Finnova\Finnova-API`
- Database activity: read-only metadata and `SELECT` inspection only
- Script execution status: **researched but not executed**
- Workflow gate: `.agents/workflow-gates/application-processing-lookup-data-review.json` was present with `CHANGES_REQUESTED`; its named `review.md` was read and both findings were addressed below.

This file documents the complete screen and reference-data inventory used to research the seed. The executable SQL is now pending-only. It does not delete data, alter schema, assign roles, or silently overwrite a conflicting value. It uses only English, India-market catalog values supported by repository configuration, migrations, the existing requested task row, or the inspected live catalog.

## Pending-only conversion: before and after

The prior script contained seven generic lookup rows, three Lines of Business rows, eleven asset code-master rows, and one asset mapping row. Read-only live evidence showed that six lookup rows, all three LOB rows, all eleven asset code rows, and the asset mapping already existed. The active script now contains exactly one executable pending row:

| Module | LookupType | Code | Value | DisplayOrder | IsActive | IsSystemLocked | Status after conversion |
|---|---|---|---|---:|---:|---:|---|
| `ApplicationProcessing` | `View` | `VIEW` | `View` | 1 | 1 | 0 | **Pending and retained** |

Already-applied rows removed from executable seed data:

- `SystemAdmin / SYS_TXN_TYPE / DEBIT / Debit`, display order 1, active and system-locked.
- `SystemAdmin / SYS_TXN_TYPE / CREDIT / Credit`, display order 2, active and system-locked.
- `Origination / MARITAL_STATUS / SIN / Single`, display order 1, active and not system-locked.
- `Origination / MARITAL_STATUS / MAR`, display order 2, active and not system-locked.
- `Origination / MARITAL_STATUS / DIV`, display order 3, active and not system-locked.
- `Origination / MARITAL_STATUS / LT / Living Together`, display order 4, active and not system-locked. This is live-catalog evidence and is absent from the historical migration.
- All three LOB rows: Retail Lending, Corporate Lending, and Leasing, with their migration IDs, descriptions, and active flags.
- All eleven asset code-master rows: three `class_codes`, three `make_codes`, three `type_codes`, and two `model_codes` rows.
- Asset mapping `LAP-000001` (`Id = 00000000-0000-0000-00A5-000000000001`) with its confirmed class/type references, nullable make/model references, depreciation values, guideline limit, and active flag.

These rows were removed because existing database rows, not filenames or an assumption that the task script had run, established that they were already applied. The original seed file was the only SQL file in this task directory. No separate superseded SQL file existed, so no task-directory SQL file was deleted. Migration history and source migrations were not touched.

The script still retains a schema-only `dbo.assets` preflight and checks its four restrictive foreign-key dependencies. It does not retain asset row variables, asset inserts, asset conflict checks, or asset postflight assertions because no asset row is pending. It does not require or create a composite unique key on `dbo.lookup_values`.

Existing exact rows are validated and preserved. The retained missing row is inserted with the execution timestamp for `CreatedAt` and `UpdatedAt`; an exact existing row is left unchanged on rerun.

Natural-key uniqueness is validated for the pending seed dataset and protected during execution by `TABLOCKX, HOLDLOCK` table-level serializable locking. The script does not create a database unique constraint on `(Module, LookupType, Code)`, so a future application writer could still introduce duplicate natural keys after this execution commits.

## Complete screen and route inventory

The inventory covers routed UI screens, their backend reference calls, lookup semantics, storage, and evidence status. A value is included in the SQL only when its Code/Value or master fields are authoritative.

### Generic Lookup Master

| Screen or route | UI/backend usage | Module and lookup type | Code/Value semantics and storage | Authority status |
|---|---|---|---|---|
| `/lookups` | `LookupMaster.tsx` calls the lookup service `getPaged`/`getDropdown`; backend `LookupController` and lookup query handlers | `SystemAdmin/SYS_TXN_TYPE`; `Origination/MARITAL_STATUS` | `Code` is the stable submitted key; `Value` is the English display label; `DisplayOrder`, `IsActive`, and `IsSystemLocked` control dropdown behavior. Stored in `dbo.lookup_values`. | Six rows are already present and removed from executable seed data. `LT/Living Together` is live-catalog authority; the other five historical rows match migration/configuration. The pending script contains only the separate requested ApplicationProcessing row. |
| `/lookups/new` | `LookupMaster.tsx`; `LookupController.Create`; `CreateLookupValueCommandHandler` | Existing module/type scopes only | New rows require a pre-existing module/type scope and use the same natural key `(Module, LookupType, Code)`. Stored in `dbo.lookup_values`. | No additional row is invented. |
| `/lookups/edit/:id` | `LookupMaster.tsx`; `LookupController.Update` | Existing row | Editable fields are `Code`, `Value`, `DisplayOrder`, and `IsActive`; system-lock behavior remains application-owned. Stored in `dbo.lookup_values`. | No unrelated existing row is changed. |

The current UI module/type selector exposes SystemAdmin transaction type and Origination marital status. It does not expose Product, Scheme, Customer, Receipt, or document scopes through Lookup Master.

### Application Processing

| Screen or route | UI call and backend symbol | Module/type or reference | Storage and semantics | Authority status |
|---|---|---|---|---|
| `/application-processing` | `ApplicationProcessing.tsx` → `applicationProcessingService.getLobs()` → `ApplicationProcessingController.Lobs` → `LineOfBusinessReferenceAdapter` | Dedicated Line of Business reference | `Id` is the stable master key; `LOB_Name` is the English display name; active rows are ordered by `LOB_Name`. Stored in `dbo.lines_of_business`. | Three migration/configuration and live-catalog rows already exist and were removed from executable seed data. No LOB row is pending. |
| `/application-processing` | `applicationProcessingService.getCustomers()` → `CustomerReferenceAdapter.SearchActiveAsync` | Customer reference | Customer code/name comes from `Customers`, not `dbo.lookup_values`. | No authoritative customer rows exist in the inspected database; no rows inserted. |
| `/application-processing` | `applicationProcessingService.getBranches()` → `BranchReferenceAdapter.GetActiveAsync` | Active level-5 locations | Location code/name comes from active `dbo.locations` hierarchy, not `dbo.lookup_values`. | Not seeded. Repository configuration has 13 rows while live data has 21 rows with additional hierarchy and different stable IDs; an authoritative ID/parent catalog decision is required. |
| `/application-processing` | `applicationProcessingService.getLookup('PRODUCT')`; `ReferenceQueries.GetConfiguredLookupQueryHandler`; `ApplicationReferenceValidator.ValidateAsync`; `ApplicationProcessing:LookupModule` configuration | `ApplicationProcessing/PRODUCT` | `Code` is the submitted product key and `Value` would be the English dropdown label in `dbo.lookup_values`. | **Unresolved.** No authoritative catalog exists. |
| `/application-processing` | `applicationProcessingService.getLookup('SCHEME')`; same query/validator path | `ApplicationProcessing/SCHEME` | `Code` is the submitted scheme key and `Value` would be the English dropdown label in `dbo.lookup_values`. | **Unresolved.** No authoritative catalog exists. |
| `/application-processing` | `ApplicationProcessing.tsx` form options and backend `RepaymentFrequency` enum | No database lookup | Static English values: Monthly, Quarterly, Half-Yearly, Annual. | Code/static behavior, not seeded. |

Configuration evidence is `Finnova.AccountsService/appsettings.Development.json`: `LookupModule=ApplicationProcessing`, `ProductLookupType=PRODUCT`, and `SchemeLookupType=SCHEME`.

### System administration and user management

| Screen or route | UI source and symbol | Backend controller/query or adapter evidence | Reference/data semantics and authority |
|---|---|---|---|
| `/user-management` | `src/pages/UserManagementMaster.tsx` (`UserManagementMaster`) calls `userManagementService.getPaged`, and navigates by `CONFIG_SEGMENT` | `Finnova.SystemAdminService/Controllers/UserManagementController.cs`: `GetPaged`, `GetByCode`, and reference endpoints `GetLookups`, `GetRoleCenters`, `GetRoleCenterPrograms`, `GetPrograms`, `GetLinesOfBusiness`, `GetBranchTree` | List and reference data are user-management records, code catalogs, programs, LOBs, and locations. No new generic lookup row is required. |
| `/user-management/new` | `src/pages/UserManagementForm.tsx` (`UserManagementForm`) resolves Create and renders `UserManagementWizard`; `src/components/userManagement/IdentityStep.tsx` consumes `userManagementService.getLookups('Designation'|'Department'|'UserType')` | `UserManagementController.Create`, `CreateGroup`, `CreateFunctionalGroup`; `UserLookupCatalog.cs` and `RoleCenterCatalog.cs` | Supported create configuration values are `user`, `usergroup`, and `functionalgroup`, mapped to `User`, `UserGroup`, and `FunctionalGroup`. Designation `MGR/Manager`, `OFF/Officer`, `CLK/Clerk`, `EXE/Executive`; Department `OPS/Operations`, `CRD/Credit`, `IT/Information Technology`, `FIN/Finance`; UserType `Corporate` and `Branch`. The source labels these as sample/code catalogs, not `dbo.lookup_values`; no rows are inserted. |
| `/user-management/:mode/:configuration/:recordCode` | Same `UserManagementForm` and `UserManagementWizard`; `UserManagementMaster` emits `/user-management/modify/{user|usergroup|functionalgroup}/{recordCode}` and `/user-management/query/{user|usergroup|functionalgroup}/{recordCode}` | `UserManagementController.GetByCode`, `Update`, `UpdateGroup`, `SaveAccess`, `GetAccess`, and `GetAudit` | Supported mode segments are `modify` and `query`; `new` and `create` also normalize to Create in `VALID_MODES`. Supported configuration segments are `user`, `usergroup`, and `functionalgroup`. Query is read-only; role assignment remains out of scope. |
| `/user-management` and the user-management form routes | `UserManagementMaster`, `UserManagementForm`, `IdentityStep`, `BranchLocationPicker`, `userManagementService` | `UserManagementController.GetPrograms`, `GetRoleCenters`, `GetLinesOfBusiness`, `GetBranchTree`; `ScreenProgramConfiguration.cs` | `dbo.programs` is keyed by `ProgramName`. The nine confirmed rows (`CourtMaster`, `DocumentNumberControl`, `EntityMaster`, `LocationMaster`, `LookupMaster`, `NationalityMaster`, `Organization`, `OrganizationHierarchy`, `UserManagement`) already existed in the inspected database. LOB rows also already exist and are not executable seed data; location identity remains unresolved. |
| `/locations`, `/locations/new` | `src/pages/LocationMaster.tsx` (`LocationMaster`), `src/pages/LocationForm.tsx` (`LocationForm`), `locationService.getTree`, `getFlat`, `getByLevel`, `create`, `delete` | `Finnova.UAService/Controllers/LocationsController.cs`: `GetTree` → `GetLocationTreeQuery`, `GetByLevel` → `GetLocationsByLevelQuery`, `Create` → `CreateLocationCommand`, `Delete` → `DeleteLocationCommand` | Dedicated `dbo.locations` hierarchy (`Code`, `Name`, `Level`, `ParentId`, `IsActive`). No rows inserted: repository configuration has 13 historical rows while the inspected live catalog has 21 rows with additional hierarchy and different stable IDs/parents. |
| `/nationalities`, `/nationalities/new`, `/nationalities/edit/:id` | `src/pages/NationalityMaster.tsx` (`NationalityMaster`), `src/pages/NationalityForm.tsx` (`NationalityForm`), `nationalityService.getPaged`, `create`, `updateName`, `getAuditTrail` | `Finnova.SystemAdminService/Controllers/NationalityController.cs`: `GetPaged` → `GetNationalitiesPagedQuery`, `CreateNationalityCommand`, `UpdateNationalityNameCommand`, `GetNationalityAuditTrailQuery` | Dedicated `dbo.nationalities` uses `Code`, `Name`, and `IsActive`. The inspected table is empty and repository configuration has no authoritative India-only catalog; no row inserted. |
| `/org-hierarchy`, `/org-hierarchy/new`, `/org-hierarchy/edit/:id` | `src/pages/OrgHierarchyMaster.tsx` (`OrgHierarchyMaster`), `src/pages/OrgHierarchyForm.tsx` (`OrgHierarchyForm`) | `Finnova.SystemAdminService/Controllers/OrganizationHierarchyController.cs`: `GetPaged` → `GetOrganizationNodesPagedQuery`, `GetOrganizationNodeTree` → `GetHierarchyTreeQuery`, `GetOrganizationNodeChildren` → `GetNodeChildrenQuery`, plus create/update/delete commands | Dedicated organization-node hierarchy and its parent/child references. It is not a confirmed generic lookup scope; no authoritative missing seed row was found. |
| `/organizations` | `src/pages/OrganizationForm.tsx` (`OrganizationForm`), `organizationService.getCurrent`, `getById`, `create`, `update` | `Finnova.UAService/Controllers/OrganizationsController.cs`: `GetCurrent` → `GetCurrentOrganizationQuery`, `GetById` → `GetOrganizationByIdQuery`, plus create/update commands | Organization master and related LOB/location fields; no confirmed generic lookup rows or authoritative missing production master row were found. |
| `/dcn`, `/dcn/new`, `/dcn/edit/:id` | `src/pages/DcnMaster.tsx` (`DcnMaster`), `src/pages/DcnForm.tsx` (`DcnForm`), `dcnService.getPaged`, `getById`, `create`, `update`, `setActive`, `issue`, `getAuditTrail` | `Finnova.SystemAdminService/Controllers/DocumentNumberControlController.cs`: `GetPaged` → `GetNumberingSchemesPagedQuery`, `GetById` → `GetNumberingSchemeByIdQuery`, `Issue` → `IssueNumberCommand`, and scheme active/audit commands/queries | Numbering schemes and sequence state, not lookup dropdown rows. No authoritative missing lookup row was found. |
| `/document-master` | `DocumentMaster.tsx` and `DocumentFormDialog.tsx` use `DocumentPortAdapters.LookupValidationAdapter` | `DocumentPortAdapters.LookupValidationAdapter` identifies the backend lookup types | Intended `SystemAdmin/DOC_CATEGORY`, `APPLICABLE_ENTITY`, `CONSTITUTION`, and `VALIDATION_ENGINE` in `dbo.lookup_values`, but no authoritative Code/Value rows exist; unresolved and not inserted. |
| `/asset-master` | `AssetMaster` page consumes the active-code services | `AssetController` exposes `/api/asset/class-codes/active`, `/make-codes/active`, `/type-codes/active`, and `/model-codes/active` | Dedicated tables use `Code` as the stable key, `Description` as the English display value, and `IsActive`. Eleven migration/configuration rows and the confirmed `LAP-000001` mapping are already-present live evidence only; the pending SQL retains asset schema/FK preflight without asset inserts. |
| `/gl-master` | `src/pages/GLMaster.tsx` (`GLMaster`), `glService.getPaged`, `getById`, `getTree`, `getCompleteness`, and lifecycle methods | `Finnova.AccountsService/Controllers/GLController.cs`: `GetPaged` → `GetGLAccountsPagedQuery`, `GetById` → `GetGLAccountByIdQuery`, `GetTree` → `GetGLTreeQuery`, `GetCompleteness` → `GetSystemGLCompletenessQuery` | Dedicated `dbo.gl_accounts` master. The inspected table was empty and no authoritative production seed rows exist; no row inserted. |
| `/courts`, `/courts/new`, `/courts/edit/:id` | `src/pages/CourtMaster.tsx` (`CourtMaster`), `src/pages/CourtForm.tsx` (`CourtForm`), `courtService.getPaged`, `getById`, `create`, `update`, `setActive`, `getAuditTrail` | `Finnova.SystemAdminService/Controllers/CourtController.cs`: `GetPaged` → `GetCourtsPagedQuery`, `GetById` → `GetCourtByIdQuery`, plus create/update/active/audit commands/queries | Dedicated `dbo.courts` entity with enum-backed court type. The inspected table was empty and no authoritative production seed rows exist; no row inserted. |
| `/entities`, `/entities/new`, `/entities/edit/:id` | `src/pages/EntityMaster.tsx` (`EntityMaster`), `src/pages/EntityForm.tsx` (`EntityForm`), `entityService.getPaged`, `getById`, `create`, `update`, `setActive`, `getAuditTrail` | `Finnova.SystemAdminService/Controllers/EntityController.cs`: `GetPaged` → `GetEntitiesPagedQuery`, `GetById` → `GetEntityByIdQuery`, plus create/update/active/audit commands/queries | Dedicated `dbo.entities` / `EntityMaster` entity and document references. The inspected table was empty and no authoritative production seed rows exist; no row inserted. |
| `/drawee-banks`, `/drawee-banks/new`, `/drawee-banks/edit/:id` | `src/pages/DraweeBankMaster.tsx` (`DraweeBankMaster`), `src/pages/DraweeBankForm.tsx` (`DraweeBankForm`), `draweeBankService.getPaged`, `create`, `update`, `getChallanRules`, `createChallanRule`, `updateChallanRule`, `getAuditTrail` | `Finnova.SystemAdminService/Controllers/DraweeBankController.cs`: `GetPaged` → `GetDraweeBanksPagedQuery`, `GetChallanRules` → `GetChallanRulesByBankIdQuery`, plus bank/rule commands and audit query | Dedicated `dbo.drawee_banks` and `dbo.drawee_branches`. Both inspected tables were empty and no authoritative production seed rows exist; no row inserted. |

### Customer onboarding

| Screen or route | UI/backend usage | Module/type or dedicated source | Authority status |
|---|---|---|---|
| `/customer-onboarding`, `/customer-onboarding/:customerCode`, `/customer-onboarding/:customerCode/view` | `CustomerOnboardingController`, `CustomerLookupTypes`, `CustomerMasterReferenceValidator` | Group, Industry, Constitution, Title, Marital Status, Customer Business Type/Sub-Type, Industry Sector, Sub-Sector, Track Type, and Entity Role are intended customer references. Most type names remain `RESOLVE` markers. | **Unresolved.** No production Code/Value catalog exists. Test-created lookup rows are not deployment authority. |
| Same routes | Customer nationality reference resolver | Dedicated `dbo.nationalities`. | **Unresolved.** The table is empty and no authoritative India-only seed list exists. |
| Same routes | Customer posting group/GL, applicable documents, bank account fields | GL, document, customer bank-account, and document master entities. | No authoritative missing rows found. |
| Same routes | Frontend calls `/customer-onboarding/catalog` | `CustomerOnboardingController` has no catalog action in the inspected API. | Integration gap, not a reason to invent seed values. |

`Customer MARITAL_STATUS` is kept separate from `Origination/MARITAL_STATUS`; reusing the Origination scope requires product confirmation.

### Receipt processing and receipt screens

| Screen or route | UI/backend usage | Module/type or dedicated source | Authority status |
|---|---|---|---|
| `/receipts/new`, `/receipts` | `ReceiptProcessing.tsx` and `ReceiptsController.LinesOfBusiness` | LOB from `dbo.lines_of_business`. | The three confirmed LOB rows already exist; no LOB row remains in executable seed data. |
| Same routes | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ReceiptProcessing.tsx` branch reference and receipt validation; `ReceiptsController` reference actions | `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs` (`GetActiveBranchAsync`); `Finnova.Service/Receipts/Commands/CreateReceipt/CreateReceiptCommandHandler.cs` | Active level-5 branches come from `dbo.locations`, not `dbo.lookup_values`. | Location catalog unresolved; no rows inserted. |
| Same routes | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ReceiptProcessing.tsx` marketing-officer reference; `ReceiptsController` action `MarketingOfficers` | `Finnova.AccountsService/Controllers/ReceiptsController.cs`; `Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs` (`GetReceiptOfficersQuery`); `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs` (`GetActiveOfficersAsync`) | Active officers come from `UserAccounts`, not a lookup catalog. | No authoritative user rows were found for deployment seeding. |
| Same routes | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ReceiptProcessing.tsx` receipt reference calls; `ReceiptsController` actions `DraweeBanks`, `DraweeBranches`, `Components`, and `BankAccounts` | `Finnova.AccountsService/Controllers/ReceiptsController.cs`; `Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs` (`GetReceiptDraweeBanksQuery`, `GetReceiptDraweeBranchesQuery`, `GetReceiptComponentsQuery`, `GetReceiptBankAccountsQuery`); `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs` (`GetActiveComponentsAsync`, `GetActiveDraweeBanksAsync`, `GetDraweeBranchesAsync`, `GetActiveFaBankAccountsAsync`) | Receipt components read active `Receipts/RECEIPT_COMPONENT` Code/Value rows from `dbo.lookup_values`; banks, branches, and FA accounts read their dedicated tables. | Components remain unresolved because `INSTALLMENT_INFLOW` and `ODI` occur only in `Finnova.Tests/Receipts/ReceiptTestData.cs`. Dedicated bank/branch/account tables were empty in the inspected catalog. No rows are inserted. |
| Same routes | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ReceiptProcessing.tsx` customer and contract reference calls; `ReceiptsController` actions `Customers` and `Contracts` | `Finnova.AccountsService/Controllers/ReceiptsController.cs`; `Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs` (`SearchReceiptCustomersQuery`, `GetReceiptCustomerQuery`, `GetReceiptContractsQuery`); `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs` (`SearchActiveCustomersAsync`, `GetActiveCustomerByCodeAsync`, `GetLiveContractsOfCustomerAsync`) | Active customers come from `Customers`; live customer contracts come from `LoanAccounts`, not `dbo.lookup_values`. | No authoritative deployment rows were found in the inspected catalog. |
| Same routes | Receipt form fields | Static English values: Receipt Type Temporary/Regular/Third-Party; Mode Cash/Cheque/Bank Transfer; Receipt From Customer/Guarantor/Third Party. The code catalog contains Note 500, Note 200, Note 100, Note 50, Note 20, Note 10, Coin 10, Coin 5, Coin 2, Coin 1, and Coin 0.50 (50 paise). | Static/code behavior, not `dbo.lookup_values`; not seeded. |
| `/receipts/authorization`, `/receipt-appropriation/:receiptId` | Authorization and appropriation services | Existing receipt/loan transaction data and rule keys. | No confirmed missing lookup rows found. |

### Challan and collection screens

| Screen or route | UI/backend usage | Source and storage | Authority status |
|---|---|---|---|
| `/collections/challan-generation`, `/collections/challan-generation/view/:challanId` | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ChallanGeneration.tsx` (`ChallanGeneration`) uses receipt-reference selections and the Receipt Type/Instrument Type filters | `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs` (`GetActiveBranchAsync`, `GetActiveFaBankAccountAsync`, `GetActiveDraweeBankAsync`); `Finnova.Repository/Repositories/ChallanRuleSetRepository.cs` (`GetActiveForResolutionAsync`); `Finnova.Service/ChallanRuleSet/ChallanRoutingResolverService.cs` (`ResolveAsync`) | Branches, deposit accounts, and drawee banks use dedicated tables; active rule sets resolve by LOB, branch, deposit account, and date. Receipt Type `All/Cash/Cheque/PDC` and Instrument Type `All/Local/Outstation/DD` are UI filters, not confirmed lookup rows. | LOB rows already exist. Branch, bank-account, drawee-bank, and rule-set catalogs have no complete authoritative missing seed set. No generic lookup rows are inserted. |
| `/system-admin/challan-rule-sets`, `/system-admin/challan-rule-sets/new`, `/system-admin/challan-rule-sets/edit/:id` | Challan rule-set pages | `Finnova.SystemAdminService/Controllers/ChallanRuleSetController.cs`; `Finnova.Repository/Repositories/ChallanRuleSetRepository.cs` (`GetActiveForResolutionAsync`) | Rule keys and dedicated bank/LOB references, not generic lookup rows. | No additional confirmed lookup rows found. |
| Same routes | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ChallanGeneration.tsx` (`ChallanGeneration`) filter controls | The UI filter values are local Receipt Type `All/Cash/Cheque/PDC` and Instrument Type `All/Local/Outstation/DD`; no backend lookup query or confirmed catalog defines them. | Static UI values are not seeded; product confirmation is required before persisting them as lookup data. |

### Other routed screens inspected

These routes were also traced for lookup-service and dropdown API usage. Their source symbols, backend evidence, and seed result are explicit below:

| Route(s) | Frontend source/symbol | Backend source/symbol | Seed result |
|---|---|---|---|
| `/`, `/dashboard` | `src/App.tsx` route elements; `Dashboard`/layout components | Host/layout endpoints only; no lookup query or master-data adapter | No lookup-backed seed row found. |
| `/identity-verification` | `src/pages/IdentityVerification.tsx`, `identityVerificationService` | Identity-verification controller/query pipeline; protected-document and verification records | Transactional verification data, not a lookup catalog; no row inserted. |
| `/demand-processing/run`, `/demand-processing/output`, `/demand-processing/spooling` | Frontend route components `DemandRun`, `DemandGenerationOutput`, and `DemandSpooling` and the demand service calls | `Finnova.AccountsService/Controllers/DemandProcessingController.cs` (`Start`, `GetRun`, `History`, `Rows`); `Finnova.Data.Seeder/DemandSample/SampleDataCatalog.cs` (`LookupRows`); `SampleDataSeeder.cs`; `SampleOwnershipStore.cs`; demand-processing handlers | Sample lookup rows and `SAMPLE_OWNERSHIP` runtime metadata are sample fixtures used by the seeder, not a production lookup catalog. | No production seed row is retained. |
| `/locations`, `/locations/new` | `LocationMaster`, `LocationForm`, `locationService.getTree/getByLevel/create/delete` | `LocationsController.GetTree/GetByLevel/Create/Delete`; `GetLocationTreeQuery`, `GetLocationsByLevelQuery`, `CreateLocationCommand`, `DeleteLocationCommand` | Dedicated location catalog is unresolved because the 13-row repository configuration conflicts with the 21-row live catalog; no rows inserted. |
| `/nationalities`, `/nationalities/new`, `/nationalities/edit/:id` | `NationalityMaster`, `NationalityForm`, `nationalityService.getPaged/create/updateName/getAuditTrail` | `NationalityController.GetPaged/Create/Update/GetAuditTrail`; `GetNationalitiesPagedQuery`, `CreateNationalityCommand`, `UpdateNationalityNameCommand`, `GetNationalityAuditTrailQuery` | `dbo.nationalities` is empty and has no authoritative India-only seed list; no row inserted. |
| `/org-hierarchy`, `/org-hierarchy/new`, `/org-hierarchy/edit/:id` | `OrgHierarchyMaster`, `OrgHierarchyForm` | `OrganizationHierarchyController.GetPaged/GetOrganizationNodeTree/GetOrganizationNodeChildren`; `GetOrganizationNodesPagedQuery`, `GetHierarchyTreeQuery`, `GetNodeChildrenQuery` | Dedicated hierarchy data, not a confirmed generic lookup; no authoritative missing seed row. |
| `/organizations` | `OrganizationForm`, `organizationService.getCurrent/getById/create/update` | `OrganizationsController.GetCurrent/GetById/Create/Update`; `GetCurrentOrganizationQuery`, `GetOrganizationByIdQuery` | Dedicated organization master; no authoritative missing production row or generic lookup. |
| `/dcn`, `/dcn/new`, `/dcn/edit/:id` | `DcnMaster`, `DcnForm`, `dcnService.getPaged/getById/create/update/setActive/issue/getAuditTrail` | `DocumentNumberControlController.GetPaged/GetById/Issue`; `GetNumberingSchemesPagedQuery`, `GetNumberingSchemeByIdQuery`, `IssueNumberCommand` | Numbering schemes and sequence state, not generic lookup data; no row inserted. |
| `/document-master` | `DocumentMaster`, `DocumentFormDialog` | `DocumentPortAdapters.LookupValidationAdapter` | Four intended document lookup types remain unresolved; no rows inserted. |
| `/asset-master` | Asset page and active code-list calls | `AssetController` active class/make/type/model endpoints | Eleven asset code rows and one asset mapping are confirmed already present and removed from executable seed data. The SQL retains only schema/FK preflight for `dbo.assets`; no asset row is pending. |
| `/gl-master` | `GLMaster`, `glService` | `GLController.GetPaged/GetById/GetTree/GetCompleteness`; `GetGLAccountsPagedQuery`, `GetGLAccountByIdQuery`, `GetGLTreeQuery`, `GetSystemGLCompletenessQuery` | `dbo.gl_accounts` was empty with no authoritative production seed rows; no row inserted. |
| `/courts`, `/courts/new`, `/courts/edit/:id` | `CourtMaster`, `CourtForm`, `courtService.getPaged/getById/create/update/setActive/getAuditTrail` | `CourtController.GetPaged/GetById`; `GetCourtsPagedQuery`, `GetCourtByIdQuery` | `dbo.courts` was empty with no authoritative production seed rows; no row inserted. |
| `/entities`, `/entities/new`, `/entities/edit/:id` | `EntityMaster`, `EntityForm`, `entityService.getPaged/getById/create/update/setActive/getAuditTrail` | `EntityController.GetPaged/GetById`; `GetEntitiesPagedQuery`, `GetEntityByIdQuery` | `dbo.entities` was empty with no authoritative production seed rows; no row inserted. |
| `/drawee-banks`, `/drawee-banks/new`, `/drawee-banks/edit/:id` | `DraweeBankMaster`, `DraweeBankForm`, `draweeBankService.getPaged/create/update/getChallanRules/createChallanRule/updateChallanRule/getAuditTrail` | `DraweeBankController.GetPaged/GetChallanRules`; `GetDraweeBanksPagedQuery`, `GetChallanRulesByBankIdQuery` | `dbo.drawee_banks` and `dbo.drawee_branches` were empty with no authoritative production seed rows; no row inserted. |

Demand Processing sample lookup rows and `SAMPLE_OWNERSHIP` runtime ownership metadata are deliberately not production seed data.

## Researched generic lookup rows

The following table preserves the full researched catalog and source authority. Only the first row is retained as executable pending seed data; the six rows marked already present are documented for traceability and are intentionally absent from the active SQL.

| Module | LookupType | Code | Value | DisplayOrder | IsActive | IsSystemLocked | Source evidence |
|---|---|---|---|---:|---:|---:|---|
| `ApplicationProcessing` | `View` | `VIEW` | `View` | 1 | 1 | 0 | Existing requested row in this task and the original script. Story authority only; absent from migration and live catalog. |
| `SystemAdmin` | `SYS_TXN_TYPE` | `DEBIT` | `Debit` | 1 | 1 | 1 | `Finnova.Repository/Configuration/LookupValueConfiguration.cs`; migration `20260923135704_AddLookupValues`. |
| `SystemAdmin` | `SYS_TXN_TYPE` | `CREDIT` | `Credit` | 2 | 1 | 1 | Same configuration and migration. |
| `Origination` | `MARITAL_STATUS` | `SIN` | `Single` | 1 | 1 | 0 | Same configuration and migration. |
| `Origination` | `MARITAL_STATUS` | `MAR` | `Married` | 2 | 1 | 0 | Same configuration and migration. |
| `Origination` | `MARITAL_STATUS` | `DIV` | `Divorced` | 3 | 1 | 0 | Same configuration and migration. |
| `Origination` | `MARITAL_STATUS` | `LT` | `Living Together` | 4 | 1 | 0 | Read-only inspection of `DESKTOP-NA7T2EQ/Finnova`; absent from historical migration. |

The script does not insert guessed Product, Scheme, Customer, Receipt Component, Document, Demand, or Nationality values.

## Dedicated master tables and confirmed rows

### Lines of Business

Source: `Finnova.Repository/Configuration/LineOfBusinessConfiguration.cs`, migration `20261005025155_AddLineOfBusinessAndFkNormalization.cs`, `LineOfBusinessCatalog.cs`, and the application, receipt, challan, and user-management reference adapters.

| Id | LOB_Name | LOB_Description | IsActive |
|---|---|---|---:|
| `00000000-0000-0000-0002-000000000001` | Retail Lending | Loans and credit products for individual retail customers. | 1 |
| `00000000-0000-0000-0002-000000000002` | Corporate Lending | Credit facilities for corporate and business customers. | 1 |
| `00000000-0000-0000-0002-000000000003` | Leasing | Asset leasing and hire-purchase finance. | 1 |

The API filters `IsActive = 1` and orders by `LOB_Name`. `LOB_Name` is unique; this is not a `dbo.lookup_values` scope.

### Asset code masters

Source: `ClassCodeConfiguration.cs`, `MakeCodeConfiguration.cs`, `TypeCodeConfiguration.cs`, `ModelCodeConfiguration.cs`, migration `20261010161544_AddAssetMigrations.cs`, and `AssetController` active-code endpoints. Each table has `Id`, unique `Code`, `Description`, `IsActive`, `CreatedAt`, and `UpdatedAt`.

| Table | Id | Code | Description | IsActive |
|---|---|---|---|---:|
| `dbo.class_codes` | `00000000-0000-0000-00a1-000000000001` | LAP | Laptops & Computers | 1 |
| `dbo.class_codes` | `00000000-0000-0000-00a1-000000000002` | FUR | Furniture & Fixtures | 1 |
| `dbo.class_codes` | `00000000-0000-0000-00a1-000000000003` | VEH | Vehicles | 1 |
| `dbo.make_codes` | `00000000-0000-0000-00a2-000000000001` | DEL | Dell | 1 |
| `dbo.make_codes` | `00000000-0000-0000-00a2-000000000002` | HP | HP | 1 |
| `dbo.make_codes` | `00000000-0000-0000-00a2-000000000003` | TAT | Tata | 1 |
| `dbo.type_codes` | `00000000-0000-0000-00a3-000000000001` | HW | Hardware | 1 |
| `dbo.type_codes` | `00000000-0000-0000-00a3-000000000002` | OFF | Office Equipment | 1 |
| `dbo.type_codes` | `00000000-0000-0000-00a3-000000000003` | TRN | Transport | 1 |
| `dbo.model_codes` | `00000000-0000-0000-00a4-000000000001` | MDL1 | Model 2024 Series | 1 |
| `dbo.model_codes` | `00000000-0000-0000-00a4-000000000002` | MDL2 | Model 2023 Series | 1 |

The `/asset-master` screen reads these through `/api/asset/{class-codes,make-codes,type-codes,model-codes}/active`. These dedicated rows are already present and are not executable seed data. The active SQL uses the dedicated field names only in its schema/FK preflight, not in a pending insert.

### Asset mapping

The migration and `AssetConfiguration.cs` provide one confirmed row in `dbo.assets`:

| Id | AssetCode | Description | Class | Type | Make | Model | Book depreciation | Stock depreciation | Guideline limit | Active |
|---|---|---|---|---|---|---|---|---|---:|---:|
| `00000000-0000-0000-00a5-000000000001` | `LAP-000001` | Standard Issue Laptop | `LAP` | `HW` | NULL | NULL | Straight Line, 25.00 | WDV, 15.00 | 60000.00 | 1 |

The mapping row was authoritative migration/configuration data with stable foreign keys, but live evidence showed it was already present. It is retained in this README as evidence only; it is not executable seed data. Its nullable Make and Model values were preserved exactly in the before/after inventory above.

### Live `dbo.assets` schema alignment

The live `dbo.assets` column names, SQL types, nullability, precision, and scale are checked against the supplied schema. The documented `nvarchar` widths are reference evidence only; the SQL does not validate `sys.columns.max_length` or use column width to reject the database:

| Column | SQL type | Nullability |
|---|---|---:|
| `Id` | `uniqueidentifier` | No |
| `AssetCode` | `nvarchar(30)` | No |
| `Description` | `nvarchar(200)` | No |
| `ClassCodeId` | `uniqueidentifier` | No |
| `TypeCodeId` | `uniqueidentifier` | No |
| `MakeCodeId` | `uniqueidentifier` | Yes |
| `ModelCodeId` | `uniqueidentifier` | Yes |
| `BookDepreciationCategory` | `nvarchar(50)` | No |
| `BookDepreciationRate` | `decimal(5,2)` | No |
| `StockDepreciationCategory` | `nvarchar(50)` | No |
| `StockDepreciationRate` | `decimal(5,2)` | No |
| `GuidelineLimit` | `decimal(18,2)` | No |
| `IsActive` | `bit` | No |
| `CreatedAt` | `datetime2(7)` | No |
| `UpdatedAt` | `datetime2(7)` | No |

The preflight also requires `PK_assets (Id)`, unique `IX_assets_AssetCode (AssetCode)`, and restrictive foreign keys from `ClassCodeId`, `TypeCodeId`, `MakeCodeId`, and `ModelCodeId` to the `Id` columns of `dbo.class_codes`, `dbo.type_codes`, `dbo.make_codes`, and `dbo.model_codes`. Because the only authoritative asset row is already live, no asset insert, row conflict check, or asset postflight assertion remains.

## Repository and live-catalog evidence

The read-only inspection confirmed:

- `dbo.lookup_values` has the expected live `nvarchar` widths `Module nvarchar(100)`, `LookupType nvarchar(200)`, `Code nvarchar(100)`, and `Value nvarchar(400)`, all required, with a single-column primary key on `Id`. These widths are documented reference evidence only; the script checks column names, types, nullability, and non-width metadata but does not validate `sys.columns.max_length` or reject the database based on width. The script does not require or create a database unique constraint/index on `(Module, LookupType, Code)`.
- The live lookup catalog has exactly the six historical/live Origination/SystemAdmin rows described above. The requested ApplicationProcessing row was absent.
- `dbo.lines_of_business` has the expected `Id`, `LOB_Name`, `LOB_Description`, `IsActive`, `CreatedAt`, and `UpdatedAt` fields, with primary key `Id` and unique `LOB_Name`; the three migration rows were present.
- The four asset code tables contain the six-column shape and unique `Code` key established by `20261010161544_AddAssetMigrations`; the repository migration/configuration defines all 11 rows.
- `dbo.assets` contains the migration-defined asset shape, unique `AssetCode`, and one authoritative mapping row in repository configuration/migration. The pending-only script validates the supplied live `dbo.assets` schema and its four restrictive foreign keys, but does not seed or assert the already-present asset mapping.
- `dbo.programs` already contains the nine configured screen-program rows.
- `dbo.nationalities`, `drawee_banks`, `drawee_branches`, `fa_bank_accounts`, `Customers`, `gl_accounts`, `courts`, and `entities` had no authoritative missing production rows in the inspected catalog.
- `dbo.locations` contains 21 live rows while the historical repository location configuration contains 13. Their stable IDs/parents cannot be safely reconstructed from the screen inventory alone.

## Unresolved catalog report

The following scopes remain intentionally unresolved and are reported by the SQL result set. They are not represented by guessed rows or silent placeholders.

| Scope | Why product/catalog confirmation is needed |
|---|---|
| `ApplicationProcessing/REPAYMENT_FREQUENCY` | `Finnova.Models/Domain/Enums/RepaymentFrequency.cs` and `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ApplicationProcessing.tsx` define Monthly, Quarterly, Half-Yearly, and Annual as enum/UI values. No confirmed generic lookup storage exists; no seed row is retained and product confirmation is required before changing the model. |
| `Receipts/RECEIPT_TYPE_MODE_SOURCE` | `Finnova.Models/Domain/Enums/ReceiptEnums.cs` and `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ReceiptProcessing.tsx` define Temporary/Regular/ThirdParty, Cash/Cheque/BankTransfer, and Customer/Guarantor/ThirdParty. These are enum/UI values, not confirmed `dbo.lookup_values` rows; no seed row is retained. |
| `Receipts/CASH_DENOMINATION` | `Finnova.Models/Domain/Receipts/CashDenominationCatalog.cs`, `Finnova.Service/Receipts/Queries/ReceiptReferenceQueries.cs` (`GetCashDenominationsQuery`), and `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ReceiptProcessing.tsx` define the Indian denomination list. It is a code catalog, not confirmed generic lookup storage; no seed row is retained. |
| `Collections/CHALLAN_FILTERS` | `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ChallanGeneration.tsx` (`ChallanGeneration`) defines Receipt Type All/Cash/Cheque/PDC and Instrument Type All/Local/Outstation/DD as UI filters. No confirmed backend lookup catalog defines them; no seed row is retained and product confirmation is required before persisting them as lookups. |
| `ApplicationProcessing/PRODUCT` | Dropdown and validator require it, but no authoritative Code/Value catalog exists. |
| `ApplicationProcessing/SCHEME` | Dropdown and validator require it, but no authoritative Code/Value catalog exists. |
| `SystemAdmin/DOC_CATEGORY`, `APPLICABLE_ENTITY`, `CONSTITUTION`, `VALIDATION_ENGINE` | Backend adapter names the types, but no Code/Value source exists. |
| Customer Group, Industry, Constitution, Title, business type/subtype, Industry Sector, Sub-Sector, Track Type, Entity Role | Customer lookup type definitions contain unresolved markers or no production catalog. |
| Customer `MARITAL_STATUS` | Reuse of Origination values needs explicit confirmation. |
| Customer Nationality | Dedicated table is empty and no authoritative India-only list exists. |
| `Receipts/RECEIPT_COMPONENT` | Only test fixture values `INSTALLMENT_INFLOW` and `ODI` were found. |
| `Receipts/DRAWEY_BANK_AND_BRANCH` | Dedicated `dbo.drawee_banks` and `dbo.drawee_branches` were empty and have no authoritative production seed rows. |
| `Receipts/FA_BANK_ACCOUNT` | Dedicated `dbo.fa_bank_accounts` was empty and has no authoritative production seed rows. |
| Demand Processing lookup/sample scopes | Sample data and `SAMPLE_OWNERSHIP` are not production catalog authority. |
| `Collections/CHALLAN_REFERENCE_DATA` | Dedicated location, FA account, drawee bank, and rule-set references have no complete authoritative missing seed set. |
| Locations and branch hierarchy | Historical and live catalogs differ in row count and stable identity/parent data. |
| Programs | No seed needed: all nine authoritative rows already exist. The script does not touch role assignments. |
| User designation/department and role-center catalogs | Code/sample catalogs, not authoritative database lookup rows. |
| Drawee banks, FA bank accounts, customers, GL accounts, courts, entities | Dedicated tables were empty and no production seed authority was found. |

## Preflight, conflict safety, and postflight

The executable script:

1. Requires server `DESKTOP-NA7T2EQ` and database `Finnova`.
2. Requires the inspected `dbo.lookup_values` column names, SQL types, nullability, non-width metadata, and single-column `Id` primary key. Documented string widths are reference evidence only and are not used as a rejection condition.
3. Validates the supplied live `dbo.assets` column names, SQL types, nullability, precision/scale, `Id` primary key, unique `AssetCode`, and restrictive foreign keys to the four asset code masters. The displayed `nvarchar` widths are reference evidence only and are not validated or used to reject the database. This is schema/dependency preflight only; no asset row is pending.
4. Validates the one-row pending dataset for duplicate natural keys and rejects any duplicate natural keys already present.
5. Takes a table-level serializable lock on `dbo.lookup_values` for the execution. The lookup conflict check and insert retain `UPDLOCK, HOLDLOCK` and use the table lock because natural-key range locking cannot rely on a missing composite index.
6. Rejects the pending lookup row if an existing row with the same natural key has a different `Value`, `DisplayOrder`, `IsActive`, or `IsSystemLocked`.
7. Inserts only the missing `ApplicationProcessing / View / VIEW / View` row. It never deletes rows and does not silently reconcile a conflict.
8. Runs inside `XACT_ABORT` and an explicit `TRY`/`CATCH` transaction. Any preflight, insert, or postflight error rolls back the transaction.
9. Asserts the retained pending row exists exactly once with every expected catalog field before committing.
10. Returns result sets for the pending lookup row and unresolved scopes. Already-present LOB and asset rows have no executable result or postflight section.

The script does not assign roles or permissions. Application roles, program access, user accounts, and role-center mappings remain out of scope.

## Exact execution commands

The commands below are documented for the operator who later chooses to run the script. They were **not run during this research**.

### sqlcmd from the repository root

Run from `e:\Finnova\Finnova-API` with Windows authentication:

```powershell
sqlcmd.exe -S "DESKTOP-NA7T2EQ" -d "Finnova" -E -b -i "e:\Finnova\Finnova-API\.agents\tasks\application-processing-lookup-data\seed-application-processing-view.sql"
```

`-b` makes `sqlcmd` return a failure exit code when the script raises an error. Review every result set and the Messages output.

### SSMS

1. Connect to server `DESKTOP-NA7T2EQ` and database `Finnova` with the intended Windows account.
2. Open `e:\Finnova\Finnova-API\.agents\tasks\application-processing-lookup-data\seed-application-processing-view.sql`.
3. Confirm the database selector is `Finnova`.
4. Execute the complete file and review the Messages tab and all result sets.
5. Any preflight or postflight error rolls back the transaction.

Alternatively, with SQLCMD Mode enabled in an SSMS query window:

```sql
:r e:\Finnova\Finnova-API\.agents\tasks\application-processing-lookup-data\seed-application-processing-view.sql
```

## Work performed and non-actions

The research validated the prior frontend and backend/database reports against repository configuration, migrations, controllers, repositories, and asset master source files. Only these two task deliverables were changed:

- `.agents/tasks/application-processing-lookup-data/seed-application-processing-view.sql`
- `.agents/tasks/application-processing-lookup-data/README.md`

The script was researched but not executed. No database writes occurred. No application source, frontend source, migration, specification, test, or unrelated task file was changed. No build, test, staging, commit, or push was performed.
