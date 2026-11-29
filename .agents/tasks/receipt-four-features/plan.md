# Implementation Plan

## Baseline and scope

Planning was performed against the current repositories, without creating a worktree and without editing source, specification, or task files. No implementation build, test, EF migration, or database update was run in this planning step.

### Repository baselines

- Backend: `e:\Finnova\Finnova-API`
  - Commit: `a181cde363fe4717ce940ebf8b9779271869822f`
  - Status at planning start:
    ```text
    ## main...origin/main
     M Finnova.Models/Domain/Entities/Receipt.cs
     M Finnova.Models/Domain/Entities/ReceiptAuthorizationEntities.cs
     M Finnova.Repository/Interfaces/IApplicationUnitOfWork.cs
     M Finnova.Service/DependencyInjection.cs
    ?? .agents/tasks/receipt-completion-restart/
    ?? Finnova.AccountsService/Controllers/ReceiptAuthorizationController.cs
    ?? Finnova.Models/Contracts/ReceiptAuthorization/
    ?? Finnova.Models/Domain/Exceptions/ReceiptAuthorizationExceptions.cs
    ?? Finnova.Repository/Configuration/ReceiptAuthorizationConfiguration.cs
    ?? Finnova.Repository/Interfaces/IReceiptAuthorizationRepositories.cs
    ?? Finnova.Repository/ReceiptAuthorization/
    ?? Finnova.Repository/Repositories/ReceiptAuthorizationRepositories.cs
    ?? Finnova.Service/ReceiptAuthorization/
    ```
- Frontend: `E:\Finnova\Finnova-UI\Finnova-UI`
  - Commit: `866e43e0da1a1abee8fc279af605983e9cabf4e0`
  - Status at planning start:
    ```text
    ## main...origin/main
     M src/services/index.ts
     M src/services/interfaces/index.ts
    ?? src/services/interfaces/receiptAuthorization.interface.ts
    ?? src/services/mock/receiptAuthorization.mock.ts,
    ?? src/services/models/
    ?? src/services/real/receiptAuthorization.real.ts
    ?? src/services/receiptAuthorization.service.ts
    ```
  - Preserve the literal untracked filename shown by Git, including the trailing comma, until it is deliberately reconciled with the intended `receiptAuthorization.mock.ts` file. Do not reset, clean, stash, or overwrite these changes.

### Immutable spec hashes

SHA-256 hashes were captured before this plan was written. The implementation must leave all of these files byte-for-byte unchanged.

| Spec | `requirements.md` | `design.md` | `tasks.md` | `.config.kiro` |
|---|---|---|---|---|
| `receipt-processing` | `2049F5039A06222AE57A33C78F41C347F2405F5BDFBAB3EF241ACEC25EEC2B7C` | `C0975D6A47DDCE55F1B3A5449BD050D0BAF0676C9422D94727DCFB14296CE8B9` | `C6CDA363FD15E8045394BA4D9B8AE8E721CC66E4509322B725614641D0F651F2` | `BAD917C6BB45E3580494A1CA60676B911716DEC79A21C6C427CA86FD42F566DB` |
| `receipt-processing-controls` | `FD3C71FCC21DD2B59E7E3519C02EE23A2670A80635237A42E29D73138ADD2B4E` | `315023D6E1A72D8611BA884CC7008EB0BAD2B1CD43124A8F79BA9C1720367B31` | `628C53FFDC12B39A822FE88161D8B9FED7EE86C0E3B87FCC65D1A7070A1316EC` | `3E9E90B338B119B3B92D0CB7268C6D5DAB760BFFDAAE441E6E8A00BBCCF3E1BD` |
| `receipt-authorization-inter-branch-accounting` | `35561C4C29505027B78CDC223E94FB2BE470D2B559BAA1F0F3D1BD62F7B58223` | `A4AF5077DF2FE4AA4BFDDF43889DA83ED8FFB0556CEF2A99C7E18D091E21CB2C` | `D916F667A0EDDFE4F7854AB4094AF19AA56CD4EEDEEEA3F5406BC8EEA8846A8B` | `77471590155C971359A0CFDE796D57E61A2A21BE8EEA5B755BCF1E4030D311A6` |
| `receipt-appropriation-engine` | `EA2D85E8209E13E7C9C11C97B3E7DE758BE38B08FCF4AC64BCBD941C89046425` | `D5B61E10FA71233548A2A1E5C73C6B61A33627F35E5719F4BF5266B1F9318358` | `F141D18900675BA21671E56FC6833731F239E42C8A609025AC9134B117AFABCA` | `EC9B4402DE9B38B39FEB94ECE521E7FE6C84F56EE60EB377118A60C400DDBC05` |

