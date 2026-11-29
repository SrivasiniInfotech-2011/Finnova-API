# Implementation Plan

## Baseline and protection rules

This plan was prepared before source or specification edits. The implementation must preserve all working-tree changes listed below. It must not use reset, clean, force push, broad cleanup, or modify any `requirements.md`, `design.md`, `tasks.md`, or `.config.kiro` file.

| Repository | Branch | Baseline HEAD | Baseline subject |
|---|---|---|---|
| `e:\Finnova\Finnova-API` | `main` | `a181cde363fe4717ce940ebf8b9779271869822f` | `Receipt Processing` |
| `E:\Finnova\Finnova-UI\Finnova-UI` | `main` | `866e43e0da1a1abee8fc279af605983e9cabf4e0` | `feat: Implement receipt appropriation services with mock and real implementations` |

### Pre-existing backend working-tree changes

These existed before this task and belong to the implementation boundary. Keep their intent and integrate them rather than reverting them:

- Modified: `Finnova.Models/Domain/Entities/Receipt.cs`
- Modified: `Finnova.Models/Domain/Entities/ReceiptAuthorizationEntities.cs`
- Modified: `Finnova.Repository/Interfaces/IApplicationUnitOfWork.cs`
- Modified: `Finnova.Service/DependencyInjection.cs`
- Untracked: `Finnova.AccountsService/Controllers/ReceiptAuthorizationController.cs`
- Untracked: `Finnova.Models/Contracts/ReceiptAuthorization/ReceiptAuthorizationContracts.cs`
- Untracked: `Finnova.Models/Domain/Exceptions/ReceiptAuthorizationExceptions.cs`
- Untracked: `Finnova.Repository/Configuration/ReceiptAuthorizationConfiguration.cs`
- Untracked: `Finnova.Repository/Interfaces/IReceiptAuthorizationRepositories.cs`
- Untracked: `Finnova.Repository/ReceiptAuthorization/Adapters/ApprovedJveInboxAdapter.c`
- Untracked: `Finnova.Repository/Repositories/ReceiptAuthorizationRepositories.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Commands/ReceiptAuthorizationCommands.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Domain/InterBranchContractValidator.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Domain/ReceiptAuthorizationPayloadHasher.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Domain/ReceiptAuthorizationRules.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Domain/ReceiptBranchRules.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Handlers/ReceiptAuthorizationHandlers.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Mappers/ReceiptAuthorizationMapper.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Ports/ReceiptAuthorizationAdapters.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Ports/ReceiptAuthorizationPorts.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Queries/ReceiptAuthorizationQueries.cs`
- Untracked: `Finnova.Service/ReceiptAuthorization/Validators/ReceiptAuthorizationValidators.cs`

The authorization files are not complete: for example, the handler and repository implementation currently contain only empty stubs, while the controller and contracts already exist. The `.c` suffix on `ApprovedJveInboxAdapter.c` is a source-file defect to resolve without losing its contents.

### Pre-existing frontend working-tree changes

- Modified: `src/services/index.ts`
- Modified: `src/services/interfaces/index.ts`
- Untracked: `src/services/interfaces/receiptAuthorization.interface.ts`
- Untracked: `src/services/mock/receiptAuthorization.mock.ts,` (the trailing comma is part of the filename and must be corrected without losing the file contents)
- Untracked: `src/services/models/receiptAuthorization.models.ts`
- Untracked: `src/services/real/receiptAuthorization.real.ts`
- Untracked: `src/services/receiptAuthorization.service.ts`

### Protected task-document hashes captured before work

- `.kiro/specs/receipt-processing/tasks.md`: `C6CDA363FD15E8045394BA4D9B8AE8E721CC66E4509322B725614641D0F651F2`
- `.kiro/specs/receipt-processing-controls/tasks.md`: `628C53FFDC12B39A822FE88161D8B9FED7EE86C0E3B87FCC65D1A7070A1316EC`
- `.kiro/specs/receipt-authorization-inter-branch-accounting/tasks.md`: `D916F667A0EDDFE4F7854AB4094AF19AA56CD4EEDEEEA3F5406BC8EEA8846A8B`
- `.kiro/specs/receipt-appropriation-engine/tasks.md`: `F141D18900675BA21671E56FC6833731F239E42C8A609025AC9134B117AFABCA`

All checklist entries in the four supplied task documents are still `[ ]`; none is marked complete. Source inspection shows that much of FINNOVA-61 and FINNOVA-62 is already present in the backend and UI despite the unchecked documents, while FINNOVA-63 is a partial, dirty-tree implementation and FINNOVA-64 is absent. The implementation must verify every existing item instead of assuming an unchecked line means the file is missing.

## Findings, dependencies, and decisions

