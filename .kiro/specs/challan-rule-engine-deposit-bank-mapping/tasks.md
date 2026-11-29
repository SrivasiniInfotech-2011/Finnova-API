# Implementation Tasks — FINNOVA-65

These tasks describe the delivered implementation in dependency order. They supersede earlier placeholder blocks and preserve the one-set scope.

## 1. Domain and contracts

- **CREATE** `Finnova.Models/Domain/Entities/ChallanRuleSet.cs` with one LOB, Branch/Location, Deposit Bank Code, account snapshot, lifecycle, effective dates, version, row version, timestamps, and `DraweeBankRows`.
- **CREATE** `Finnova.Models/Domain/Entities/DraweeBankMappingRow.cs` with normalized key, `IsOthers`, `IsActive`, timestamps, and set ID.
- **CREATE** `Finnova.Models/Domain/Entities/ChallanRuleSetAuditEntry.cs and ChallanRuleSetIdempotency.cs`.
- **CREATE** `Finnova.Models/Domain/Enums/ChallanRuleSetLifecycle.cs`:
  ```csharp
  public enum ChallanRuleSetLifecycle { Inactive = 0, Active = 1 }
  ```
- **MODIFY** `Finnova.Models/Contracts/ChallanRuleSets/ChallanRuleSetContracts.cs` with typed CRUD, lifecycle, paged list, lookup, audit, and routing records.

## 2. Persistence and repositories

- **MODIFY** `Finnova.Repository/Context/FinnovaDbContext.cs` with rule-set, mapping-row, audit, and idempotency DbSets.
- **CREATE** `Finnova.Repository/Configuration/ChallanRuleSetConfiguration.cs` with table mappings, filtered active-set unique index, child-row index, audit index, and idempotency key index.
- **CREATE** `Finnova.Repository/Interfaces/IChallanRuleSetRepository.cs`, audit interface, and idempotency interface.
- **CREATE** `Finnova.Repository/Repositories/ChallanRuleSetRepository.cs` and `ChallanRuleSetAuditRepository.cs`.
- **MODIFY** `Finnova.Repository/DependencyInjection.cs` to register all repositories.
- **CREATE** `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping*` from the delivered EF command. Review the generated migration because the working checkout also contains uncommitted Receipt model changes.

## 3. Application layer

- **CREATE** `Finnova.Service/ChallanRuleSet/Adapters/ChallanRuleSetReferenceAdapters.cs` for LOB, level-five Location, Drawee Bank, F&A account, and feature-owned lookup reads.
- **MODIFY** `Finnova.Service/ChallanRuleSet/Domain/DraweeBankKeyNormalizer.cs` and `ChallanRuleSetResolver.cs`. The resolver must normalize input, ignore inactive rows, prefer concrete matches, use one `OTHERS` fallback, apply effective dates, and throw typed configuration errors when no unique candidate exists.
- **MODIFY** `Finnova.Service/ChallanRuleSet/Commands/ChallanRuleSetCommands.cs` and `ChallanRuleSetCommandHandlers.cs` for typed list/detail/create/update/audit/activate/inactivate operations.
- **MODIFY** `Finnova.Service/DependencyInjection.cs` to register reference adapters and `ChallanRoutingResolverService`.

## 4. API and gateway

- **MODIFY** `Finnova.SystemAdminService/Controllers/ChallanRuleSetController.cs` with:
  ```text
  GET    /api/challan-rule-sets
  GET    /api/challan-rule-sets/{id}
  POST   /api/challan-rule-sets
  PUT    /api/challan-rule-sets/{id}
  POST   /api/challan-rule-sets/{id}/activate
  POST   /api/challan-rule-sets/{id}/inactivate
  GET    /api/challan-rule-sets/{id}/audit
  GET    /api/challan-rule-sets/lookups/line-of-businesses
  GET    /api/challan-rule-sets/lookups/locations
  GET    /api/challan-rule-sets/lookups/deposit-bank-codes
  ```
- **MODIFY** `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs` to map `ERR-CRS-400/404/409/412/422/503`.
- **PRESERVE/MODIFY** `Finnova.ApiGateway/appsettings.json` only when an alias is absent. The delivered checkout already contains the SystemAdmin route and UI alias.

## 5. Frontend

- **CREATE** `src/models/challanRuleSet.model.ts` and the service interface/real/mock/toggle modules.
- **CREATE** `src/pages/system-admin/ChallanRuleSetList.tsx`.
- **MODIFY** `src/pages/system-admin/ChallanRuleCreation.tsx` for dependent resets, read-only Account No, row Add/Edit/Delete, save, clear, cancel, and error preservation.
- **MODIFY** `src/App.tsx`, `src/components/Layout.tsx`, `src/models/index.ts`, and `src/services/index.ts` with protected routes, navigation, and barrels.
- Use the shared axios instance and feature-owned paths. Mock data must remain `LN - Loan`, `Mumbai`, `HDFC Bank`, `HDFC`, `SBI`, and INR/English only.

## 6. Tests and verification

- **MODIFY** `Finnova.Tests/ChallanRuleSet/ChallanRuleSetUnitTests.cs`, `ChallanRuleSetPropertyTests.cs`, and `ChallanRuleSetApiTests.cs`.
- **CREATE/MODIFY** handler, resolver, snapshot, and frontend RTL tests as needed. Keep FsCheck properties at 100 or more cases.
- Run:
  ```text
  dotnet build Finnova.Backend.slnx --no-restore -v:q
  dotnet test Finnova.Tests/Finnova.Tests.csproj --filter "FullyQualifiedName~ChallanRuleSet|FullyQualifiedName~ChallanProcessing"
  npm run build
  npm test -- --run
  ```
- The focused backend suite passed 14 tests and the frontend suite passed 307 tests. The full backend suite has ten unrelated SQL sample failures when `FINNOVA_SAMPLE_SQL_CONNECTION` is unavailable.
