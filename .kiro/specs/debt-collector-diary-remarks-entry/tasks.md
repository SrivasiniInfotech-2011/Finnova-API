# Implementation Plan: Debt Collector Diary & Remarks Entry (FINNOVA-70)

> **Implementation status (2026-12-06):** Implemented on branch `feature/FINNOVA-29-debt-collection` in both repos (API in `e:\Finnova\Finnova-API`, UI in `E:\Finnova\Finnova-UI\Finnova-UI`). One EF migration `AddDebtCollectorDiary` (idempotent SQL in `docs/DebtCollection/AddDebtCollectorDiary.sql`). Where the code in the repository differs from this plan, **the repository is authoritative**. The 1,000-line draft of source blocks that was here was removed because it did not compile (wrong formatter namespace, stub prerequisites, an invalid test class); the real code is the source of truth. Fixes made while implementing: the service namespace is `Finnova.Service.CollectorDiary` (a namespace cannot equal the entity name `DebtCollectorDiary`); the idempotency unique index uses an explicit `IS NOT NULL` filter; remark sequences are allocated under the diary row version with retry.

> **Change request status (2026-12-06):** Edit with history, image attachments and Lookup Master types are implemented (tasks 9 and 10) with one more migration, `ExtendDebtCollectorDiary` (idempotent SQL in `docs/DebtCollection/ExtendDebtCollectorDiary.sql`). The Debt Collector Dashboard is a separate future story and out of scope here.

Migration generation (`dotnet ef migrations add AddDebtCollectorDiary --project Finnova.Repository --startup-project Finnova.SystemAdminService`) is an implementation command, not a source block. It is listed as task 5 and was run once the model was frozen.

## Tasks

- [x] 1. Models (`Finnova.Models`)
  - [x] 1.1 CREATE `Domain/Enums/DebtCollectorDiaryEnums.cs` (`RemarkActionType`, `RemarkVisibility`, `RemarkTaskStatus`, `RemarkEventType`)
  - [x] 1.2 CREATE `Domain/Entities/DebtCollectorDiaryEntities.cs` (`DebtCollectorDiary`, `DebtCollectorRemark`, `DebtCollectorRemarkEvent`)
  - [x] 1.3 CREATE `Domain/Exceptions/DebtCollectorDiaryExceptions.cs` (validation, not found, conflict, forbidden, numbering)
  - [x] 1.4 CREATE `Domain/ValueObjects/DiaryRules.cs` (reference format, type catalogue, `CanView`, date rules)
  - [x] 1.5 CREATE `Contracts/DebtCollectorDiary/DebtCollectorDiaryContracts.cs`
- [x] 2. Repository (`Finnova.Repository`)
  - [x] 2.1 CREATE `Interfaces/IDebtCollectorDiaryRepository.cs` and `Repositories/DebtCollectorDiaryRepository.cs`
  - [x] 2.2 CREATE `Configuration/DebtCollectorDiaryConfigurations.cs`
  - [x] 2.3 MODIFY `Context/FinnovaDbContext.cs`: three DbSets after `DebtCollectorDueTransfers`
  - [x] 2.4 MODIFY `DependencyInjection.cs`: `AddScoped<IDebtCollectorDiaryRepository, DebtCollectorDiaryRepository>()` after the transfer repository
  - [x] 2.5 MODIFY `Configuration/ScreenProgramConfiguration.cs`: `Seed(31, "DebtCollectorDiary", "Debt Collector Diary & Remarks", seeded, "Collections")`
- [x] 3. Service (`Finnova.Service/CollectorDiary`)
  - [x] 3.1 CREATE `DiaryMapper.cs` (India business date helper, response mapping, visible-remark loader)
  - [x] 3.2 CREATE `Commands/RemarkCommands.cs` (`CreateRemarkCommand`, `CloseRemarkCommand`)
  - [x] 3.3 CREATE `Queries/DiaryQueries.cs` (references, accounts, context, users, search, detail, diary, ODI, SOA)