## Status assessment from the repositories

The unchecked boxes in the task files are not treated as evidence of missing code. Status below comes from the actual source tree and the source reviewed.

### `receipt-processing/tasks.md`

- **Already present:** backend domain enums/entities/exceptions/helpers/contracts (1.1–5.1), EF configuration and DbSets (6.1–6.2), the generated `20261123171512_AddReceiptProcessing` migration (6.3), repository interfaces/implementations/DI (7.1–7.4), CreateReceipt CQRS and mapping (8.1–8.4), read/reference queries (9.1–9.2), roles/policies/middleware/controller/gateway (10.1–10.6), dev seed (11.1), backend tests (12.1–12.5), frontend model/service/mock/real/toggle/barrels (13.1–13.8), helpers (14.1–14.3), receipt components/pages/routes/navigation (15.1–15.10), and frontend tests (16.1–16.4). The committed backend receipt controller, `ReceiptRepository`, `ReceiptConfiguration`, `CreateReceiptCommandHandler`, receipt tests, and the committed UI receipt files were inspected as the reference implementation.
- **Pending as work:** 17.1 verification only. Do not recreate or refactor the FINNOVA-61 slice unless a later feature gate requires a compatibility-preserving contract adjustment. The existing `/api/ua/api/receipts` gateway alias is shared by authorization and controls; reuse it rather than adding duplicates.

### `receipt-authorization-inter-branch-accounting/tasks.md`

- **Present but not complete/executable:** tasks 1.1–1.4, 2.1–2.3, 3.1–3.2, 4.1, 6.1–6.4, 7.1–7.3, 8.2–8.3, 9.1, and the frontend service/model/barrel portion of 10.1–10.4 exist as uncommitted scaffolding. The existing `ReceiptAuthorizationHandlers.cs` and `ReceiptAuthorizationRepositories.cs` are empty stubs, so their presence is not counted as implementation.
- **Pending:** task 3.3 migration; task 4.2 unit-of-work implementation alignment; tasks 5.1–5.4 repository/JVE adapter/DI/host policies; task 7.4 handlers; task 8.1 reconciliation handler; task 9.2–9.4 middleware/gateway/host wiring; frontend tasks 11.1–11.6 and tests 12.1–13.4. Existing UI authorization service files have no authorization page, route, or tests.
- **Important partial mismatch:** the modified `IApplicationUnitOfWork` interface now returns `IDbContextTransaction`, but `ApplicationUnitOfWork.BeginTransactionAsync` still returns `IAsyncDisposable`. This must be reconciled before any authorization or appropriation handler can be considered complete. The current authorization ports still use `object transaction`, and the JVE repository/transaction contract is not confirmed.

### `receipt-appropriation-engine/tasks.md`

- **Present:** domain entities/enums/exceptions/contracts/ports, EF configurations and DbSets, appropriation repository/DI, calculator, handlers, controller, appropriation policies/middleware/gateway, backend starter tests, and the complete UI service/page/components/routes/test files are present in the committed trees. The existing receipt migration contains the appropriation tables.
- **Pending or incomplete:** authoritative adapters remain unresolved and `AddReceiptAppropriationAdapters` intentionally throws; service DI does not enable the adapter registration. `AppropriationCalculator` and `ReceiptAppropriationHandlers` do not yet meet the full-due, exact traversal, validation, idempotency, reconciliation, and transaction requirements. Backend tests are only starter coverage and must be expanded under 10.1–10.2 and 15.1. Task 15.2 verification remains pending. Do not add local due-ledger, rule-master, advance-account, or scope entities.

### `receipt-processing-controls/tasks.md`

- **Already reusable:** the FINNOVA-61 Receipt aggregate, receipt audit table, receipt DbSet, and existing `/api/ua/api/receipts` alias already exist. These satisfy reuse portions of the control task and must not be duplicated.
- **Pending:** control-owned Receipt fields/audit fields, control enums/entities/exceptions/rules/contracts/ports/adapters, control EF configuration/DbSets, repository/DI, CQRS service/mapper, policies/controller/middleware wiring, control backend tests, frontend model/service/mock/toggle/barrels, control page/components/routes/navigation, and frontend tests. The generated control migration is absent and is blocked until the FINNOVA-63 contract is final.