- The authoritative receipt aggregate is `Finnova.Models/Domain/Entities/Receipt.cs` with `DocNo`, `ReceiptType`, `Status`, `BranchId`, `RowVersion`, and receipt child collections. Do not introduce the control task document's guessed `DocumentNumber`/`CollectionBranchId` receipt or a second receipt table. Bind control and authorization code to the actual names.
- The existing receipt persistence and gateway foundations are real: `Finnova.Repository/Configuration/ReceiptConfiguration.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.*`, `Finnova.AccountsService/Controllers/ReceiptsController.cs`, and the existing `ua-receipts-alias-*` routes. Extend them only where the final contracts require it.
- The existing JVE entity is `Finnova.Models/Domain/JvPostingInbox.cs`, with `RequestId`, `RawPayload`, `PayloadHash`, `CompanyId`, `BranchId`, `ValueDate`, `CurrencyCode`, `Status`, and `JournalId`. Authorization must use this inbox boundary and must not create a journal or duplicate inbox model.
- `LoanAccount` has `BranchId`/`BranchCode`, and `AppropriationLogic` has an existing rule resolver, but no production implementation was found for `IReceiptWorkflowRulePort`, `IReceiptAccountBranchPort`, `IInterBranchConfigurationPort`, `IPendingDuePort`, or `IAdvanceAccountPort`. No authoritative pending-due ledger or Advance Account entity was found. These are genuine external dependency gates. Do not invent local due, branch-configuration, rule, or advance tables. Keep missing adapters fail-closed with typed 503 errors and record the exact blocker in verification evidence unless the owning contract is discovered during implementation.
- `ReceiptAppropriationAdapterRegistration.AddReceiptAppropriationAdapters` intentionally throws today. It must be replaced only with concrete adapters backed by authoritative owners. Test doubles belong only in test hosts.
- `IApplicationUnitOfWork` already has a dirty-tree signature change to `IDbContextTransaction`, but `Finnova.Repository/Repositories/ApplicationUnitOfWork.cs` still returns `IAsyncDisposable`. Reconcile both sides and preserve transaction ownership by handlers.
- The shared UI axios client and `/receipts` base convention already exist in `src/services/real/receipt.real.ts`; all new UI service code must reuse them. The UI already uses React hooks, MUI, React Router, and Vitest/jsdom. No Redux, RxJS, second axios client, RTL support, or localization scaffolding is allowed.
- The controls task's item 13.1 asks to modify its own `tasks.md`; that conflicts with the explicit user instruction. Treat that item as deliberately not applicable and leave the file byte-for-byte unchanged. The same protection applies to all four task documents and all spec/config files.

## Ordered implementation plan

- [ ] 1. Reconcile the baseline and establish a safe working copy without touching specs.
      Confirm the two branches/HEADs and dirty-file lists above, preserve the existing authorization and UI changes, and correct only filename/compile defects needed to load those existing changes. Confirm the receipt aggregate, JVE inbox, current migrations, `FinnovaDbContext`, application unit of work, exception middleware, role catalog, and gateway aliases before adding code.
      Files: existing files listed in the baseline sections; no spec files.
      Verify: `git status --short --untracked-files=all` shows the preserved baseline changes plus only intentional feature edits; `git diff --check` reports no whitespace errors; `Get-FileHash` for all four protected task documents still matches the four hashes above.

- [ ] 2. Complete and verify the FINNOVA-61 backend receipt slice before its dependents.
      Reconcile task items 1.1-5.1, 6.1-6.3, 7.1-7.4, 8.1-8.4, and 9.1-9.2 with the already-present enums, aggregate, audit entity, F&A bank entity, exceptions, calculators, contracts, EF configuration, repositories, mapper, command/validator/handler, queries, and reference queries. Fix defects found by compilation or tests, including amount/denomination validation, idempotency, manual/online numbering, India-only INR behavior, safe audit data, authorization policies, middleware mapping, and the existing `ReceiptsController`/gateway contract. Generate or review the receipt migration only if the current model and database provider permit it; never fabricate a migration or modify a spec.
      Files: `Finnova.Models/Domain/Enums/ReceiptEnums.cs`, `Finnova.Models/Domain/Entities/Receipt.cs`, `Finnova.Models/Domain/Entities/ReceiptAuditEntry.cs`, `Finnova.Models/Domain/Entities/FaBankAccount.cs`, `Finnova.Models/Domain/Exceptions/ReceiptExceptions.cs`, `Finnova.Models/Domain/Receipts/*.cs`, `Finnova.Models/Contracts/Receipts/ReceiptContracts.cs`, `Finnova.Repository/Configuration/ReceiptConfiguration.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IReceiptRepository.cs`, `Finnova.Repository/Repositories/ReceiptRepository.cs`, `Finnova.Repository/Repositories/ReceiptReferenceRepository.cs`, `Finnova.Repository/DependencyInjection.cs`, `Finnova.Service/Receipts/**`, `Finnova.Models/Domain/Roles/AppRoleCatalog.cs`, `Finnova.Tests/LoanAccounts/RoleSeedingAndGatewayTests.cs`, `Finnova.AccountsService/Program.cs`, `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`, `Finnova.AccountsService/Controllers/ReceiptsController.cs`, `Finnova.ApiGateway/appsettings.json`, `Finnova.Data.Seeder/docs/receipt-processing-dev-seed.sql`, and the existing receipt migration.
      Verify: `dotnet build Finnova.Backend.slnx --configuration Release`; `dotnet test Finnova.Tests/Finnova.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~Receipts`; expected result is a successful build and all receipt helper, validator, handler, and API tests pass. If migration/database access is unavailable, retain the exact command and provider error.