- [x] 4. Host and wiring
  - [x] 4.1 CREATE `Finnova.SystemAdminService/Controllers/DebtCollectorDiaryController.cs`
  - [x] 4.2 MODIFY `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs` and `ProgramAccessCatalog.cs`: Query, Add, Modify for `DebtCollectorDiary`
  - [x] 4.3 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`: path arm `/api/debt-collector-diary` (`ERR-DCD-400/500`) and five exception arms
  - [x] 4.4 MODIFY `Finnova.ApiGateway/appsettings.json`: `ua-debt-collector-diary-alias-route` and `-root`
- [x] 5. Migration: `AddDebtCollectorDiary` and `docs/DebtCollection/AddDebtCollectorDiary.sql` (`dotnet ef migrations script AddDebtCollectionFeatures AddDebtCollectorDiary --idempotent`)
- [x] 6. Backend tests (`Finnova.Tests`)
  - [x] 6.1 `Unit/DebtCollectorDiaryRulesTests.cs` (examples and four FsCheck properties, 100 runs each)
  - [x] 6.2 `Unit/DebtCollectorDiaryHandlerTests.cs` (numbering and ordering, Gherkin case, past date, assign call, confidential, collector scope, missing scheme, idempotency, reassign, close, validation, ODI and SOA)
  - [x] 6.3 `Integration/DebtCollectorDiaryApiTests.cs` (401, 403 for six endpoints; full flow; past date 400; 404; gateway alias; separate host for 503)
- [x] 7. UI (`Finnova-UI/src`)
  - [x] 7.1 CREATE `models/debtCollectorDiary.model.ts`, `utils/diaryValidation.ts`
  - [x] 7.2 CREATE `services/debtCollectorDiary.service.ts`, `interfaces/`, `real/`, `mock/`
  - [x] 7.3 CREATE `components/diary/` (`RemarkForm`, `RemarkTable`, `OdiDialog`, `SoaDialog`, `RemarkHistoryDialog`, `PendingFollowUps`)
  - [x] 7.4 CREATE pages `DebtCollectorDiary`, `RemarksInbox`, `RemarksOutbox`, `RemarksQuery`
  - [x] 7.5 MODIFY `App.tsx` (four routes under `/collections/`) and `components/Layout.tsx` (four items in the Collections group)
- [x] 8. UI tests: `utils/diaryValidation.test.ts` (6), `services/mock/debtCollectorDiary.mock.test.ts` (3), `pages/DebtCollectorDiary.test.tsx` (3)

- [x] 9. Change request, API (`Finnova-API`)
  - [x] 9.1 Models: `RowVersion` on the remark; entities `DebtCollectorRemarkEdit`, `DebtCollectorRemarkImage`; `DiaryRules` (catalogue constants, edit rules, diff, image rules); contracts (`EditRemarkRequest`, `RemarkEditResponse`, `RemarkImageResponse`, typed `RemarkTypeOption`); `DebtCollectorDiaryStorageException`
  - [x] 9.2 Repository: configurations, DbSets, repository methods, Lookup seed (ids 200-203, 210-225) in `LookupValueConfiguration`
  - [x] 9.3 Service: `DiaryCatalog`, `EditRemarkCommandHandler`, `RemarkImageCommands`, `Images/DiaryImageStore.cs`, registration in `AddFinnovaServices`
  - [x] 9.4 Host: controller endpoints (PUT remark, images), 503 arm for storage, `AddBlobStorage` and `BlobStorage` / `DebtCollectorDiary:Images` settings in `Finnova.SystemAdminService`
  - [x] 9.5 Migration `ExtendDebtCollectorDiary` and `docs/DebtCollection/ExtendDebtCollectorDiary.sql`
  - [x] 9.6 Tests: rules (examples and four more FsCheck properties), handlers (Lookup, edit, images), integration (edit, images, seeded catalogue, 401 and 403 for four new endpoints)
- [x] 10. Change request, UI (`Finnova-UI`): model, validation, service (interface, real, mock), `RemarkForm` (Lookup types, image picker), remark detail dialog (history, images, edit), page wiring, Vitest tests

## Completion check (run by an administrator)

- `dotnet build`, `dotnet test` (all pass except the 10 SQL Server tests), `npm run build`, `npx vitest run` are green.
- Create a DNC scheme for document type `DebtCollectorDiary` (for example Global, template `{SEQ}`, padding 5, start 15557). Without it the first remark returns 503.
- Configure `BlobStorage` (Azure connection string or AWS keys) for the host; without it image upload and download return 503 and everything else works. Optionally set `DebtCollectorDiary:Images:Container`.
- Administrators extend remark types in Lookup Master: module `Collections`, type `DIARY_REMARK_TYPE`; sub-types in `DIARY_REMARK_SUBTYPE` with code `{TypeCode}.{SubTypeCode}`.
- Grant the `DebtCollectorDiary` program (Query, Add, Modify) to the users.
- As a collector, open DC Diary, choose ACC-889021, save a Collections / PTP remark with Self Follow-Up and a future date. The reference is `{diary}-001` for the first remark and `-002` for the second. The task shows in My pending follow-ups and in the Inbox.
