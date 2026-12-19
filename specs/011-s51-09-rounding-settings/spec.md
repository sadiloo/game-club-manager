# Feature Specification: S51-09 rounding settings (domain + migration + manager-only API + change log)

**Feature Branch**: `cursor/s51-09-rounding-settings` (git); SpecKit dir `specs/011-s51-09-rounding-settings`

**Created**: 2026-12-18

**Status**: Clarify locked (Q1–Q17). **Plan written** — do not tasks/implement until the coordinator writes `APPROVED: implement specs/011-s51-09-rounding-settings`.

**Input**: KERNEL-SK v1 Checkpoint v3 — S51-09 rounding settings (domain + migration + manager-only API + change log): specify + `/speckit.clarify` ONLY

**Product / copy**: Artifacts English; operator-visible `message` Persian. Invented Persian = defect. Any new operator-visible Persian rejection sentence or product default choice is BUSINESS clarify for صادق (agent must not decide).

**Base commit**: `3d7a9b76a60b51191b36cf05450a957956fbcc45` (`main`, PR #90 / S51-03 merged; verified `git rev-parse HEAD`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-09/criteria.md` (sha256 `b51fe4ab2811fc8358bdd0f701db41aeb66acd8becf5ded65095c0f27243035d`) — attached upload used in this environment; C1–C13 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only.

**Related (read-only)**: Lane 2 parallel with S51-04 (صادق approved). Rulings O9, O11, O12, O13, O14, O15, O18, B8, D6. Split `SPLIT-PROPOSAL.md` S51-09 (lines 63–65) and line 124. Failed PR51 staging `17a6aa0` is **reference only**, not binding. `PackageRemoval*` untouched. Panel settings form = S51-14 (out).

---

## Goal

Persist O13 rounding settings (`Enabled`, `Step`, `ApplyToWallet`, `WalletMinBill`, short-remainder debt) on the existing per-branch `branch_rounding` singleton, with one EF Core migration, a manager-only write API (operator → 403), PA-8 before/after audit log, S51-03-style strict input validation, and a live payment-time read helper (O14.1) — without changing billing/allocation amounts in this slice (unless clarify Q10 explicitly switches session bills and proves default-path equality with main).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `3d7a9b76a60b51191b36cf05450a957956fbcc45`; clean branch `cursor/s51-09-rounding-settings` created from that SHA |
| Criteria LOCK-1 | **PASS** — attached criteria sha256 `b51fe4ab2811fc8358bdd0f701db41aeb66acd8becf5ded65095c0f27243035d` matches brief; C1–C13 copied verbatim |
| Feature dir | **PASS** — NEW `specs/011-s51-09-rounding-settings` (avoids collision with Lane 1 `010-s51-04-cp-layer`) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Goal already met? | **NO** — `BranchRoundingEntity` has only `StepToman` + `Direction`; no Enabled / ApplyToWallet / WalletMinBill / short-remainder columns; no operator rounding settings API; `BuildRounding` always `RoundingPolicy.Create` (Enabled=true) |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `Data/Entities/Entities.cs` (`BranchRoundingEntity`) | Add O13 fields next to existing Step/Direction (C1) |
| One EF Core migration + `AppDbContextModelSnapshot.cs` | Named after this spec ID; only new columns on `branch_rounding` (C2) |
| `Services/RoundingSettingsService.cs` | Domain: parse/validate/role/default/audit/live-read (C4, C5, C8, C9, C12) |
| `Controllers/OperatorRoundingSettingsController.cs` | Delegates only (C12) |
| DbContext mapping, DI registration, catalog messages | Only if needed (C11) |
| Payment-path files | **Only if** clarify Q10 says so (C9, C11) |
| `tests/GameClub.Server.Tests/**` | Behavioural tests per C13 |
| `specs/011-s51-09-rounding-settings/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- `src/GameClub.Server/wwwroot/operator/**` (Lane 1 / S51-04 boundary) (C11)
- `src/GameClub.Billing/**` (C10)
- Kiosk / Shell / CI / installer (C11)
- Panel settings form (S51-14) (C11)
- Invented Persian copy (C7)
- `PackageRemoval*`

### Hard rules for later implement (must remain true in this spec)

- **R2a TDD / R2b DDD**: parsing, range validation, role check, defaulting, change-log decision, and live settings read live in domain/service code testable without HTTP; controller only delegates (C12). Red→green; never delete/skip/loosen tests.
- **MONEY / C10**: do not change rounding engine or allocation; wallet/PC balance shares stay exact as on main; counter remainder rounding as on main.
- **Invented Persian = defect.** Final rejection `message` strings locked in § Clarifications after BUSINESS answers (Q8).

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-09/criteria.md` sha256 `b51fe4ab2811fc8358bdd0f701db41aeb66acd8becf5ded65095c0f27243035d`

C1. Entity and defaults. branch_rounding (the existing per-branch singleton row, Id = 1) gains the O13 fields: Enabled, ApplyToWallet, WalletMinBill, and the short-remainder-debt flag, next to the existing Step and Direction. Stored defaults reproduce main exactly: Enabled = on, Step = the row's existing StepToman (seeded 5,000), Direction unchanged (seeded "Up"), ApplyToWallet = on, WalletMinBill = 5,000, short-remainder debt = allowed (the default values follow clarify Q2 if different). After upgrade, GET returns exactly these defaults for every existing database.

C2. Migration. One EF Core migration (the only one open at a time) plus snapshot adds the new columns with the C1 defaults, so every existing row gets the defaults and existing StepToman/Direction values are kept byte-for-byte. Up works on a fresh DB and on a DB migrated to 20261216201505_008S51ShowErrorCode; running migrate again is a no-op; Down removes only the new columns. A missing singleton row is still created by the existing seed with the same defaults. No other table changes.

C3. Read API. GET of the rounding settings returns 200 with all fields (enabled, stepToman, direction, applyToWallet, walletMinBillToman, short-remainder flag) as JSON booleans/integers/strings. Unauthenticated → 401. Who may GET (operator too, or manager/owner only) follows clarify Q4. Route follows clarify Q3.

C4. Write API, manager-only. PUT (or PATCH, Q3) by Manager or Owner with a valid body returns 200 with the stored settings, and a following GET returns the same values. Operator → 403 with {code:"forbidden", error:"forbidden", message:«شما اجازهٔ این کار را ندارید.»}, and nothing is stored or logged. Unauthenticated → 401, nothing stored. The role check lives in the service (DDD), same as the existing settings services.

C5. Strict input (S51-03 rules). stepToman and walletMinBillToman must be JSON integer numbers: strings ("5000"), decimals (5000.5), exponents (5e3), booleans, null, arrays/objects and > 15 digits or > MaxToman are rejected with 400. Boolean fields accept only JSON true/false (not "true", 1, null). Direction, if writable (Q5), accepts only the values main accepts. Every field named in the contract must be present unless clarify picks partial update (Q6). Malformed JSON or a wrong-typed body returns 400 in the {code, error, message} shape, not the default problem response. A rejected request stores nothing and writes no log entry.

C6. Ranges. stepToman must be > 0 (0 and negative rejected; same rule as main's invalid_rounding). walletMinBillToman must be >= 0, and whether 0 is allowed follows clarify Q7. Upper bounds are MaxToman. Boundary values (step 1, walletMinBill 0 and 1, MaxToman, MaxToman+1) are tested.

C7. Error contract. Every 400/403 uses {code, error, message} with a Persian message from the catalog (ApiMiddleware replaces thrown messages for /api/operator/*). Reuse existing codes/messages where they fit (invalid_money «مبلغ را درست وارد کنید.», invalid_rounding «گام گرد کردن باید بیشتر از صفر باشد.»); any new Persian sentence is not invented by the coding agent (Q8).

C8. Change log (PA-8). Each successful save that changes at least one value appends exactly one audit_log row with action for rounding settings, the actor's user id, the UTC time, and before + after values of every settings field. The log row and the settings change commit together (staged in the same SaveChanges). Failed validation, 403, 401, and a no-op save (nothing changed; Q9) write no log row. Existing audit rows are untouched (append-only).

C9. Payment-time settings (O14.1) without behaviour change. S51-09 provides one service read of the live rounding settings row for payment-time use (not the session-start snapshot). Whether session bill preview/confirm is switched to that live read in this PR is clarify Q10; if it is, it must be proven that with the C1 defaults every preview/confirm/invoice amount equals main. Saving any non-default Enabled/ApplyToWallet/WalletMinBill/short-remainder value changes no bill, preview, invoice, wallet ledger or report amount in S51-09.

C10. No change to who gets rounded. Rounding engine and allocation are unchanged: src/GameClub.Billing/** untouched, wallet/PC balance shares stay exact as on main, counter remainder rounding as on main. Existing tests of rounding amounts stay green unchanged. The existing PUT /api/rates step/direction path keeps its behaviour (Q11 covers keeping the two writers consistent).

C11. Scope guard. Zero edits under src/GameClub.Server/wwwroot/operator/** (owned by S51-04). No kiosk, Shell, CI/workflow, installer edits. Product files limited to the split list: Data/Entities/Entities.cs, one migration + snapshot, Services/RoundingSettingsService.cs, Controllers/OperatorRoundingSettingsController.cs, plus DbContext mapping, DI registration and catalog messages only if needed; payment-path files only if Q10 says so. No panel settings form (S51-14).

C12. DDD and TDD. Parsing, range validation, role check, defaulting and change-log decision live in domain/service code testable without HTTP; the controller only delegates. Tests are written before implementation (red → green log).

C13. Test proof. Behavioural tests: domain/service tests for validation boundaries and defaults; HTTP tests for GET/PUT with manager, owner, operator and anonymous, strict-input rejections, error shape, stored values and audit rows (before/after/actor); migration tests on a fresh DB and on a DB at 008S51ShowErrorCode with a non-default StepToman/Direction, checking defaults and preserved values; payment regression tests showing amounts equal main with defaults and with non-default new settings. DB-backed tests run in CI on the exact SHA (local reviewers run non-DB tests only). Regex or source-text checks never count as proof.

Out of scope (from criteria footer / hard scope): panel form (S51-14); Billing engine; wwwroot/operator; kiosk/Shell/CI/installer; mutants locked after plan and before implement (not this run).

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 |
| D2 | C2 |
| D3 | C3 |
| D4 | C4 |
| D5 | C5 + C6 |
| D6 | C7 |
| D7 | C8 |
| D8 | C9 |
| D9 | C10 + C11 |
| D10 | C12 + C13 |

---

## Evidence from main (`3d7a9b76`) — confirmed file:line

All citations below were re-read on this SHA. Where criteria line ranges were slightly off, the **confirmed** range is stated.

### Rounding engine (Billing — do not edit in S51-09)

| Piece | Confirmed |
| --- | --- |
| `RoundingDirection` Up/Down/Nearest | `Invoicing.cs:3–11` |
| `RoundingScope` WholeInvoice / TimeChargesOnly | `Invoicing.cs:13–20` |
| `RoundingPolicy(Enabled, StepToman, Direction, Scope)`; `Off` = `(false, 1_000, Up, WholeInvoice)`; `Create()` always `Enabled=true` | `Invoicing.cs:28–44` (`Off` :30; `Create` :32–43) |
| `MoneyMath.Round`: unchanged when `!Enabled` or amount 0; `step <= 0` → `invalid_policy` | `MoneyMath.cs:185–222` (`!Enabled`/0 :192–195; step :197–200) |
| Allocation: “one rounding of the counter remainder”; rounds counter remainder only | `Payments.cs:385`, `:403`, `:611–624` |
| Pilot seed `CounterRounding` = Create(5_000, Up, WholeInvoice) | `PilotSeed.cs:46–48` |

### Stored settings today

| Piece | Confirmed |
| --- | --- |
| Entity `{ Id, StepToman, Direction = "Up" }` only — **no** Enabled / ApplyToWallet / WalletMinBill / short-remainder | `Entities.cs:459–466` |
| Table `branch_rounding` | `AppDbContext.cs:321–325` |
| Snapshot columns Id / Direction / StepToman only | `AppDbContextModelSnapshot.cs:129–146` |
| Create table + seed Id=1, StepToman 5000, Direction `"Up"` | `20261104133959_Step2ServerScope.cs:23–35` (create), `:60–63` (InsertData — criteria cited `:57–62`; seed values confirmed at `:60–63`) |
| Latest migration on main | `20261216201505_008S51ShowErrorCode` adds `ShowErrorCode` on `branch_cafe_settings` default false — `20261216201505_008S51ShowErrorCode.cs:13–18` |
| Seed-if-missing BranchRounding Id=1, 5000, `"Up"` | `DomainServices.cs:1275–1283` |
| Sibling singletons Id=1 | `MemberEntities.cs:29–60`, `ShiftEntities.cs:9–22`, `PanelLoginIpLockSettingsEntity.cs:3–13`; seeded `DomainServices.cs:1321–1352` |

### Always-ON build of policy + snapshot vs live

| Piece | Confirmed |
| --- | --- |
| `BuildRounding` → `RoundingPolicy.Create(..., WholeInvoice)`; non-`"Down"` maps to Up (Nearest string never stored via `/api/rates`) | `RateConfigService.cs:173–179` |
| Session snapshot stores StepToman/Direction at session start | `RateConfigService.cs:105–115` (create), `:117–137` (deserialize → `BuildRounding`) |
| Buffet-only bills: live rates | `OperatorBillService.cs:53` |
| Session bills: session snapshot when `RateCardSnapshotId != 0` | `OperatorBillService.cs:89–91` (compute), `:644` (confirm via `ComputeWithTendersAsync`), `:769`, `:777–779`, `:828–830` |
| `stale_rounding_preview` catalog message only — **no caller** on main | `BillingExceptionUserMessages.cs:122` |

### Existing step/direction writer (`PUT /api/rates`)

| Piece | Confirmed |
| --- | --- |
| HTTP | `ApiControllers.cs:63–79` (`RatesController`) |
| step ≤ 0 → 400 `invalid_rounding`; direction not Up/Down (case-insensitive) → 400 `invalid_rounding`; stores direction **as sent**; audit `rate.change` with **new step only**, no before | `RateConfigService.cs:51–97` (step :53–56; direction :58–62; store :74; audit :95) |
| No manager check on RatesController (API-key / operator-session middleware only) | `ApiControllers.cs:63–79` |
| Tests reject bad step / unknown direction | `Pr4Review1IntegrationTests.cs:323–336` |

### Manager-only authorization precedents

| Piece | Confirmed |
| --- | --- |
| Roles Owner=0, Manager=1, Operator=2 | `Entities.cs:15–20` |
| PC rates `RequireManager` (GET+PUT) | `OperatorPcRatesController.cs:129–134` |
| Panel login IP lock: **Update** calls `RequireManager()` at `:26`; definition `:94–99`. **GET has no role gate** (any authenticated operator) | `PanelLoginIpLockSettingsService.cs:14–18`, `:24–26`, `:94–99` |
| Member settings manager gate | `OperatorMemberServices.cs:827–831` |
| Cafe settings manager gate | `OperatorShiftCloseService.cs:67–70` |
| Unauthenticated `/api/operator/*` → 401 plain text `Operator login required.` | `OperatorMiddleware.cs:34–58` |
| 403 body `{error, code, message}`; catalog `forbidden` → «شما اجازهٔ این کار را ندارید.» | `ApiMiddleware.cs:143–156`, `:175–199`; `BillingExceptionUserMessages.cs:36` |

### Audit / PA-8 precedents

| Piece | Confirmed |
| --- | --- |
| `AuditLogEntry` | `Entities.cs:439–450`; table `AppDbContext.cs:309–312`; append-only trigger `Program.cs:18–32` |
| `AuditService.AppendAsync` / `Stage` (AtUtc from clock; ActorUserId from OperatorContext) | `DomainServices.cs:24–42` |
| Cafe settings `{ before, after }` via `AppendAsync` (always logs; no no-op skip) | `OperatorShiftCloseService.cs:78–98` |
| Panel IP lock `{ previous, current }` **staged** in same `SaveChanges` | `PanelLoginIpLockSettingsService.cs:28–43` |
| Birthday / debt-floor store new values only | `OperatorMemberServices.cs:697–699`, `:728–729` |

### S51-03 strict input (reuse pattern)

| Piece | Confirmed |
| --- | --- |
| `ParseMoney` rejects strings, non-numbers, non-strict-integer raw, >15 digits, \|v\| > MaxToman → 400 `invalid_money` «مبلغ را درست وارد کنید.» | `OperatorStrictMoneyJson.cs:9–52` (`InvalidMoneyMessage` :12; `ParseMoney` :17–52) |
| Birthday strict ints | `OperatorStrictMoneyJson.cs:89–109` |
| `MaxToman = 999_999_999_999_999` | `OperatorMoneyValidation.cs:5` |
| Model-binding failures outside `/api/operator/game-titles` → default problem response, **not** `{code,error,message}` | `ServerApplication.cs:124–140` |
| Existing `invalid_rounding` Persian | `BillingExceptionUserMessages.cs:76` |

### Failed PR51 (reference only — not binding)

Migration `20261123190225_Pr51R5RoundingSettings` added `RoundingEnabled` default true, `ApplyToWallet` default true, `WalletMinBillToman` default 5000, `AllowWalletShortBalanceDebt` default true; routes GET/PUT `/api/operator/settings/rounding`; GET operator-allowed, PUT manager/owner; audit `rounding.settings` `{ before, after }`. Review rr-heads B-3: form allowed `WalletMinBill = 0`.

### DI registration site (later implement)

`ServerApplication.cs` registers scoped services around `:153–188` (e.g. `RateConfigService` :158, `PanelLoginIpLockSettingsService` :173). New `RoundingSettingsService` would register here if implemented.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Manager reads and updates rounding settings (Priority: P1)

A Manager or Owner GETs the live `branch_rounding` settings (all O13 fields + existing Step/Direction) and PUTs (or PATCHes — Q3) a valid body. Stored values round-trip on a following GET. An Operator write is 403 with the catalog forbidden message and nothing stored or logged. Anonymous is 401.

**Why this priority**: Core O13 product need + C3/C4.

**Independent Test**: HTTP tests with manager/owner/operator/anonymous; DB assert row + audit absence on reject.

**Acceptance Scenarios**:

1. **Given** seeded defaults, **When** authorised GET, **Then** 200 with C1 default field values (C1, C3).
2. **Given** Manager/Owner and valid body, **When** write, **Then** 200 and following GET matches stored values (C4).
3. **Given** Operator, **When** write, **Then** 403 `{code:"forbidden", error:"forbidden", message:«شما اجازهٔ این کار را ندارید.»}`, no DB/audit change (C4, C7).
4. **Given** no auth, **When** GET or write, **Then** 401; nothing stored (C3, C4).

---

### User Story 2 — Strict input and ranges (Priority: P1)

Write requests that violate S51-03 JSON rules or C6 ranges are rejected with 400 `{code,error,message}`, store nothing, and write no audit row.

**Why this priority**: C5/C6/C7; prevents WalletMinBill=0 ambiguity and bad tokens from landing.

**Independent Test**: Domain/service tests with `JsonElement` tokens (no HTTP); HTTP smoke for shape.

**Acceptance Scenarios**:

1. **Given** `stepToman` as `"5000"` / `5000.5` / `5e3` / bool / null / >15 digits / > MaxToman, **When** write, **Then** 400; nothing stored (C5).
2. **Given** boolean field as `"true"` / `1` / null, **When** write, **Then** 400 (C5).
3. **Given** `stepToman` 0 or negative, **When** write, **Then** 400 (reuse `invalid_rounding` if Q8 allows) (C6, C7).
4. **Given** `walletMinBillToman` below the Q7 floor or > MaxToman, **When** write, **Then** 400 (C6).
5. **Given** boundaries step=1, walletMinBill per Q7, MaxToman, MaxToman+1, **When** tested, **Then** accept/reject per C6 (C6, C13).

---

### User Story 3 — PA-8 before/after change log (Priority: P1)

A successful save that changes at least one field appends exactly one `audit_log` row with before+after of every settings field, actor user id, and UTC time, staged in the same `SaveChanges` as the settings update. Rejects and (per Q9) no-ops write no row.

**Why this priority**: Explicit PA-8 / C8.

**Independent Test**: DB-backed HTTP/service tests assert one row, payload fields, and zero rows on reject/no-op.

**Acceptance Scenarios**:

1. **Given** Manager changes step, **When** save succeeds, **Then** exactly one audit row with before/after for all fields + actor (C8).
2. **Given** validation fail / 403 / 401, **When** request ends, **Then** no new audit row (C8).
3. **Given** identical values save, **When** Q9 says no entry, **Then** no audit row (C8/Q9).

---

### User Story 4 — Migration preserves Step/Direction and applies defaults (Priority: P1)

Upgrade from `008S51ShowErrorCode` and fresh DB both yield C1 defaults on new columns while keeping existing `StepToman`/`Direction` byte-for-byte. Down drops only new columns. Re-migrate is a no-op.

**Why this priority**: C2; upgrade safety.

**Independent Test**: Migration tests (C13) on fresh DB and DB at 008 with non-default Step/Direction.

**Acceptance Scenarios**:

1. **Given** DB at 008 with StepToman=3000, Direction=`"Down"`, **When** Up migration, **Then** new columns = C1 defaults; Step/Direction unchanged (C2).
2. **Given** fresh DB through all migrations, **When** GET, **Then** C1 defaults including Step 5000 / Up (C1, C2).
3. **Given** migrated DB, **When** migrate again, **Then** no-op; Down removes only new columns (C2).

---

### User Story 5 — Live payment-time read without amount change (Priority: P2)

Service exposes a live read of the rounding settings row for payment-time use (O14.1). With C1 defaults, all bill/preview/invoice amounts equal main. Non-default new flags change no amounts in S51-09. Billing library untouched.

**Why this priority**: C9/C10; wiring switch is Q10.

**Independent Test**: Payment regression tests (C13); Billing project diff empty.

**Acceptance Scenarios**:

1. **Given** C1 defaults, **When** preview/confirm/invoice paths run, **Then** amounts equal main (C9, C13).
2. **Given** non-default Enabled/ApplyToWallet/WalletMinBill/short-remainder saved, **When** same paths run in S51-09, **Then** amounts unchanged vs defaults/main (C9).
3. **Given** implement diff, **When** reviewed, **Then** zero edits under `src/GameClub.Billing/**` (C10).

---

### Edge Cases

- Missing singleton row: existing seed creates Id=1 with C1 defaults including new columns (C2).
- Direction `"Nearest"` / other strings: `/api/rates` rejects anything not Up/Down; `BuildRounding` maps non-Down → Up. Writable direction on S51-09 API follows Q5; case storage follows new clarify Q15.
- Two managers concurrent save: last-write-wins acceptability is Q13.
- Malformed JSON / wrong-typed body must not fall through to ASP.NET problem details (`ServerApplication.cs:124–140` only special-cases game-titles) — use JsonElement / domain parse like S51-03 (C5).
- `stale_rounding_preview` exists in catalog with no caller; whether Q10 switch introduces detection is new clarify Q16.
- Cafe settings audit always logs even without change detection (`OperatorShiftCloseService.cs:94–98`); rounding must follow C8/Q9 (no log on no-op if Q9 says so) and prefer Stage+same SaveChanges like panel IP lock.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST add O13 fields to `branch_rounding` with C1 defaults (C1).
- **FR-002**: System MUST ship exactly one EF migration + snapshot adding only those columns; preserve Step/Direction; Down removes only new columns (C2).
- **FR-003**: System MUST expose GET returning all settings fields; unauthenticated → 401; GET authz per Q4; route per Q3 (C3).
- **FR-004**: System MUST expose manager/owner write; operator → 403 catalog forbidden; role check in service (C4).
- **FR-005**: System MUST apply S51-03 strict JSON rules to money ints and booleans; wrong body → `{code,error,message}` 400; store nothing on reject (C5).
- **FR-006**: System MUST enforce step > 0 and walletMinBill range per Q7 with MaxToman upper bound (C6).
- **FR-007**: System MUST use catalog Persian messages; no invented copy (C7 / Q8).
- **FR-008**: System MUST append one PA-8 before/after audit row on real change, staged in same SaveChanges; none on reject/no-op per Q9 (C8).
- **FR-009**: System MUST provide live settings read helper for payment-time; amount behaviour per C9/Q10 (C9).
- **FR-010**: System MUST leave Billing and allocation behaviour unchanged; keep `/api/rates` behaviour per Q11 (C10).
- **FR-011**: Implement diff MUST respect C11 allow-list / forbids.
- **FR-012**: Validation/role/audit/defaulting MUST be DDD-testable without HTTP; TDD red→green (C12, C13).

### Key Entities

- **BranchRounding (singleton Id=1)**: existing StepToman + Direction; new Enabled, ApplyToWallet, WalletMinBill, short-remainder-debt flag (exact CLR/JSON names → Q12).
- **Rounding settings DTO**: JSON booleans/integers/strings returned by GET/write (C3).
- **Audit log entry**: action (exact string → Q14), ActorUserId, AtUtc, DetailsJson with before+after of every field (C8).
- **Live payment-time settings read**: service method returning current row (not session snapshot) (C9).

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: After migration, GET on upgraded and fresh DBs returns C1 defaults; non-default Step/Direction preserved (C1, C2, C13).
- **SC-002**: Manager/Owner write + GET round-trip; Operator write 403; anonymous 401 (C3, C4).
- **SC-003**: Strict-input and range boundary matrix from C5/C6 fails closed with `{code,error,message}` and no audit/DB change (C5–C7, C13).
- **SC-004**: Changing save → exactly one before/after audit row in same transaction; no-op/reject → zero (C8, C13).
- **SC-005**: Payment regression: defaults and non-default new flags leave amounts equal to main in S51-09; Billing untouched (C9, C10, C13).
- **SC-006**: Domain/service tests cover validation/role/audit without HTTP host; controller only delegates (C12).

---

## Assumptions

- Base remains `3d7a9b76a60b51191b36cf05450a957956fbcc45` for file:line citations until a later rebase note.
- Single-branch DB; one singleton row Id=1 (existing pattern).
- Scope remains WholeInvoice on main (`BuildRounding`); exposing Scope is out unless clarify adds it (Q5 says Scope fixed).
- Wallet-like-cash rounding and short-remainder **payment behaviour** are S51-10/11; this slice persists settings + API + log + live read.
- Clarify locked; plan written this run. No tasks/implement until coordinator approval; no push; no PR from this stage.
- Lane 1 `specs/010-s51-04-cp-layer` may exist on another branch; this feature uses `011` to avoid merge collision.

---

## Clarifications

Recorded from locked answers file `/workspace/briefs/s51-09/clarify-answers.md` (attached upload sha256 `56e5ff8165f14ccb849ad95619a0384625f9e4af6478fbe9fe6e97ab118f078a`), LOCKED 2026-12-19 01:05 Tehran. Answers below are **verbatim**.

### BUSINESS (صادق)

#### Q1. Defaults of the new flags

Q1 (BUSINESS, صادق `t1647s6581` 2026-12-19 01:04 Tehran): **A — Confirm defaults**: `Enabled = true`, `ApplyToWallet = true`, `WalletMinBillToman = 5000`, `AllowWalletShortBalanceDebt = true` (existing `StepToman = 5000`, `Direction = "Up"` preserved).

#### Q2. Short-remainder debt default and meaning

Q2 (BUSINESS, صادق `t1647s6581`): **A — `AllowWalletShortBalanceDebt = true`**: اپراتور بتواند باقی‌ماندهٔ کسری کیف پول را به‌عنوان بدهی ثبت کند (stored setting only in S51-09; payment path reads it in S51-10/11).

#### Q7. WalletMinBill = 0 allowed?

Q7 (BUSINESS, صادق `t1647s6581`): **A — `WalletMinBillToman = 0` allowed** (`>= 0`, upper bound `MaxToman`).

#### Q8. Persian messages for new rejections

Q8 (BUSINESS, صادق `t1647s6581`): **A — Reuse existing Persian catalog messages only**: `invalid_money` («مبلغ را درست وارد کنید.»), `invalid_rounding` («گام گرد کردن باید بیشتر از صفر باشد.»), `forbidden` («شما اجازهٔ این کار را ندارید.»). Zero invented Persian.

#### Q9. No-op save (identical values)

Q9 (BUSINESS, صادق `t1647s6581`): **A — No audit row on no-op save**: saving identical values returns 200 with current settings and writes zero `AuditLogEntry` rows.

### TECHNICAL (بن)

#### Q3. Route and verb

Q3 (TECHNICAL, بن): **A — `GET` + `PUT /api/operator/settings/rounding`** (full replace).

#### Q4. Who may GET

Q4 (TECHNICAL, بن): **A — Any authenticated operator (`Owner`/`Manager`/`Operator`) may `GET`**; `PUT` remains `Manager`/`Owner` only (Operator → 403 `forbidden`, unauthenticated → 401).

#### Q5. Direction (and Scope) on the S51-09 API

Q5 (TECHNICAL, بن): **A — `GET` returns `direction`; `PUT` accepts `direction` (`Up`/`Down`, case-insensitive)**; `Scope` is not exposed.

#### Q6. Missing fields in the write body

Q6 (TECHNICAL, بن): **A — Full replace**: all 6 contract fields required on `PUT`; any missing field → 400 (no silent keep).

#### Q10. O14.1 live read wiring in S51-09

Q10 (TECHNICAL, بن): **A — Helper only**: add live payment-time read helper on `RoundingSettingsService`; do NOT switch session-bill preview/confirm off the session-start snapshot in S51-09 (S51-11 owns wiring). Regression tests prove defaults and non-default new flags do not change rounded amounts in S51-09.

#### Q11. Two writers of Step/Direction

Q11 (TECHNICAL, بن): **A — Keep `PUT /api/rates` byte-identical** (no changes to `RateConfigService` or `ApiControllers`).

#### Q12. JSON / CLR field names

Q12 (TECHNICAL, بن): **A — JSON & CLR/DB names**: JSON `enabled`, `stepToman`, `direction`, `applyToWallet`, `walletMinBillToman`, `allowWalletShortBalanceDebt`; CLR properties on `BranchRoundingEntity` match (`Enabled`, `StepToman`, `Direction`, `ApplyToWallet`, `WalletMinBillToman`, `AllowWalletShortBalanceDebt`).

#### Q13. Concurrency (two managers saving at once)

Q13 (TECHNICAL, بن): **A — Last write wins** (no concurrency token/extra column).

#### Q14. Exact audit `Action` string for PA-8 rounding settings

Q14 (TECHNICAL, بن): **A — Action `rounding.settings`** with `DetailsJson` `{ before, after }` (all 6 fields; actor on `AuditLogEntry.ActorUserId` via `AuditService.Stage`).

#### Q15. Direction string case when stored via S51-09

Q15 (TECHNICAL, بن): **B — Normalize `direction` to canonical `"Up"` / `"Down"`** before storing (accepts case-insensitive input, stores and returns canonical `"Up"` / `"Down"`).

#### Q16. `stale_rounding_preview` when Q10 switches (or not)

Q16 (TECHNICAL, بن): **A — Do not introduce `stale_rounding_preview` in S51-09** (S51-11 owns it).

#### Q17. EF migration class / name

Q17 (TECHNICAL, بن): **A — Migration name `011S51RoundingSettings`** (matches Spec Kit dir `011-s51-09-rounding-settings`).

---

## FOLLOW-UPS (non-criteria)

See `follow-ups.md`. Not LOCK-1. Do not implement unless a later coordinator message widens scope.
