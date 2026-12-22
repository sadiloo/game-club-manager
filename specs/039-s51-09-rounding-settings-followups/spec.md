# Feature Specification: S51-09 rounding-settings follow-ups (Issue #94)

**Feature Branch**: `cursor/s51-09-rounding-settings-followups` (git); SpecKit dir `specs/039-s51-09-rounding-settings-followups`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Single push of specs only; **no PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-09-rounding-settings-followups/criteria.md`, sha256 `bae6d2b36bfcd809fcf16ff508e71b2fb3648bc0c11a775351bf274b1d0624e2`) — review #1/#2 + QA F-1/F-2/F-3 follow-ups from S51-09. Issue **#94**. Gate: **FULL gate / `speed-1`**.

**Base commit (Stage 1 branch root)**: `51af5c37808440b17499b4211effb0618064e66b` (`main`, Merge PR #127).

**Classification (Stage 3)**: **FULL gate / `speed-1`** — one product behaviour change on the **read path only** inside `RoundingSettingsService` (untracked fast path + preserved missing-row seed), plus AC-aligned test edits (audit hygiene + exact oracle) and new read-path / staleness coverage. Exact-SHA `pull_request` CI **5/5** green + zero surviving non-equivalent app mutants + QA/test mutant kills → `speed-1` auto-merge.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `src/GameClub.Server/Services/RoundingSettingsService.cs` — **read path only** (`GetAsync` / `GetLiveAsync` / shared untracked lookup). **Do not** change `UpdateAsync` semantics, `EnsureRowAsync` seed values, parse/validate/role, `ToPaymentRoundingPolicy`, preview token, DTO shape, or public signatures.
  - `tests/GameClub.Server.Tests/S51_09_RoundingSettingsHttpTests.cs` — AC-6 audit hygiene only inside `changing_put_writes_one_audit_noop_writes_zero` (`:180-203`).
  - `tests/GameClub.Server.Tests/S51_09_RoundingSettingsPaymentRegressionTests.cs` — AC-7 exact oracle only inside `rounding_example_91667_collect_95000_still_holds_with_c1_defaults` (`:62-81`).
  - optional `tests/GameClub.Server.Tests/S51_09_RoundingSettingsReadPathTests.cs` — new AC-1/AC-2/AC-3(/AC-4 read+update) coverage (or same ACs added to an allowed S51_09 file).
  - `specs/039-s51-09-rounding-settings-followups/**`
- **Forbidden**:
  - Every other `src/**` (incl. `AuditService`, controllers, `OperatorBillService`, `OperatorBuffetServices`, entities, migrations, `wwwroot/**`)
  - `installer/**`, `scripts/**`, `.github/**`, `package*.json`
  - Test helpers (`S3TestHelpers`, factory), other `S51_09_*` files except the allow-list above, any `s51-05*` / PR #129 overlap
  - Zero UI copy / label / layout / API-shape changes
  - Zero `Skip`, sleeps, retries, `Task.Delay`, regex/source-text tests; no removed/loosened asserts beyond AC-6/AC-7 replacements

**Product / UX**: **Zero** operator-facing copy, label, message, aria, class, or layout change. **Zero** HTTP/API shape change. GET/PUT responses and DTO fields stay byte-identical for an existing row. No Persian UI decisions.

**Stage 3 Gate Profile (`speed-1` / FULL)**:
- Exact-SHA **5/5 `pull_request` CI green**
- App mutants **A-01..A-07** killed (0 non-equivalent survivors on changed behaviour)
- Test/QA kill intents **T-STALE**, **T-AUD-1..3**, **T-ORC-1..2** killed
- RED proof: AC-2 (and AC-7 after clock edit) fail on base `51af5c37`; GREEN after read-path fix + oracle edit
- Existing S51-09 HTTP / payment / service / domain / migration tests pass unmodified except AC-6/AC-7 edits
- DB-backed RED demos / mutants via `agent/scratch/*` CI (local `:5432` refused; `:55432` off-limits). Never touch `gameclub_test`, `gameclub_test_ci`, `gameclub_mig_test_*`.

---

## Goal

Close Issue #94 follow-ups for S51-09 rounding settings:

1. **Untracked read path (review / QA F-2)**: When the singleton `branch_rounding` row exists, `GetAsync` / `GetLiveAsync` must return a `RoundingSettingsDto` **without** tracking a `BranchRoundingEntity` on the scoped `AppDbContext`, so out-of-band DB updates are visible on the next live read (staleness eliminated). Missing-row seed via `EnsureRowAsync` stays intact.
2. **Audit test hygiene (review)**: Replace `ExecuteDeleteAsync` wipe of audit rows with a before-count + latest-entry assert pattern (AC-6).
3. **Exact payment oracle (QA F-1 / AC-7 — pre-locked)**: Keep test name `rounding_example_91667_collect_95000_still_holds_with_c1_defaults`; change end clock at `:74` from `14:55` → `14:50`; assert exact `91_667` / `95_000` / `3_333`.
4. **Preserve UpdateAsync / DTO / API**: Tracked write path, audit staging, seed values, and HTTP contracts remain unchanged (AC-4, AC-5).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `51af5c37808440b17499b4211effb0618064e66b` |
| Criteria hash | **PASS** — sha256 `bae6d2b36bfcd809fcf16ff508e71b2fb3648bc0c11a775351bf274b1d0624e2` |
| Feature dir | **PASS** — `specs/039-s51-09-rounding-settings-followups` |
| Git branch | **PASS** — `cursor/s51-09-rounding-settings-followups` |
| Goal already met on base? | **NO** — `GetAsync`/`GetLiveAsync` still go through tracked `EnsureRowAsync` (`RoundingSettingsService.cs:23-31`, `:143-164`); payment oracle still ends at `14:55` with loose asserts (`PaymentRegressionTests.cs:74,:79-80`); audit test still `ExecuteDeleteAsync` (`HttpTests.cs:188`) |
| PR #129 / s51-05 overlap | **PASS** — Stage 3 allow-list has **0** `s51-05*` files |
| Business / UI clarify | **PASS** — **0** open (AC-7 pre-locked; zero new copy; F-3 audit JSON out of scope) |

### Observed `main` (`51af5c37`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `GetAsync` | `RoundingSettingsService.cs:23-27` → `EnsureRowAsync(ct)` then `MapAsStored(row)`; returns **DTO record**, never the entity |
| `GetLiveAsync` | `:30-31` → `=> GetAsync(ct)` (does not query `db` itself) |
| `UpdateAsync` | `:81-109` → `EnsureRowAsync` (`:86`), mutates **tracked** row (`:98-103`), `audit.Stage` (`:106`), `SaveChangesAsync` (`:107`) |
| `EnsureRowAsync` | `:143-164` → tracked `db.BranchRounding.FirstOrDefaultAsync` (`:145`); if null, `Add` seed Id=1 `{Enabled=true, Step=5000, Up, ApplyToWallet=true, WalletMin=5000, AllowDebt=true}` + `SaveChangesAsync` (`:151-163`). **No** concurrency/unique-violation handling (pre-exists; out of scope) |
| `InternalsVisibleTo` | **None** on GameClub.Server → `EnsureRowAsync` only called inside the service |
| Callers | `OperatorBillService.cs` `:65,:135,:805,:958` and `OperatorBuffetServices.cs` `:506,:572` call `GetLiveAsync`; `OperatorRoundingSettingsController` uses `GetAsync`/`UpdateAsync`/`EnsureMayWrite`. **All consume DTO only** → untracked reads are caller-safe |
| Audit test | `S51_09_RoundingSettingsHttpTests.cs` `ExecuteDeleteAsync` at **:188** (review cited :191), inside `changing_put_writes_one_audit_noop_writes_zero` `:180-203` |
| Oracle test | `S51_09_RoundingSettingsPaymentRegressionTests.cs` `rounding_example_91667_collect_95000_still_holds_with_c1_defaults` `:62-81`; end clock `:74` = `14, 55`; loose asserts `:79-80` |
| Sibling duration proof | Same file `:52-56` — with Enabled=false, `14:00→14:50` yields unrounded **91,667** |
| PS5 Offline 1p rate | Migration `20261104133959_Step2ServerScope.cs:79` = **110,000** toman/h → 55 min = 100,833.33 → unrounded 100,833 / collectible 105,000 / rounding 4,167 (why current 55-min setup cannot yield 91,667/95,000) |
| Seed ApplyToWallet | Entity/EnsureRow seed still `ApplyToWallet=true`; Lane-1 PUT path forces stored `false`; AC-3 asserts seed DTO **as EnsureRow inserts** `{true,5000,"Up",true,5000,true}` |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale (locked criteria; status: locked after clarify):

- **AC-7** is **pre-locked** by the Stage 1 brief / criteria hand-oracle: keep test name `rounding_example_91667_collect_95000_still_holds_with_c1_defaults`; change end clock at line 74 to `14:50` (50 min); assert exact `Unrounded == 91_667`, `Collectible == 95_000`, `Rounding == 3_333`. Alternative (keep 55 min + rename + 100,833/105,000/4,167) is **rejected** for this lane.
- **AC-1..AC-9**, file fence, UI = zero copy/layout/API-shape, out-of-scope F-3 (AuditLog `DetailsJson` PascalCase `before`/`after` stays), first-insert concurrency race out of scope, and mutant intents **A-01..A-07** + **T-STALE / T-AUD-* / T-ORC-*** are fully locked.
- No business, Persian UI copy, or non-obvious technical ambiguity remains that would change Stage 3 behaviour.
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-TRACK** | Reads use tracked `EnsureRowAsync` → ChangeTracker retains `BranchRoundingEntity` | **AC-1** untracked fast path |
| **G-STALE** | Same scoped context after out-of-band update still returns stale tracked values | **AC-2** (RED on base) |
| **G-SEED** | Risk of breaking missing-row seed while fixing reads | **AC-3** exact seed DTO + count=1 idempotent |
| **G-WRITE** | Risk of switching `UpdateAsync` to untracked / breaking Get-then-Update / missing-row update | **AC-4** |
| **G-API** | Risk of DTO/signature/HTTP drift | **AC-5** |
| **G-AUD** | `ExecuteDeleteAsync` wipe is brittle / non-hygienic | **AC-6** |
| **G-ORC** | Test name claims 91,667/95,000 but clock is 55 min + loose asserts | **AC-7** (locked clock + exact equals) |
| **G-WEAK** | Temptation to Skip / loosen / regex | **AC-8** |
| **G-TDD** | Logic must stay in service; RED tests before app change | **AC-9** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Live rounding reads stay fresh without tracking (Priority: P1)

A payment-time / operator GET path that already has a `branch_rounding` row must read current DB values as a DTO without attaching the entity to the request-scoped `AppDbContext`, so a concurrent settings change is visible on the next `GetLiveAsync` / `GetAsync` in that same scope.

**Why P1**: Stale live rounding undercharges/overcharges settle amounts (QA F-2).

**Independent Test**: New read-path tests AC-1 + AC-2 on a DB-backed Server scope.

**Acceptance Scenarios**:

1. **Given** the singleton row exists, **When** `GetAsync` then (fresh scope) `GetLiveAsync` run, **Then** `db.ChangeTracker.Entries<BranchRoundingEntity>()` is empty after each (**AC-1**).
2. **Given** same `AppDbContext`/service instance already called `GetLiveAsync`, **When** an out-of-band update changes StepToman 5000→3000 and Direction Up→Down (`ExecuteUpdateAsync` or second scope + SaveChanges), **When** `GetLiveAsync` (and separately `GetAsync`) run again, **Then** DTO shows the **new** values (**AC-2**; must be **RED** on base `51af5c37`).

### User Story 2 — Missing-row seed and UpdateAsync still work (Priority: P1)

Deleting the singleton must still seed exactly once with the existing EnsureRow defaults; writes must still track, persist, and audit.

**Acceptance Scenarios**:

1. **Given** row deleted, **When** `GetAsync`, **Then** DTO equals seed `{Enabled=true, StepToman=5000, Direction="Up", ApplyToWallet=true, WalletMinBillToman=5000, AllowWalletShortBalanceDebt=true}`, exactly one Id=1 row exists; second `GetAsync` does not insert again (**AC-3**).
2. **Given** changing PUT / no-op PUT / Get-then-Update same scope / missing-row then Update, **Then** all six fields persist, one audit on change, zero on no-op, no key-already-tracked exception (**AC-4**); existing HTTP round-trips still pass (**AC-5**).

### User Story 3 — Audit hygiene + exact PO oracle (Priority: P2)

**Acceptance Scenarios**:

1. **Given** `changing_put_writes_one_audit_noop_writes_zero`, **When** edited per AC-6, **Then** zero `ExecuteDeleteAsync` on `AuditLog` in the file; `before = CountAsync(Action == AuditAction)` before changing PUT; after → count == before+1; latest entry ActorUserId == manager and DetailsJson before.StepToman 5000 / after.StepToman 3000; no-op keeps count == before+1 (**AC-6**).
2. **Given** C1 defaults and PS5 Offline 1p @ 110,000/h, **When** session `14:00→14:50` and bill/open, **Then** exact `unroundedPayableToman == 91_667`, `collectibleToman == 95_000`, `roundingToman == 3_333` under test name `rounding_example_91667_collect_95000_still_holds_with_c1_defaults` (**AC-7**).

### Edge Cases

- Untracked fast path must **not** `Attach` / `AsNoTrackingWithIdentityResolution` in a way that re-tracks (**A-07**).
- Fast path must not always fall through to insert (**A-05**).
- `GetLiveAsync` must not bypass the new untracked path (**A-02**).
- `UpdateAsync` must not switch to the untracked read (**A-06**).
- Concurrent first-insert race in `EnsureRowAsync` remains **out of scope**.
- Audit JSON PascalCase (`before`/`after`, `StepToman`) stays as-is (**F-3 out of scope**).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: When `branch_rounding` exists, `GetAsync` and `GetLiveAsync` MUST load via an **untracked** query (e.g. `AsNoTracking().FirstOrDefaultAsync`), map with `MapAsStored`, and leave `ChangeTracker` with **zero** `BranchRoundingEntity` entries (**AC-1**).
- **FR-002**: After an out-of-band update to the singleton, a subsequent `GetLiveAsync` / `GetAsync` on the **same** scoped service/context MUST return the new stored values (**AC-2**).
- **FR-003**: When the row is missing, reads MUST still seed via existing `EnsureRowAsync` defaults (six fields exact) and persist exactly one Id=1 row; second read MUST NOT insert again (**AC-3**).
- **FR-004**: `UpdateAsync` MUST continue to use a **tracked** row (`EnsureRowAsync`), persist mutations, stage audit, and succeed after a prior `GetAsync` on the same scope and when the row was missing (**AC-4**).
- **FR-005**: Public signatures and returned DTO values for an existing row MUST remain unchanged; existing S51-09 HTTP/payment tests pass except AC-6/AC-7 edits (**AC-5**).
- **FR-006**: Audit HTTP test MUST use before-count + latest-entry asserts; no `ExecuteDeleteAsync` on `AuditLog` in that file (**AC-6**).
- **FR-007**: Payment regression oracle MUST use end clock `14:50` and exact equals 91,667 / 95,000 / 3,333 under the existing test name (**AC-7**).
- **FR-008**: No assertion removed/loosened beyond AC-6/AC-7 replacements; no Skip/Delay/regex/source-text; no test-helper edits (**AC-8**).
- **FR-009**: TDD — AC-1/2/3/6/7 tests committed RED-first before the app read-path change; logic stays in the service (DDD) (**AC-9**).
- **FR-010**: Stage 3 file fence as listed; **0** overlap with PR #129 / `s51-05*`.
- **FR-011**: App mutants A-01..A-07 and test mutants T-STALE / T-AUD-* / T-ORC-* MUST be killable; zero non-equivalent app survivors.

### Non-goals

- Changing `AuditService`, serializer options, or DetailsJson casing (F-3).
- Fixing first-insert concurrency in `EnsureRowAsync`.
- Any `UpdateAsync` semantic / ApplyToWallet policy change.
- Any rates / rounding-engine / payment API change.
- Any UI / wwwroot / installer / CI workflow change.

### Key Entities

- **`BranchRoundingEntity`**: singleton Id=1; tracked only on write/seed path.
- **`RoundingSettingsDto`**: immutable read model returned to all callers.
- **`RoundingSettingsService`**: sole owner of read/write/seed/audit staging for rounding settings.

---

## Success Criteria *(mandatory)*

- **SC-001**: AC-2 RED on base `51af5c37` (tracked staleness) demonstrated via scratch CI; GREEN after untracked read path.
- **SC-002**: AC-7 RED after clock→`14:50` with exact asserts against unfixed loose/wrong-duration setup (or immediately proves 91,667/95,000/3,333 once clock fixed + C1 defaults); exact equals mandatory.
- **SC-003**: AC-1 empty ChangeTracker; AC-3 seed exact; AC-4/5 preservation; AC-6 audit hygiene.
- **SC-004**: A-01..A-07 zero non-equivalent survivors; T-* kills documented.
- **SC-005**: Exact-SHA 5/5 `pull_request` CI green; fence clean; Stage 1 specs-only (this run).

---

## Locked acceptance criteria (verbatim mapping)

| ID | Criterion |
| --- | --- |
| **AC-1** | With singleton present, after `GetAsync` and after `GetLiveAsync` on a fresh scope, `db.ChangeTracker.Entries<BranchRoundingEntity>()` is empty. |
| **AC-2** | Same context: `GetLiveAsync` → out-of-band update (e.g. Step 5000→3000, Direction Up→Down) → `GetLiveAsync` returns **new** values; also for `GetAsync`. RED on base required. |
| **AC-3** | Row deleted → `GetAsync` returns seed DTO `{true,5000,"Up",true,5000,true}`; exactly one Id=1 row; second `GetAsync` count stays 1. |
| **AC-4** | Changing PUT persists all 6 fields (fresh GET), one audit; no-op zero audits; `UpdateAsync` works after prior `GetAsync` same scope; works when row was missing. |
| **AC-5** | Signatures/values for existing row byte-identical to base; existing S51-09 HTTP/payment tests pass unmodified except AC-6/AC-7. |
| **AC-6** | In `changing_put_writes_one_audit_noop_writes_zero`: zero `ExecuteDeleteAsync` on `AuditLog` in file; `before=CountAsync` before changing PUT; count==before+1; latest entry ActorUserId==manager; DetailsJson before.StepToman 5000 / after.StepToman 3000; no-op keeps before+1. |
| **AC-7** | Exact `unroundedPayableToman==91_667`, `collectibleToman==95_000`, `roundingToman==3_333`; clock end `14:50`; name unchanged; loose `>=` / `% 5000` replaced (may remain as extras, exact equalities mandatory). |
| **AC-8** | No existing assertion removed/loosened beyond AC-6/AC-7; no Skip/sleeps/retries/Delay/regex/source-text; no test-helper changes. |
| **AC-9** | Logic in service; tests AC-1/2/3/6/7 RED-first before app change. |

---

## Locked mutant intents

### App (zero non-equivalent survivors)

| ID | Mutant | Killed by |
| --- | --- | --- |
| **A-01** | Revert read path to tracked `FirstOrDefaultAsync` (base) | AC-1 + AC-2 |
| **A-02** | `GetLiveAsync` bypasses untracked path (e.g. calls tracked `EnsureRowAsync`) | AC-1/AC-2 on GetLiveAsync |
| **A-03** | Fallback skips insert / skips `SaveChangesAsync` when missing | AC-3 (DB count 1) |
| **A-04** | Fallback seed value changed (any of 6 fields) | AC-3 exact seed DTO |
| **A-05** | Fast path always falls through to insert (inverted null check) | AC-3 second call count / AC-1 / key-conflict |
| **A-06** | `UpdateAsync` switched to untracked read (no SaveChanges effect) | AC-4 persistence via fresh GET |
| **A-07** | `AsNoTrackingWithIdentityResolution` / `Attach` of fast-path result | AC-1 / AC-4 key-conflict |

### Test / QA

| ID | Intent | Killed by |
| --- | --- | --- |
| **T-STALE** | Revert to tracked → staleness test RED | AC-2 |
| **T-AUD-1** | Count assertion off-by (before vs before+1) | AC-6 |
| **T-AUD-2** | No-op PUT writing an audit (IsNoOp→false) still caught | AC-6 |
| **T-AUD-3** | Actor / StepToman mutants still caught | AC-6 |
| **T-ORC-1** | Up→Down or step 5000→1000 in `ToPaymentRoundingPolicy` → exact 95,000 fails | AC-7 |
| **T-ORC-2** | Rounding disabled → collectible 91,667 fails | AC-7 |

---

## Assumptions

- Callers only consume `RoundingSettingsDto`; switching reads to untracked is safe (criteria verified).
- Seed `ApplyToWallet=true` in `EnsureRowAsync` is intentional historical seed; AC-3 asserts that seed, not the Lane-1 normalized stored-false value from Reset helpers.
- DB-backed proofs run in scratch/`pull_request` CI, not against forbidden local DBs.
- Stage 1 produces specs only; Stage 3 implement requires explicit parent GO.