## Concrete blockers and gates

1. **FINNOVA-63 authoritative integration contract is missing.** The repository has no implemented workflow-rule adapter, Loan Account to Account Branch/Level-5 adapter, inter-branch configuration adapter, approved print adapter, posting reconciliation handler, or JVE inbox submission adapter. The tasks explicitly prohibit inventing these owners or writing a local journal/JVE replacement. Keep the current fail-closed adapter types until the owners confirm exact types, fields, status vocabulary, source-link rules, and same-database transaction boundary.
2. **FINNOVA-64 depends on the final FINNOVA-61/63 property names.** The control task expects names such as `DocumentNumber`, `CollectionBranchId`, `ReceiptStatus`, and `AuthorizationStatus`, while the current FINNOVA-61 entity uses `DocNo`, `BranchId`, `Status`, and the newly staged authorization fields. Bind the control implementation to the actual final aggregate; do not add aliases or a second Receipt/table merely to satisfy snippets.
3. **FINNOVA-62 authoritative source adapters are missing.** The due ledger, FINNOVA-67 rule resolver, Advance Account source, and scope resolver are not available through production implementations. The current registration intentionally throws. Implement pure logic and fail-closed seams, but do not enable production appropriation until those contracts are supplied.
4. **The current transaction seam is inconsistent.** `IApplicationUnitOfWork` was modified in the working tree but `ApplicationUnitOfWork` was not updated. Fix the shared EF transaction type and commit/rollback ownership before implementing handlers. Do not let repositories call `SaveChangesAsync` or silently dispose an uncommitted transaction.
5. **In-progress user changes are mixed with feature work.** The API authorization files, `Receipt.cs`, `ReceiptAuthorizationEntities.cs`, unit-of-work interface, service DI, UI authorization files, and `.agents/tasks/receipt-completion-restart/` are not to be discarded. The coder must inspect and preserve them, then make only targeted compatibility fixes.

## Dependency-ordered implementation stages

- [ ] 1. Reconfirm the baseline and bind the shared contracts without changing specs or unrelated changes.
      Re-run status and all 16 SHA-256 hashes, confirm the FINNOVA-61 receipt/migration contracts, inspect the current uncommitted authorization/UI work, and record the external gate results. Use `git diff` before every edit and preserve the existing receipt-processing artifacts.
      Files: `.agents/tasks/receipt-four-features/plan.md` (this plan only), existing files listed in the baseline above for inspection; no spec file may change.
      Verify: `git status --short --branch` and the SHA-256 commands; the expected baseline changes remain visible and all spec hashes are unchanged. No build or test is part of this stage.

- [ ] 2. Treat FINNOVA-61 receipt processing as the foundation and verify only its pending task.
      Do not reimplement the completed receipt slice. Confirm the existing receipt migration, roles/policies, controller/gateway paths, backend tests, and UI receipt page/service files are the contract consumed by later stages. Run the full checks only after the later code is present, because this planning step intentionally did not run them.
      Files: reference only `Finnova.Models/Domain/Entities/Receipt.cs`, `Finnova.Repository/Configuration/ReceiptConfiguration.cs`, `Finnova.Repository/Migrations/20261123171512_AddReceiptProcessing.cs`, `Finnova.Service/Receipts/**`, `Finnova.AccountsService/Controllers/ReceiptsController.cs`, `Finnova.ApiGateway/appsettings.json`, `E:\Finnova\Finnova-UI\Finnova-UI\src\models\receipt.model.ts`, `src/services/**receipt*`, `src/pages/ReceiptProcessing.tsx`, `src/pages/ReceiptList.tsx`.
      Verify: later run `dotnet build Finnova.Backend.slnx`, `dotnet test Finnova.Tests --configuration Release`, `npm test -- --run`, and `npm run build`; receipt-specific tests remain green.