- [ ] 3. Complete FINNOVA-61 frontend wiring and tests before adding authorization/control screens.
      Reconcile task items 13.1-13.8, 14.1-14.3, 15.1-15.10, and 16.1-16.4 with the existing receipt model, service, mock, helpers, MUI receipt components, `ReceiptProcessing`, `ReceiptList`, `ReceiptDetailDialog`, routes, and navigation. Ensure `src/models/index.ts` exports the receipt model, imports resolve, mock and real services share the same contract, errors preserve the shared interceptor behavior, and the page handles English INR two-decimal values with no RTL attributes. Add or correct the receipt tests required by the task document.
      Files: `E:\Finnova\Finnova-UI\Finnova-UI\src\models\receipt.model.ts`, `src/models/index.ts`, `src/services/interfaces/receipt.interface.ts`, `src/services/interfaces/index.ts`, `src/services/real/receipt.real.ts`, `src/services/mock/receipt.mock.ts`, `src/services/receipt.service.ts`, `src/utils/amountInWords.ts`, `src/utils/receiptCalculator.ts`, `src/utils/receiptForm.ts`, `src/components/receipt/**`, `src/pages/ReceiptProcessing.tsx`, `src/pages/ReceiptList.tsx`, `src/App.tsx`, `src/components/Layout.tsx`, and `src/utils/*.test.ts`, `src/services/mock/receipt.mock.test.ts`, `src/pages/ReceiptProcessing.test.tsx`.
      Verify: from `E:\Finnova\Finnova-UI\Finnova-UI`, `npm test -- --run src/utils src/services/mock/receipt.mock.test.ts src/pages/ReceiptProcessing.test.tsx` and `npm run build`; expected result is no TypeScript or Vitest errors.

- [ ] 4. Finish FINNOVA-62 backend appropriation behavior around the existing ports and persistence.
      Reconcile task items 1.1-10.2 and 15.1 with the existing appropriation enums/entities/exceptions/contracts, ports, calculator, handlers, repository/configuration, controller, middleware, gateway aliases, and tests. Correct the handler's missing atomic/idempotent behavior, exact two-decimal INR arithmetic, Full Due and deterministic Vertical/Horizontal rule traversal, zero-row omission, stale receipt/due/rule/advance handling, and response mapping. Wire `ReceiptContext` to the actual receipt read path and the existing rule resolver where possible. Implement due-ledger and Advance Account adapters only if authoritative owner contracts are found; otherwise register typed fail-closed adapters instead of enabling a permissive or in-memory production path. Add the required migration generated from the actual model only after provider review.
      Files: `Finnova.Models/Domain/Enums/ReceiptAppropriationEnums.cs`, `Finnova.Models/Domain/Entities/ReceiptAppropriation.cs`, `Finnova.Models/Domain/Exceptions/ReceiptAppropriationExceptions.cs`, `Finnova.Models/Contracts/ReceiptAppropriation/ReceiptAppropriationContracts.cs`, `Finnova.Service/ReceiptAppropriation/**`, `Finnova.Repository/Configuration/ReceiptAppropriationConfigurations.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IReceiptAppropriationRepository.cs`, `Finnova.Repository/Repositories/ReceiptAppropriationRepository.cs`, `Finnova.Repository/DependencyInjection.cs`, `Finnova.AccountsService/Controllers/ReceiptAppropriationController.cs`, `Finnova.AccountsService/Program.cs`, `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`, `Finnova.ApiGateway/appsettings.json`, `Finnova.Tests/ReceiptAppropriation/**`, and the approved generated appropriation migration if a migration is possible.
      Verify: `dotnet test Finnova.Tests/Finnova.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~ReceiptAppropriation`; expected result is calculator/handler tests passing and no production adapter silently returning data. Run the host integration tests after test doubles are registered only in the test host; record the exact missing-owner blocker if live appropriation cannot run.

