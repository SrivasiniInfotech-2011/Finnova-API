# Implementation Tasks — FINNOVA-66

The following tasks describe the delivered implementation in dependency order. They supersede the earlier placeholder-only task blocks in this file. Apply changes directly in the existing repositories; do not create a second Receipt or journal owner.

## 1. Domain and contracts

- **CREATE** `Finnova.Models/Domain/Enums/ChallanProcessingEnums.cs`
  ```csharp
  public enum ChallanStatus { Draft = 0, PostingPending = 1, Approved = 2, PostingFailed = 3 }
  public enum ChallanPostingStatus { Ready = 0, Processing = 1, Posted = 2, Failed = 3, DeadLetter = 4 }
  ```
- **CREATE** `Finnova.Models/Domain/Entities/ChallanProcessingEntities.cs` with the delivered `Challan`, `ChallanReceipt`, `RoutingSnapshot`, `ChallanAuditEntry`, and `ChallanGenerationIdempotency` classes.
- **MODIFY** `Finnova.Models/Domain/Entities/Receipt.cs` with server-owned `IsCancelled`, `IsBounced`, `IsChallaned`, and nullable `ChallanId` fields.
- **CREATE** `Finnova.Models/Contracts/ChallanProcessing/ChallanProcessingContracts.cs` with typed listing, generation, status, and lookup records.
- **MODIFY** `Finnova.Models/Domain/Exceptions/ChallanProcessingExceptions.cs` with the typed `ERR-CHL-*` exception family.

## 2. Persistence

- **MODIFY** `Finnova.Repository/Context/FinnovaDbContext.cs` with DbSets for challans, memberships, routing snapshots, audits, and idempotency.
- **CREATE/MODIFY** `Finnova.Repository/Configuration/ChallanProcessingConfiguration.cs` and `ChallanRuleSetConfiguration.cs` with feature-owned tables, unique challan numbers, unique receipt membership, row versions, audit indexes, and rule-set row indexes.
- **MODIFY** `Finnova.Repository/DependencyInjection.cs` to register both feature repositories and audit/unit-of-work adapters.
- **CREATE** the generated migration files `20261126144343_AddChallanRuleSetDepositBankMapping*` and `20261126144421_AddChallanProcessingPayInSlip*`. Review the generated model drift before applying.

## 3. FINNOVA-65 application slice

- **MODIFY** `Finnova.Models/Domain/Entities/ChallanRuleSet.cs`, `DraweeBankMappingRow.cs`, and rule-set audit/idempotency entities.
- **MODIFY** `Finnova.Models/Contracts/ChallanRuleSets/ChallanRuleSetContracts.cs` with typed paged, lifecycle, lookup, and routing records.
- **CREATE/MODIFY** `Finnova.Repository/Repositories/ChallanRuleSetRepository.cs`, `ChallanRuleSetAuditRepository.cs`, and their interfaces.
- **MODIFY** `Finnova.Service/ChallanRuleSet/Commands/ChallanRuleSetCommands.cs` and `ChallanRuleSetCommandHandlers.cs` for create, update, list, detail, audit, activation, inactivation, normalization, and idempotency.
- **CREATE** `Finnova.Service/ChallanRuleSet/Adapters/ChallanRuleSetReferenceAdapters.cs` and register it in `Finnova.Service/DependencyInjection.cs`.
- **MODIFY** `Finnova.Service/ChallanRuleSet/ChallanRoutingResolverService.cs` so concrete active mappings win over `OTHERS` and missing mappings fail closed.
- **MODIFY** `Finnova.SystemAdminService/Controllers/ChallanRuleSetController.cs` and middleware. Keep routes under `api/challan-rule-sets` and require `SystemAdmin`.

## 4. FINNOVA-66 application slice

- **CREATE/MODIFY** `Finnova.Repository/Repositories/ChallanProcessingRepository.cs` and `ChallanProcessingUnitOfWork.cs`. `CommitGenerationAsync` must use the current transaction and must not open a nested transaction.
- **CREATE** `Finnova.Service/ChallanProcessing/Adapters/ReceiptEligibilityReader.cs` and `ChallanLookupReader.cs`.
- **CREATE** `Finnova.Service/ChallanProcessing/PayInSlipRenderer.cs`. The renderer must HTML-encode all text and return `text/html; charset=utf-8`.
- **MODIFY** `Finnova.Service/ChallanProcessing/ChallanProcessingService.cs` to recheck receipt IDs, calculate totals, resolve snapshots, lock receipts, persist one challan, and submit one JVE request after commit.
- **MODIFY** `Finnova.Service/ChallanProcessing/JveChallanSubmissionAdapter.cs` to map the existing `JvPostingSubmissionService` contract and never write journal tables.
- **MODIFY** `Finnova.AccountsService/Controllers/ChallanProcessingController.cs`, `Program.cs`, and middleware. Add `CashierChallan`, lookup routes, list, generate, status, and print endpoints.
- **MODIFY** `Finnova.ApiGateway/appsettings.json` only if an alias is missing. Preserve the existing AccountsService and SystemAdmin aliases.

## 5. Frontend

- **CREATE** `src/models/challanProcessing.model.ts` and `src/models/challanRuleSet.model.ts`.
- **CREATE/MODIFY** the matching service interfaces, real services, mock services, toggle modules, and service barrel exports. Real services must use `src/services/api.ts`; mocks must use English India-only fixtures.
- **MODIFY** `src/pages/ChallanGeneration.tsx` to keep visible selection, cross-page totals, exclude state, status-by-ID, and print-by-ID.
- **CREATE** `src/pages/system-admin/ChallanRuleSetList.tsx` and **MODIFY** `ChallanRuleCreation.tsx` for dependent resets, read-only Account No, local row editing, lifecycle/list behavior, and error preservation.
- **MODIFY** `src/App.tsx` with `/collections/challan-generation`, `/collections/challan-generation/view/:challanId`, `/system-admin/challan-rule-sets`, `/new`, and `/edit/:id` routes.
- **MODIFY** `src/components/Layout.tsx` with Challan Generation and Challan Rule Sets navigation entries.

## 6. Tests and verification

- **MODIFY/CREATE** focused backend tests under `Finnova.Tests/ChallanProcessing` and `Finnova.Tests/ChallanRuleSet`; use explicit `AccountsHost` and `SystemAdminHost` aliases in `Finnova.Tests.csproj` to avoid the two global `Program` types colliding.
- **MODIFY** frontend Vitest/RTL tests for the generation screen and rule editor. The delivered focused tests cover labels, dependent selects, read-only Account No, row actions, validation preservation, visible Exclude, and no-selection behavior.
- Run:
  ```text
  dotnet build Finnova.Backend.slnx --no-restore -v:q
  dotnet test Finnova.Tests/Finnova.Tests.csproj --filter "FullyQualifiedName~ChallanRuleSet|FullyQualifiedName~ChallanProcessing"
  npm run build
  npm test -- --run
  ```
- Run controlled host checks for `/health`, direct protected routes, gateway aliases, and process cleanup. The delivered checks returned 200 for both health endpoints and 401 for unauthenticated protected routes.

## Known completion limitation

The full backend suite has ten existing DemandProcessing sample SQL failures when `FINNOVA_SAMPLE_SQL_CONNECTION` is unset or does not point to SQL Server. The FINNOVA-65/66 focused suite passes. The generated migrations also contain current uncommitted Receipt/authorization model drift and require database-owner review before deployment.