- [ ] 3. Complete the FINNOVA-63 backend contract and transaction foundation, stopping at external gates instead of inventing owners.
      Preserve the existing authorization domain/contracts/ports/UI service scaffolding. Reconcile `IApplicationUnitOfWork` with `ApplicationUnitOfWork`, complete the confirmed repository interfaces and implementations, and add the EF DbSets/configuration. Keep workflow, Account Branch, inter-branch, print, posting reconciliation, and JVE adapters fail-closed until their authoritative contracts are confirmed. Generate `AddReceiptAuthorizationLifecycle` only after the gate and review it for changes to the existing Receipt table plus the two feature-owned tables only.
      Files: `Finnova.Models/Domain/Entities/Receipt.cs`, `Finnova.Models/Domain/Entities/ReceiptAuthorizationEntities.cs`, `Finnova.Models/Domain/Enums/ReceiptAuthorizationEnums.cs`, `Finnova.Models/Domain/Exceptions/ReceiptAuthorizationExceptions.cs`, `Finnova.Models/Contracts/ReceiptAuthorization/ReceiptAuthorizationContracts.cs`, `Finnova.Repository/Configuration/ReceiptAuthorizationConfiguration.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IApplicationUnitOfWork.cs`, `Finnova.Repository/Repositories/ApplicationUnitOfWork.cs`, `Finnova.Repository/Interfaces/IReceiptAuthorizationRepositories.cs`, `Finnova.Repository/Repositories/ReceiptAuthorizationRepositories.cs`, `Finnova.Service/ReceiptAuthorization/Ports/ReceiptAuthorizationPorts.cs`, `Finnova.Service/ReceiptAuthorization/Ports/ReceiptAuthorizationAdapters.cs`, `Finnova.Service/DependencyInjection.cs`, and generated `Finnova.Repository/Migrations/*_AddReceiptAuthorizationLifecycle.cs` plus its designer/snapshot only after approval.
      Verify: before the gate, compile only the contract/repository changes as part of the final backend build; after the gate run `dotnet ef migrations add AddReceiptAuthorizationLifecycle --project Finnova.Repository --startup-project Finnova.AccountsService --output-dir Migrations`, inspect generated SQL, then `dotnet ef database update --project Finnova.Repository --startup-project Finnova.AccountsService`. If the gate remains unresolved, record the blocker and do not fabricate a migration or adapter.

- [ ] 4. Implement FINNOVA-63 pure rules, CQRS handlers, reconciliation, and host wiring on the confirmed ports.
      Keep maker/checker identity claim-derived, evaluate third-party authorization at aggregate level, resolve every line's Account Branch, validate same/inter-branch totals and INR/two-decimal invariants, hash the immutable JVE payload, perform one authorization/rejection CAS transaction, and append one immutable audit entry. Implement status reconciliation with request/version/payload/source-link checks and the print gate. Add typed middleware mapping, policies, the controller routes, and reuse the existing receipt gateway alias without an internal callback alias.
      Files: `Finnova.Service/ReceiptAuthorization/Domain/ReceiptAuthorizationRules.cs`, `ReceiptBranchRules.cs`, `ReceiptAuthorizationPayloadHasher.cs`, `InterBranchContractValidator.cs`, `Queries/ReceiptAuthorizationQueries.cs`, `Commands/ReceiptAuthorizationCommands.cs`, `Validators/ReceiptAuthorizationValidators.cs`, `Handlers/ReceiptAuthorizationHandlers.cs`, `Handlers/ReconcileReceiptPostingStatusHandler.cs`, `Mappers/ReceiptAuthorizationMapper.cs`, `Finnova.AccountsService/Controllers/ReceiptAuthorizationController.cs`, `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`, `Finnova.AccountsService/Program.cs`, `Finnova.ApiGateway/appsettings.json`, and the approved JVE adapter file if its owner contract is supplied.
      Verify: `dotnet build Finnova.Backend.slnx`; focused authorization tests from `Finnova.Tests/ReceiptAuthorization`; then the full `dotnet test Finnova.Tests --configuration Release`. If external ports remain unresolved, verify the pure rules and fail-closed behavior only and record the blocked integration tests.