- [ ] 5. Complete FINNOVA-63 authorization/inter-branch accounting using the actual receipt and JVE contracts.
      First reconcile the pre-existing dirty files rather than replacing them. Complete task items 1.1-2.3, 3.1-4.2, 5.1-5.4, 6.1-6.4, 7.1-7.4, 8.1-8.3, and 9.1-9.4. Implement the missing authorization handlers, repository methods, approved JVE inbox adapter, status reconciliation, safe mapper, CAS/idempotency transaction, self-authorization check, aggregate Third-Party workflow decision, Account Branch and inter-branch validation, printing gate, and typed middleware/policy wiring. Use the existing `Receipt` field names (`DocNo`, `BranchId`, `Status`, `RowVersion`, and child lines), the existing `JvPostingInbox` fields, and the actual `IDbContextTransaction`. Keep the internal callback out of the UI gateway alias. Generate the lifecycle migration only from the confirmed model and review its SQL for receipt lifecycle columns plus the two authorization tables, without journal or duplicate JVE tables.
      Files: `Finnova.Models/Domain/Enums/ReceiptAuthorizationEnums.cs`, `Finnova.Models/Domain/Entities/ReceiptAuthorizationEntities.cs`, `Finnova.Models/Domain/Entities/Receipt.cs`, `Finnova.Models/Domain/Exceptions/ReceiptAuthorizationExceptions.cs`, `Finnova.Models/Contracts/ReceiptAuthorization/ReceiptAuthorizationContracts.cs`, `Finnova.Service/ReceiptAuthorization/Ports/**`, `Finnova.Service/ReceiptAuthorization/Domain/**`, `Finnova.Service/ReceiptAuthorization/Queries/ReceiptAuthorizationQueries.cs`, `Finnova.Service/ReceiptAuthorization/Commands/ReceiptAuthorizationCommands.cs`, `Finnova.Service/ReceiptAuthorization/Validators/ReceiptAuthorizationValidators.cs`, `Finnova.Service/ReceiptAuthorization/Handlers/ReceiptAuthorizationHandlers.cs`, `Finnova.Service/ReceiptAuthorization/Handlers/ReconcileReceiptPostingStatusHandler.cs`, `Finnova.Service/ReceiptAuthorization/Mappers/ReceiptAuthorizationMapper.cs`, `Finnova.Repository/Configuration/ReceiptAuthorizationConfiguration.cs`, `Finnova.Repository/Interfaces/IReceiptAuthorizationRepositories.cs`, `Finnova.Repository/Repositories/ReceiptAuthorizationRepositories.cs`, `Finnova.Repository/ReceiptAuthorization/Adapters/ApprovedJveInboxAdapter.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IApplicationUnitOfWork.cs`, `Finnova.Repository/Repositories/ApplicationUnitOfWork.cs`, `Finnova.Service/DependencyInjection.cs`, `Finnova.AccountsService/Program.cs`, `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`, `Finnova.AccountsService/Controllers/ReceiptAuthorizationController.cs`, `Finnova.ApiGateway/appsettings.json`, and the approved generated authorization migration.
      Verify: `dotnet build Finnova.Backend.slnx --configuration Release`; `dotnet test Finnova.Tests/Finnova.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~ReceiptAuthorization`; expected result is successful compilation and passing pure, unit, concurrency, reconciliation, API, and gateway tests. If workflow, inter-branch, print, or JVE owner adapters remain absent, verify fail-closed 503 behavior and record the exact missing interface/data source rather than claiming an end-to-end live flow.

- [ ] 6. Complete FINNOVA-64 receipt-processing controls without creating a parallel Receipt model.
      Apply task items 1.1-12.3 against the actual FINNOVA-61/63 fields. Add only control-owned fields/records (`ReceiptDocumentRetirement`, `ReceiptDuplicateCopy`, `ReceiptControlOperation`), append-only audit context, contracts, pure rules, CAS repository methods, transaction-owned service handlers, policies, controller, middleware mapping, gateway aliases, and backend tests. Use `DocNo` and the existing receipt status/authorization fields through a single compatibility mapper. Preserve cancellation document retirement, challan protection, authorized-receipt protection, accounting reversal boundary, duplicate copy sequencing, exact `DUPLICATE RECEIPT` marker, idempotency, opaque row-version handling, and safe ProblemDetails. Do not apply task 13.1 because it would modify the protected task document.
      Files: `Finnova.Models/Domain/Enums/ReceiptControlEnums.cs`, `Finnova.Models/Domain/Entities/ReceiptControlEntities.cs`, `Finnova.Models/Domain/Entities/Receipt.cs`, `Finnova.Models/Domain/Entities/ReceiptAuditEntry.cs`, `Finnova.Models/Domain/Exceptions/ReceiptControlExceptions.cs`, `Finnova.Models/Contracts/ReceiptControls/ReceiptControlContracts.cs`, `Finnova.Service/ReceiptControls/**`, `Finnova.Service/ReceiptControls/Ports/**`, `Finnova.Repository/Configuration/ReceiptControlConfiguration.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IReceiptControlRepository.cs`, `Finnova.Repository/Repositories/ReceiptControlRepository.cs`, `Finnova.Repository/DependencyInjection.cs`, `Finnova.Repository/Interfaces/IApplicationUnitOfWork.cs`, `Finnova.Repository/Repositories/ApplicationUnitOfWork.cs`, `Finnova.AccountsService/Program.cs`, `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`, `Finnova.AccountsService/Controllers/ReceiptControlsController.cs`, `Finnova.ApiGateway/appsettings.json`, `Finnova.Tests/ReceiptControls/**`, and the approved generated control migration.
      Verify: `dotnet test Finnova.Tests/Finnova.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~ReceiptControls`; expected result is rules/API/persistence/concurrency tests passing when `FINNOVA_TEST_CONNECTION` is supplied. Without that SQL Server connection, run pure/API tests and record the exact persistence blocker; do not substitute EF InMemory for relational uniqueness/transaction claims.

