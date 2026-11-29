# Challan processing and rule-set delivery is not release-ready

The working tree contains substantial FINNOVA-65 and FINNOVA-66 code in both repositories, including protected controllers, gateway aliases, EF entities, React routes, and mock/real service modules. Several required boundaries still do not match the claimed behavior: receipt selection is not bound to the selected deposit bank, routing snapshots are only held in memory, rule resolution cannot identify a deposit-bank-specific set, and the generated migrations are not independently deployable. The focused tests are mostly authorization or pure-example checks, and the task folder contains no implementation command record to support the passing-build and smoke-test claims in the target specs. The generated challan ID state and visible lifecycle/audit controls are present, so those earlier gaps are not findings in this pass.

Watch for: **confirmed** the routing snapshot store is scoped in-memory, so a failed JVE request cannot be recovered in a later request; **confirmed** listing ignores `DepositBankId` and resolver requests carry no deposit-bank dimension; **confirmed** each generated migration includes both feature slices and the second repeats tables created by the first; **confirmed** no executable concurrency, renderer, handler, integration, recovery, or rule-set frontend tests are present; **confirmed** the target task files are summaries rather than copy/paste implementation tasks.

**Verdict**: NEEDS_CHANGES

## High-level view

The AccountsService route and CashierChallan policy are wired, and the service checks claim-derived LOB/Branch scope for challan reads and writes. The feature still accepts receipts from the whole selected branch regardless of the selected deposit bank, then resolves routing without passing that bank identity into FINNOVA-65. That makes a valid multi-bank branch configuration fail closed or route against the wrong set.

The generation unit of work opens a transaction and attempts serializable isolation, but it has no explicit receipt lock/conditional claim and the routing snapshot boundary is not durable. JVE submission therefore has a recovery path on paper that cannot re-use its required snapshot after the original request scope ends. Rule-set mutations likewise rely on application queries without a scope-lock entity or database constraint for cross-set Drawee Bank and `OTHERS` conflicts.

The migrations were scaffolded from a dirty model and contain both challan features plus unrelated receipt, authorization, and appropriation changes. The second migration repeats feature tables from the first, so the pair is unsafe to apply as the claimed sequence. The UI routes, selected-ID state, lifecycle controls, audit dialog, and gateway aliases are present, but parity tests and the required backend behavioral tests are not.

<details>
<summary>Issues (8)</summary>

1. **Durable routing snapshot and recovery boundary (confirmed)** — `Finnova.Service/ChallanRuleSet/Adapters/ReceiptChallanRoutingAdapter.cs` stores snapshots in a scoped `Dictionary`, while `ChallanProcessingService.RetryAsync` requires that store to contain the snapshot. Persist the snapshot in the authoritative receipt/challan transaction and make retry idempotently claim and submit the existing snapshot after a new request scope.
2. **Deposit-bank selection is not enforced (confirmed)** — `Finnova.Service/ChallanProcessing/Adapters/ReceiptEligibilityReader.cs` never predicates listing or generation reads on `ChallanListingRequest.DepositBankId`, and `ChallanRoutingResolveRequest` has no deposit-bank identity. Add the authoritative deposit-bank predicate and carry the selected bank/code through resolution so a receipt cannot be listed or routed under another bank.
3. **Receipt claim and recovery concurrency (likely)** — `Finnova.Repository/Repositories/ChallanProcessingUnitOfWork.cs` sets isolation with raw SQL after beginning the transaction, but `ReceiptLockBoundary` performs an ordinary read/write without an explicit `UPDLOCK`/conditional update and `RetryAsync` has no atomic submission claim. Add a verifiable receipt lock/idempotency claim and a recovery claim that guarantees one challan and one JVE request under concurrent callers.
4. **Rule-set cross-set conflict locking (confirmed)** — `Finnova.Service/ChallanRuleSet/Commands/ChallanRuleSetCommandHandlers.cs` checks active Drawee Bank and `OTHERS` conflicts with application queries, while `ChallanRuleSetConfiguration.cs` only indexes rows within one set. Add the required `(LOB, Branch)` scope lock and database/application invariant so concurrent mutations cannot commit duplicate concrete or `OTHERS` mappings.
5. **Migration sequence and ownership (confirmed)** — `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs` and `20261126144421_AddChallanProcessingPayInSlip.cs` both create tables for both challan features, and both contain unrelated receipt/authorization/appropriation alterations. Regenerate or split them from the correct baseline, make the second migration apply after the first without duplicate-table operations, and inspect both upgrade and rollback paths.
6. **Audit writes are not durable on non-generation paths (confirmed)** — `ChallanAuditRepository.AppendAsync` only adds an entity to the DbContext. `ListAsync` and the JVE-failure handler call it outside the generation unit of work without saving, so the recorded audit event is lost when the request scope ends. Persist these events through an explicit unit-of-work or save boundary and test the resulting rows.
7. **Behavioral test coverage and mock parity (confirmed)** — `Finnova.Tests/ChallanProcessing/ChallanProcessingApiTests.cs` has one unauthenticated API assertion and a data-only fact; the claimed service, renderer, integration, concurrency, and recovery test files do not exist. The frontend has only two `ChallanGeneration` assertions, no rule-set page/service tests, and `src/services/mock/challanProcessing.service.ts` ignores idempotency and eligibility conflicts. Add executable tests for the required acceptance paths and make mock behavior match the real contract.
8. **Spec task format and verification evidence (confirmed)** — both target `tasks.md` files contain short file lists and abbreviated code fragments rather than complete `CREATE`/`MODIFY` copy/paste blocks. The task directory contains `baseline.txt` and this review but no implementation-step commit or command-result record, while the target designs claim passing builds, tests, and smoke checks. Rewrite the task files to the required executable format and attach inspected command output before treating the specs as delivered.