- [ ] 5. Complete FINNOVA-63 frontend authorization UI and tests after the backend JSON contract is stable.
      Preserve the current untracked service/model files, repair only path/name/barrel issues, then add the MUI review grid, detail, status chips, audit timeline, decision/rejection dialogs, print control, page, protected route, and Operations navigation. Use React hooks, shared axios, English-only INR formatting, UTC labels, server-returned expected versions, and no client-side authorization model. Add Vitest/RTL tests for decision states, stale/error context, duplicate submit suppression, print gating, mock/real toggle, and claim-free request bodies.
      Files: `E:\Finnova\Finnova-UI\Finnova-UI\src\services\models\receiptAuthorization.models.ts`, `src/services/interfaces/receiptAuthorization.interface.ts`, `src/services/real/receiptAuthorization.real.ts`, intended `src/services/mock/receiptAuthorization.mock.ts`, `src/services/receiptAuthorization.service.ts`, `src/services/interfaces/index.ts`, `src/services/index.ts`, `src/pages/ReceiptAuthorization/**`, `src/App.tsx`, `src/components/Layout.tsx`, `src/pages/ReceiptAuthorization/ReceiptAuthorization.test.tsx`, `src/services/receiptAuthorization.service.test.ts`, and the existing Vitest setup only if required.
      Verify: from `E:\Finnova\Finnova-UI\Finnova-UI`, `npm test -- --run` and `npm run build`; existing receipt and appropriation tests must remain green. Do not change `package.json` unless the already-present Vitest/jsdom setup is insufficient.

- [ ] 6. Finish FINNOVA-62 appropriation logic and transactional service without enabling unresolved adapters.
      Extend the existing calculator while preserving its public records: reject unknown due types, enforce INR/two-decimal money, implement the confirmed Full Due and deterministic Vertical/Horizontal traversal, preserve rule evidence and due fingerprints, and handle empty dues/residuals. Complete Suggest as non-persisted, Manual/Confirm as one atomic due reservation plus appropriation/audit write, and idempotency/stale-data conflict behavior. Update the shared unit-of-work implementation first, then register the repository and service wiring; retain the explicit fail-closed adapter registration until the authoritative due/rule/advance/scope owners are available.
      Files: `Finnova.Models/Domain/Enums/ReceiptAppropriationEnums.cs`, `Finnova.Models/Domain/Entities/ReceiptAppropriation.cs`, `Finnova.Models/Contracts/ReceiptAppropriation/ReceiptAppropriationContracts.cs`, `Finnova.Service/ReceiptAppropriation/Ports/ReceiptAppropriationPorts.cs`, `Ports/ReceiptAppropriationAdapterRegistration.cs`, `Rules/AppropriationCalculator.cs`, `ReceiptAppropriationHandlers.cs`, `Finnova.Repository/Configuration/ReceiptAppropriationConfigurations.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IReceiptAppropriationRepository.cs`, `Finnova.Repository/Repositories/ReceiptAppropriationRepository.cs`, `Finnova.Repository/DependencyInjection.cs`, and `Finnova.Service/DependencyInjection.cs`.
      Verify: `dotnet build Finnova.Backend.slnx`; focused `Finnova.Tests/ReceiptAppropriation` tests; then full `dotnet test Finnova.Tests --configuration Release`. Do not run or generate a new migration until the authoritative source owners confirm whether the existing combined receipt migration is the approved schema. Record unresolved adapter tests as blocked rather than substituting in-memory production adapters.

- [ ] 7. Finish FINNOVA-62 integration tests and frontend verification.
      Expand backend property/unit tests to at least 100 iterations per design property and cover empty dues, invalid precision, rule precedence/evidence, over-allocation, residual acceptance, Advance Account absence, stale due rollback, idempotency, and exactly-one allocation/audit persistence. Retain the existing MUI appropriation page/service/components, fix only contract or transaction defects, and expand Vitest/RTL coverage for loading lockout, Manual clearing, Suggest evidence, residual confirmation, server errors, successful lockout, mock idempotency, centralized 401/403 handling, and no RTL attributes. Add WebApplicationFactory coverage with test-only authoritative port doubles.
      Files: `Finnova.Tests/ReceiptAppropriation/AppropriationCalculatorTests.cs`, `ReceiptAppropriationHandlerTests.cs`, the appropriate existing `Finnova.Tests` host fixture/test file, `E:\Finnova\Finnova-UI\Finnova-UI\src\services\receiptAppropriation.service.test.ts`, `src/pages/ReceiptAppropriation.test.tsx`, `src/test/receiptAppropriation.calculation.test.ts`, and existing appropriation UI files only where tests expose a defect.
      Verify: `dotnet test Finnova.Tests --configuration Release`; `npm test -- --run`; `npm run build`. Keep production source free of test doubles.