- [ ] 7. Complete FINNOVA-63 frontend authorization screen and service layer, preserving the dirty baseline files.
      Correct the trailing-comma mock filename, remove unused imports, and finish task items 10.1-10.4, 11.1-11.6, and 13.1-13.4. Add the authorization models, service interface, real/mock/toggle/barrel exports, status chips, line grid, audit timeline, review grid, detail/dialog/print controls, error alert, page, protected route, navigation entry, and Vitest/RTL tests. The UI must send only `ClientRequestId` and expected version/reason fields, disable duplicate decisions, preserve review state on errors, display separate authorization/posting states, show Account Branch and Same/Inter-Branch lines, and enable regular print only for a server-confirmed Posted response with journal reference.
      Files: `E:\Finnova\Finnova-UI\Finnova-UI\src\services/models/receiptAuthorization.models.ts`, `src/services/interfaces/receiptAuthorization.interface.ts`, `src/services/real/receiptAuthorization.real.ts`, `src/services/mock/receiptAuthorization.mock.ts`, `src/services/receiptAuthorization.service.ts`, `src/services/index.ts`, `src/services/interfaces/index.ts`, `src/pages/ReceiptAuthorization/**`, `src/App.tsx`, `src/components/Layout.tsx`, `src/pages/ReceiptAuthorization/ReceiptAuthorization.test.tsx`, `src/services/receiptAuthorization.service.test.ts`, `src/test/setup.ts` only if the existing setup requires it, and `package.json`/`vitest.config.ts` only if the current scripts cannot already run Vitest/jsdom.
      Verify: `npm test -- --run src/pages/ReceiptAuthorization src/services/receiptAuthorization.service.test.ts` and `npm run build`; expected result is no TypeScript errors, no unused-import failures, and all authorization UI/service tests pass.

- [ ] 8. Complete FINNOVA-62 frontend service, page, route, and tests.
      Reconcile the existing appropriation UI with task items 11.1-14.3. Ensure the real service uses the shared axios client and exact `/receipt-appropriation` routes, the mock is deterministic and idempotent, Manual clears allocations, Suggest exposes rule evidence, over-allocation and residual acceptance disable Confirm, server errors preserve state, success locks the form, and all labels are English-only with INR two-decimal formatting and no RTL attributes. Keep the existing `/receipt-appropriation/:receiptId` route but replace the demo navigation target with a real receipt callback or clearly record the dependency.
      Files: `E:\Finnova\Finnova-UI\Finnova-UI\src/models/receiptAppropriation.model.ts`, `src/services/interfaces/receiptAppropriation.interface.ts`, `src/services/real/receiptAppropriation.real.ts`, `src/services/mock/receiptAppropriation.mock.ts`, `src/services/receiptAppropriation.service.ts`, `src/components/receiptAppropriation/**`, `src/pages/ReceiptAppropriation.tsx`, `src/App.tsx`, `src/components/Layout.tsx`, `src/services/receiptAppropriation.service.test.ts`, `src/pages/ReceiptAppropriation.test.tsx`, and `src/test/receiptAppropriation.calculation.test.ts`.
      Verify: `npm test -- --run src/services/receiptAppropriation.service.test.ts src/pages/ReceiptAppropriation.test.tsx src/test/receiptAppropriation.calculation.test.ts`; expected result is all appropriation UI tests passing, followed by `npm run build`.