</details>

<details>
<summary>Details</summary>

### Routing snapshot lifetime and failed-posting recovery

**Confirmed.** `ReceiptRoutingSnapshotStore` is a scoped in-memory dictionary. `ChallanProcessingService.GenerateAsync` saves the resolver result there and checks it immediately before JVE submission, but `RetryAsync` loads the persisted challan in a later request and calls `EnsureSnapshotBeforePostingAsync` against a new empty dictionary. A JVE failure therefore leaves a `PostingFailed` challan that the operations endpoint cannot resubmit. The durable snapshot must be owned by the transaction that creates challan membership, and recovery must use that persisted value rather than a request-local cache.

### Deposit-bank boundary and resolver identity

**Confirmed.** `ReceiptEligibilityReader.BuildQuery` filters LOB and Branch and applies receipt/type/date flags, but never uses `request.DepositBankId`. `ChallanProcessingService` passes only LOB, Branch, drawee key, date, and correlation ID to `ResolveAndPersistSnapshotAsync`. `ChallanRoutingResolverService` queries every active set for the LOB/Branch/date and rejects any count other than one. Since FINNOVA-65 permits one set per deposit-bank code, a branch with two deposit banks cannot resolve either selected bank, and a listing can include receipts from a different bank. The request and authoritative EF predicates need one consistent deposit-bank identity.

### Transaction and concurrent submission claims

**Likely.** The unit of work does issue `SET TRANSACTION ISOLATION LEVEL SERIALIZABLE`, but it does so after `BeginTransactionAsync`, and the receipt boundary still loads rows with a normal EF query before setting flags. There is no SQL lock hint, conditional update, or durable generation claim around the receipt IDs. The unique membership index can reject a loser after work has already proceeded, but the code does not demonstrate the required typed, deterministic one-winner behavior. `RetryAsync` also checks `JveRequestId` and then submits without a persisted recovery claim, so two operations callers can pass the check concurrently. Add explicit locking/claim semantics and a concurrency test that observes committed challans and JVE calls.

### Rule-set mutation invariants

**Confirmed.** The create and update handlers run `ActiveConcreteKeyExistsAsync` and `ActiveOthersExistsAsync` as ordinary queries. The EF configuration has an index on `(ChallanRuleSetId, DraweeBankKey, IsActive)`, which cannot enforce uniqueness across sets sharing a LOB/Branch scope. The required scope-wide serialization or database invariant is absent, so correctness depends on timing between the checks and inserts. Keep the active deposit-bank unique index, but add the scope lock and prove rollback under concurrent conflicting mutations.

### Migration deployment shape

**Confirmed.** The first migration creates `challans`, `challan_receipts`, `challan_routing_snapshots`, and `challan_generation_idempotencies` alongside rule-set tables. The second migration creates those tables again and also creates the rule-set tables, while both migrations rename and alter receipt-family tables and add unrelated authorization, posting, and appropriation columns. Applying the two named migrations in order can encounter duplicate table creation and can alter schema owned by other feature work. This is a deployment blocker, not only a review nicety.

### Audit persistence

**Confirmed.** `ChallanAuditRepository.AppendAsync` calls `AddAsync` and does not save. Generation happens inside `ChallanGenerationUnitOfWork`, which eventually saves the tracked audit entry, but `ListAsync` and the JVE failure catch block call the same writer after the transaction and do not call a save-capable boundary. The API can report success while losing those events. Make audit persistence explicit for every path and cover listing, commit, and failed-submission events.

### Test and verification evidence

**Confirmed.** The backend feature tests contain two property tests, a few pure rules facts, one unauthenticated host check, and a data-only acceptance fact. The files named by the specs for service, renderer, integration, and concurrency coverage are absent. The frontend feature test checks labels and the empty-selection message only; no rule-set test files were found. The task directory has no recorded build/test/smoke output, so the passing counts in `design.md` and `tasks.md` cannot be independently substantiated. The generated challan-ID state, routes, gateway aliases, CashierChallan policy, and SystemAdmin policy are present and should be retained while adding the missing coverage.

</details>

<details>
<summary>File map</summary>

- `Finnova.Service/ChallanProcessing/**` and `Finnova.Service/ChallanRuleSet/Adapters/ReceiptChallanRoutingAdapter.cs` — listing, routing snapshot, generation, JVE, and recovery behavior.
- `Finnova.Repository/Repositories/ChallanProcessingUnitOfWork.cs`, `ChallanProcessingRepository.cs`, `ChallanAuditRepository.cs`, and configuration files — transaction, claims, audit persistence, and constraints.
- `Finnova.Repository/Migrations/20261126144343_AddChallanRuleSetDepositBankMapping.cs` and `20261126144421_AddChallanProcessingPayInSlip.cs` — mixed and duplicate schema changes.
- `Finnova.AccountsService/Controllers/ChallanProcessingController.cs`, `Program.cs`, `Finnova.ApiGateway/appsettings.json`, and SystemAdmin controller/program — protected API and routing surfaces reviewed for context.
- `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ChallanGeneration.tsx`, `src/pages/system-admin/**`, and matching service/model files — UI state, lifecycle/audit controls, and service parity.
- `Finnova.Tests/ChallanProcessing/**`, `Finnova.Tests/ChallanRuleSet/**`, and `src/pages/ChallanGeneration.test.tsx` — existing but insufficient feature coverage.
- `.kiro/specs/challan-processing-pay-in-slip-generation/**` and `.kiro/specs/challan-rule-engine-deposit-bank-mapping/**` — delivered claims and non-executable task summaries.

Full source comparison is the direct working-tree content plus the untracked feature files shown by `git status --short`; no source, spec, or configuration file was modified during this review.

</details>