- [ ] 8. Implement FINNOVA-64 controls only after the FINNOVA-63 gate is closed.
      Add only control-owned fields to the final Receipt and audit records, control entities/exceptions/rules/contracts/ports, EF configuration/DbSets, append-only repositories, and transaction-owned CAS operations. Implement Modify, Cancel, and Reprint with scope first, challan/authorization state protection, idempotency hash checks, accounting reversal boundary, document retirement, duplicate markers/output reference, audit, and commit ordering. Do not add a competing Receipt, authorization model, JVE queue, canonical journal, or challan table. Reuse the existing receipt gateway alias and add only missing policy/controller/middleware registrations.
      Files: `Finnova.Models/Domain/Enums/ReceiptControlEnums.cs`, `Finnova.Models/Domain/Entities/ReceiptControlEntities.cs`, `Finnova.Models/Domain/Entities/Receipt.cs`, `Finnova.Models/Domain/Entities/ReceiptAuditEntry.cs`, `Finnova.Models/Domain/Exceptions/ReceiptControlExceptions.cs`, `Finnova.Models/Contracts/ReceiptControls/ReceiptControlContracts.cs`, `Finnova.Service/ReceiptControls/Domain/ReceiptControlRules.cs`, `Ports/ReceiptControlPorts.cs`, `Ports/UnconfiguredReceiptControlAdapters.cs`, `ReceiptControlCommands.cs`, `ReceiptControlValidators.cs`, `ReceiptControlService.cs`, `ReceiptControlMapper.cs`, `Finnova.Repository/Configuration/ReceiptControlConfiguration.cs`, `Finnova.Repository/Context/FinnovaDbContext.cs`, `Finnova.Repository/Interfaces/IReceiptControlRepository.cs`, `Finnova.Repository/Repositories/ReceiptControlRepository.cs`, `Finnova.Repository/DependencyInjection.cs`, `Finnova.Service/DependencyInjection.cs`, `Finnova.AccountsService/Program.cs`, `Controllers/ReceiptControlsController.cs`, `Middlewares/ExceptionHandlingMiddleware.cs`, `Finnova.ApiGateway/appsettings.json`, and generated `*_AddReceiptProcessingControls.cs` only after the final schema gate.
      Verify: gate-specific generated migration review first; then `dotnet build Finnova.Backend.slnx`; focused control rules/API/persistence tests; and `dotnet test Finnova.Tests --configuration Release`. Relational persistence tests require the task's `FINNOVA_TEST_CONNECTION`; do not silently replace them with EF InMemory.

- [ ] 9. Finish FINNOVA-64 frontend controls and tests.
      Add the shared-axios real service, deterministic mock with stable rule codes and state preservation, MUI status/cancellation/duplicate preview components, control page, route/navigation, and Vitest/RTL tests. All actions use server permissions and opaque Receipt Version values; cancellation/reprint creates a fresh idempotency key only at submit; the UI never changes the document number or derives privileges from client role data.
      Files: `E:\Finnova\Finnova-UI\Finnova-UI\src\models\receiptControl.model.ts`, `src/services/interfaces/receiptControl.interface.ts`, `src/services/real/receiptControl.real.ts`, `src/services/mock/receiptControl.mock.ts`, `src/services/receiptControl.service.ts`, `src/models/index.ts`, `src/services/interfaces/index.ts`, `src/services/index.ts`, `src/components/receiptControl/**`, `src/pages/ReceiptControl.tsx`, `src/App.tsx`, `src/components/Layout.tsx`, and the task's control tests.
      Verify: `npm test -- --run` and `npm run build`; existing receipt, authorization, and appropriation UI tests remain green.

- [ ] 10. Run final integration verification, review scope, and confirm immutable artifacts.
      Run backend and frontend checks only after all unblocked stages are implemented. Review the complete diff against both baseline status outputs, inspect generated migrations and gateway JSON, and separate failures caused by missing external adapters or pre-existing user changes from regressions introduced by this work. Do not commit task checkbox changes or spec edits.
      Files: all implementation files listed above; never modify `.kiro/specs/receipt-processing/**`, `.kiro/specs/receipt-processing-controls/**`, `.kiro/specs/receipt-authorization-inter-branch-accounting/**`, or `.kiro/specs/receipt-appropriation-engine/**`.
      Verify: backend `dotnet build Finnova.Backend.slnx`; backend `dotnet test Finnova.Tests --configuration Release`; frontend `npm test -- --run`; frontend `npm run build`; optionally the approved EF `database update` after migration review. Re-run `git diff --check`, `git status --short --branch`, and all 16 SHA-256 hashes. Expected result: only requested source/test/migration changes plus the pre-existing baseline changes are present, all four spec trees are unchanged, and every unresolved gate is explicitly documented.