- [ ] 9. Complete FINNOVA-64 frontend controls and tests.
      Implement task items 10.1-10.8, 11.1-11.6, and 12.1 against the actual UI service conventions. Add the control model/interface, real/mock/toggle services, status/cancellation/duplicate-preview components, page, routes, navigation, and Vitest/RTL coverage for challan protection, authorized protection, cancellation retirement, duplicate markers, idempotency, stale versions, error-state preservation, and no RTL/non-English fields. Export through existing model/service barrels without deleting unrelated exports.
      Files: `E:\Finnova\Finnova-UI\Finnova-UI\src/models/receiptControl.model.ts`, `src/models/index.ts`, `src/services/interfaces/receiptControl.interface.ts`, `src/services/interfaces/index.ts`, `src/services/real/receiptControl.real.ts`, `src/services/mock/receiptControl.mock.ts`, `src/services/receiptControl.service.ts`, `src/services/index.ts`, `src/components/receiptControl/**`, `src/pages/ReceiptControl.tsx`, `src/App.tsx`, `src/components/Layout.tsx`, and `src/pages/ReceiptControl.test.tsx`.
      Verify: `npm test -- --run src/pages/ReceiptControl.test.tsx` and `npm run build`; expected result is the control page tests and full TypeScript/Vite build pass.

- [ ] 10. Add missing backend integration coverage and run the full verification matrix.
      Extend the existing `WebApplicationFactory<Program>` conventions with authenticated/unauthenticated/forbidden checks, JSON string-enum and decimal contracts, receipt create/list/detail, authorization decision/reconciliation/print gates, controls summary/modify/cancel/reprint, appropriation Show/Suggest/Confirm, gateway alias transforms, Authorization header forwarding, idempotency, CAS conflicts, and rollback. Register fakes only in test hosts. Run the full backend and frontend suites, and start the existing Accounts host and YARP gateway only when connection strings, JWT signing key, database, and service destinations are available.
      Files: `Finnova.Tests/Receipts/ReceiptsApiTests.cs`, `Finnova.Tests/ReceiptAuthorization/**`, `Finnova.Tests/ReceiptControls/**`, `Finnova.Tests/ReceiptAppropriation/**`, existing gateway/role tests, and only the minimum test-host support files required by the existing conventions.
      Verify: `dotnet build Finnova.Backend.slnx --configuration Release`; `dotnet test Finnova.Tests/Finnova.Tests.csproj --configuration Release --no-restore`; from `E:\Finnova\Finnova-UI\Finnova-UI`, `npm test -- --run`; `npm run build`. Record each command's exit code and output summary. Do not hide a failure behind a skipped test or a changed test expectation.

- [ ] 11. Exercise representative APIs through Accounts and gateway, then review the final diff.
      Start the Accounts service on its configured local port and the gateway on port 5000 only if the database and dependent services are available. With a test JWT carrying the existing roles, exercise unauthenticated 401 and authenticated-but-unauthorized 403 behavior, then representative receipt create/list/detail/reference calls, authorization review/authorize/reject/posting/print calls, controls summary/modify/cancel/reprint calls, and appropriation dues/suggest/confirm calls through both the Accounts route and `/api/ua/api/...` gateway alias. Capture HTTP status, safe response code/rule, response correlation ID, and representative state/amount/idempotency evidence. If SQL Server, JWT key, host process, YARP destination, or authoritative due/workflow/print/accounting adapters are unavailable, record the exact command, URL, dependency, and error instead of claiming success.
      Files: no new source file unless a test-host or launch configuration is required; never edit the four task documents.
      Verify: use PowerShell `Invoke-WebRequest`/`Invoke-RestMethod` commands saved in the execution report, plus `dotnet run --project Finnova.AccountsService --urls http://localhost:5020` and `dotnet run --project Finnova.ApiGateway --urls http://localhost:5000` only when safe and supported. Confirm `/health`, route transforms, and Authorization header behavior.

- [ ] 12. Perform the final preservation and completion review.
      Review `git diff --stat`, `git diff --name-status`, and the full diff in both repositories. Confirm no unrelated refactors, generated build artifacts, secrets, non-English data, RTL code, or accidental spec changes entered the result. Recompute the four protected task-document SHA-256 hashes and compare them with the baseline values above; verify the four files are absent from both diffs. Report unresolved external adapter/database/host blockers precisely.
      Files: both repository working trees; protected task documents are read-only.
      Verify: `git diff --check`; `git diff --name-only -- .kiro/specs/receipt-processing/tasks.md .kiro/specs/receipt-processing-controls/tasks.md .kiro/specs/receipt-authorization-inter-branch-accounting/tasks.md .kiro/specs/receipt-appropriation-engine/tasks.md` returns no paths; recompute `Get-FileHash -Algorithm SHA256` for the four task files; run `git status --short --untracked-files=all` and confirm every remaining file is intentional.

## Checklist-to-file mapping

### FINNOVA-61 receipt-processing