## Dependency rationale

The chosen order is **FINNOVA-61 receipt processing → FINNOVA-63 authorization/inter-branch accounting → FINNOVA-62 appropriation → FINNOVA-64 receipt controls**. FINNOVA-61 owns the Receipt and ordinary read path. FINNOVA-63 must precede controls because controls consume its authorization, posting, accounting-reversal, and print contracts. FINNOVA-62 depends on FINNOVA-61 plus authoritative due/rule/Advance Account sources but does not depend on controls, so it can be completed before the controls slice. FINNOVA-64 is last because its compatibility gate explicitly requires the final FINNOVA-61/63 aggregate, row-version, audit, challan, posting, and print contracts.

## Digest

- `Finnova.Models/Domain/Entities/Receipt.cs`: existing Receipt aggregate/status/row-version plus FINNOVA-63 lifecycle fields and later FINNOVA-64 control-owned fields. Covered by receipt handler/API tests, authorization CAS/concurrency tests, appropriation context tests, and control API/persistence tests. Verify through the full backend build/test commands.
- `Finnova.Models/Domain/Entities/ReceiptAuthorizationEntities.cs`, `ReceiptControlEntities.cs`, `ReceiptAppropriation.cs`: feature-owned immutable request/audit/allocation/control records only. Covered by repository, idempotency, rollback, and audit tests. Verify with `dotnet build Finnova.Backend.slnx` and focused test classes.
- `Finnova.Models/Contracts/**Receipt*`: Receipt, authorization, appropriation, and control request/response records. Covered by API serialization/contract tests and frontend service tests. Verify backend build plus UI build.
- `Finnova.Repository/Context/FinnovaDbContext.cs`, `Configuration/Receipt*.cs`, `Interfaces/IApplicationUnitOfWork.cs`, `Repositories/ApplicationUnitOfWork.cs`, and feature repositories: DbSets, indexes, row-version predicates, append-only surfaces, and transaction boundary. Covered by relational control persistence, authorization concurrency, appropriation rollback, and receipt API tests. Verify EF migration review plus backend tests.
- `Finnova.Service/ReceiptAuthorization/**`: pure workflow/branch/hash/print rules, MediatR handlers, reconciliation, and mappings. Covered by FsCheck/unit/API/concurrency/reconciliation tests. Verify `dotnet test Finnova.Tests --configuration Release`.
- `Finnova.Service/ReceiptAppropriation/**`: ports, calculator, handlers, and fail-closed registration. Covered by FsCheck/unit/API integration tests and the adapter-gate evidence. Verify focused appropriation tests plus full backend tests.
- `Finnova.Service/ReceiptControls/**`: pure cancellation/duplicate rules, ports, CAS service, commands, validators, and safe mappers. Covered by FsCheck rules, API, persistence, and UI behavior tests. Verify focused control tests plus full backend tests.
- `Finnova.AccountsService/{Program.cs,Controllers,Middlewares}`, `Finnova.ApiGateway/appsettings.json`: policies, typed ProblemDetails, public UI aliases, and protected internal callback boundaries. Covered by WebApplicationFactory/gateway tests. Verify backend integration tests and JSON/migration review.
- `Finnova.Tests/Receipts/**`, `ReceiptAuthorization/**`, `ReceiptAppropriation/**`, `ReceiptControls/**`: existing receipt coverage must remain green; new feature tests cover the exact properties and edge cases named in the task files. Verify `dotnet test Finnova.Tests --configuration Release`.
- `E:\Finnova\Finnova-UI\Finnova-UI\src\models`, `src/services`, `src/pages`, `src/components`, `src/utils`, `src/test`: shared axios, mock/real toggles, React/MUI screens, routes, and Vitest/RTL tests for all four features. Verify `npm test -- --run` and `npm run build`.
- `.kiro/specs/receipt-*/requirements.md`, `design.md`, `tasks.md`, `.config.kiro`: read-only artifacts. The four captured spec hashes are the immutability check; re-run the hash command before finalizing and report any mismatch as a scope failure.