- `1.1-5.1`: `Finnova.Models/Domain/Enums/ReceiptEnums.cs`, `Finnova.Models/Domain/Entities/Receipt.cs`, `ReceiptAuditEntry.cs`, `FaBankAccount.cs`, `ReceiptExceptions.cs`, `Finnova.Models/Domain/Receipts/*.cs`, and `Finnova.Models/Contracts/Receipts/ReceiptContracts.cs`.
- `6.1-6.3`: `Finnova.Repository/Configuration/ReceiptConfiguration.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, and the generated `AddReceiptProcessing` migration.
- `7.1-7.4`: `Finnova.Repository/Interfaces/IReceiptRepository.cs`, `ReceiptRepository.cs`, `ReceiptReferenceRepository.cs`, and repository DI.
- `8.1-9.2`: `Finnova.Service/Receipts/**` including mapper, create command/validator/handler, queries, and reference queries.
- `10.1-10.7`: `AppRoleCatalog.cs`, role seeding test, Accounts `Program.cs`, exception middleware, `ReceiptsController.cs`, gateway appsettings, and migration/build wiring.
- `11.1`: `Finnova.Data.Seeder/docs/receipt-processing-dev-seed.sql`.
- `12.1-12.5`: `Finnova.Tests/Receipts/**` and receipt API/role tests.
- `13.1-13.8`: UI receipt model, service interface/real/mock/toggle, model/service barrels.
- `14.1-14.3`: UI amount, calculator, and form helpers.
- `15.1-15.10`: UI receipt grids/dialogs/tabs, `ReceiptProcessing.tsx`, `ReceiptList.tsx`, `App.tsx`, and `Layout.tsx`.
- `16.1-16.4`: UI helper/mock/page tests.
- `17.1`: full build/test and API verification in plan items 2, 3, 10, and 11.

### FINNOVA-62 receipt-appropriation-engine

- `1.1-3.1`: `ReceiptAppropriationEnums.cs`, `ReceiptAppropriation.cs`, `ReceiptAppropriationExceptions.cs`, and `ReceiptAppropriationContracts.cs`.
- `4.1-4.2`: `Finnova.Service/ReceiptAppropriation/Ports/**`, including the unresolved adapter registration gate.
- `5.1-6.2`: appropriation EF configurations, `FinnovaDbContext` DbSets, repository interface/implementation, and DI.
- `7.1-8.3`: `AppropriationCalculator.cs`, handlers, service DI, and repository DI.
- `9.1-9.4`: Accounts appropriation controller/policies/middleware and gateway aliases.
- `10.1-10.2`: calculator and handler tests.
- `11.1-14.3`: UI model/service/page/components/routes/navigation and Vitest/RTL tests.
- `15.1-15.2`: backend host integration tests and verification evidence; no task document edits.

### FINNOVA-63 receipt-authorization-inter-branch-accounting

- `1.1-1.4`: authorization enums/entities/Receipt lifecycle fields/exceptions.
- `2.1-2.3`: authorization contracts, ports, and fail-closed adapters.
- `3.1-3.3`: EF configurations, `FinnovaDbContext`, and generated lifecycle migration.
- `4.1-4.2`: repository interfaces and `IApplicationUnitOfWork`/implementation.
- `5.1-5.4`: authorization repositories, approved JVE inbox adapter, service DI, and host policies.
- `6.1-6.4`: authorization rules, branch rules, payload hasher, and inter-branch validator.
- `7.1-7.4`: queries, commands, validators, and handlers.
- `8.1-8.3`: reconciliation handler, mapper, and print-rule integration.
- `9.1-9.4`: controller, middleware, gateway, and host discovery wiring.
- `10.1-11.6`: UI models/services and screen components/routes/navigation.
- `12.1-12.5`: backend property/unit/API/concurrency/reconciliation/gateway tests.
- `13.1-13.4`: UI tests/setup only where needed; no new test dependencies unless current Vitest/jsdom support is insufficient.

### FINNOVA-64 receipt-processing-controls

- `1.1-3.1`: actual Receipt/audit compatibility fields, control enums/entities/exceptions/rules, and no parallel aggregate.
- `4.1-4.3`: control contracts, ports, and fail-closed adapters.
- `5.1-5.4`: control EF configurations, DbSets, UoW, and reviewed generated migration.
- `6.1-6.4`: control repository, implementation, repository DI, and service adapter DI.
- `7.1-7.4`: control commands, validators, service, and mapper.
- `8.1-8.4`: host policies, controller, middleware, and gateway routes.
- `9.1-9.3`: rules, API, persistence, and concurrency tests.
- `10.1-10.8`: UI model, interface, real/mock/toggle services, and barrels.
- `11.1-11.6`: status/cancellation/duplicate-preview components, page, routes, and navigation.
- `12.1`: UI page test.
- `13.1`: intentionally not executed because the user expressly forbids modifying any task/spec/config document.

## Expected environment blockers and assumptions

- Backend targets `net10.0` and SQL Server through `Finnova.Repository`; local builds require the installed .NET 10 SDK and restored NuGet packages.
- Backend API integration tests may require `FINNOVA_TEST_JWT_KEY`, a SQL Server connection such as `FINNOVA_TEST_CONNECTION` for relational persistence tests, and a usable test database. InMemory may be used only where the task explicitly permits it; it cannot prove relational unique indexes or transaction behavior.
- Live host/gateway checks require a valid `FinnovaConnection`, JWT issuer/audience/signing key, Accounts and gateway destinations, seeded receipt reference data, DCN schemes, roles, F&A bank rows, and authoritative workflow, account-branch, inter-branch, print, accounting, pending-due, and Advance Account adapters. Missing external owners must yield typed fail-closed responses and be listed as blockers.
- UI verification requires Node/npm dependencies in `E:\Finnova\Finnova-UI\Finnova-UI`. The current `package.json` already defines `npm test` as `vitest run`, `npm run build` as `tsc -b && vite build`, and Vite uses `jsdom`; do not add alternate test infrastructure.
- All test fixtures and user-visible values must remain India-specific, English-only, INR, and left-to-right.

## Digest

- `Finnova.Models/Domain/Entities/Receipt.cs`: reconcile existing receipt fields with authorization/control compatibility additions; covered by receipt, authorization, and control API/CAS tests; verified by backend build and focused/full test commands.
- `Finnova.Repository/Context/FinnovaDbContext.cs`: add only feature-owned DbSets and apply existing configurations; covered by persistence/integration tests; verified by build, migration review, and relational test when `FINNOVA_TEST_CONNECTION` exists.
- `Finnova.Repository/Interfaces/IApplicationUnitOfWork.cs` and `Finnova.Repository/Repositories/ApplicationUnitOfWork.cs`: make interface and implementation return the same `IDbContextTransaction`; covered by atomic rollback tests; verified by compilation and transaction tests.
- `Finnova.Service/DependencyInjection.cs`: register handlers and only confirmed adapters; covered by host startup and API integration tests; verified by Accounts host startup and full backend build.
- `Finnova.AccountsService/Program.cs`: add receipt/appropriation/control/authorization policies without exposing internal callbacks; covered by 401/403 integration tests; verified through WebApplicationFactory and gateway calls.
- `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`: map each typed receipt exception to safe status/code/rule/correlation output; covered by focused API/error tests; verified by HTTP ProblemDetails assertions.
- `Finnova.ApiGateway/appsettings.json`: preserve existing aliases and route UI receipt paths to Accounts while excluding internal callback paths; covered by gateway route tests; verified through gateway HTTP checks and JSON parsing.
- `Finnova.Service/Receipts/**`, receipt repositories/configuration, and `Finnova.Tests/Receipts/**`: maintain capture, references, numbering, audit, and read paths; covered by receipt helper/handler/API tests; verified with focused and full dotnet tests.
- `Finnova.Service/ReceiptAppropriation/**`, appropriation repositories/configuration, and `Finnova.Tests/ReceiptAppropriation/**`: enforce deterministic preview and atomic confirmation around authoritative ports; covered by calculator/handler/integration tests; verified with focused tests and explicit adapter blockers.
- `Finnova.Service/ReceiptAuthorization/**`, authorization repositories/adapters/configuration, and `Finnova.Tests/ReceiptAuthorization/**`: implement decision, JVE boundary, reconciliation, inter-branch validation, and print gate; covered by property/unit/API/concurrency tests; verified by focused/full build/test and fail-closed live checks.
- `Finnova.Service/ReceiptControls/**`, control repositories/configuration, and `Finnova.Tests/ReceiptControls/**`: implement challan/authorization protection, cancellation retirement, reversal boundary, duplicate output, CAS, and idempotency; covered by rule/API/persistence tests; verified with SQL Server evidence or a recorded connection blocker.
- `E:\Finnova\Finnova-UI\Finnova-UI\src\models`, `src/services`, `src/utils`, `src/components`, `src/pages`, `src/App.tsx`, and `src/components/Layout.tsx`: wire receipt, appropriation, authorization, and control UI through the shared axios/mock toggle; covered by Vitest/RTL tests; verified with `npm test -- --run` and `npm run build`.
- `.kiro/specs/receipt-processing/tasks.md`, `.kiro/specs/receipt-processing-controls/tasks.md`, `.kiro/specs/receipt-authorization-inter-branch-accounting/tasks.md`, `.kiro/specs/receipt-appropriation-engine/tasks.md`: read-only inputs; covered by final SHA-256 comparison; verified by no diff paths and unchanged hashes.
