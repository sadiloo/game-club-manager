# Implementation Plan: S51-09 rounding-settings follow-ups (Issue #94)

**Branch**: `cursor/s51-09-rounding-settings-followups` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/039-s51-09-rounding-settings-followups/spec.md` (**AC-1..AC-9**, **A-01..A-07**, **T-STALE / T-AUD-* / T-ORC-***; **0 open clarify questions**). Locked criteria sha256 `bae6d2b36bfcd809fcf16ff508e71b2fb3648bc0c11a775351bf274b1d0624e2`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/039-s51-09-rounding-settings-followups`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `51af5c37808440b17499b4211effb0618064e66b`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`. **AC-7** pre-locked: keep name; clock `:74` → `14:50`; exact `91_667` / `95_000` / `3_333`.

## Summary

| Gap | Nature | Stage 3 action |
| --- | --- | --- |
| **G-TRACK / G-STALE** | Product: reads go through tracked `EnsureRowAsync` (`RoundingSettingsService.cs:23-31` → `:143-164`) | Untracked fast path in `GetAsync` (shared by `GetLiveAsync`); missing-row falls back to `EnsureRowAsync` |
| **G-AUD** | Test hygiene: `ExecuteDeleteAsync` at `HttpTests.cs:188` | AC-6 before-count + latest-entry pattern |
| **G-ORC** | Test oracle: end clock `14:55` + loose asserts (`PaymentRegressionTests.cs:74,:79-80`) | AC-7 clock `14:50` + exact equals (name unchanged) |
| **G-SEED / G-WRITE / G-API** | Preservation | AC-3/4/5 — no `UpdateAsync` semantic change; DTO/API unchanged |

Gate: **FULL / `speed-1`** — zero surviving non-equivalent app mutants + test mutant kills + exact-SHA CI 5/5.

**Critical design note:** `UpdateAsync` **must keep** tracked `EnsureRowAsync`. Only the **read** path changes. Callers already consume DTOs only — untracked reads are caller-safe.

## Technical context

| Item | Value |
| --- | --- |
| Product edit | `src/GameClub.Server/Services/RoundingSettingsService.cs` — **read path only** |
| Hot lines (base) | `GetAsync` `:23-27`; `GetLiveAsync` `:30-31`; `EnsureRowAsync` `:143-164`; `UpdateAsync` `:81-109` (**leave write path**) |
| Map helper | `MapAsStored` `:174-181` (reuse; returns DTO) |
| HTTP audit test | `tests/GameClub.Server.Tests/S51_09_RoundingSettingsHttpTests.cs` `:180-203` |
| Payment oracle | `tests/GameClub.Server.Tests/S51_09_RoundingSettingsPaymentRegressionTests.cs` `:62-81` |
| New coverage (optional file) | `tests/GameClub.Server.Tests/S51_09_RoundingSettingsReadPathTests.cs` **or** add AC-1/2/3(/4) into an allowed S51_09 file |
| Rate oracle | PS5 Offline 1p = 110,000/h (`20261104133959_Step2ServerScope.cs:79`); 50 min → 91,666.66… → **91,667** unrounded; Up/5000 → collectible **95,000**, rounding **3,333** |
| Sibling proof | `PaymentRegressionTests.cs:52-56` already proves 14:00→14:50 = 91,667 with Enabled=false |
| Local verify | `dotnet build -warnaserror` clean; DB Server tests via `agent/scratch/*` / PR CI only (not `:5432` / `:55432` / forbidden DBs) |
| Gate | FULL / `speed-1` — mutants + exact-SHA 5/5 CI |
| Constraints | Read-path-only src edit; 0 UI; 0 AuditService; 0 s51-05*/PR #129; 0 Skip; TDD + DDD |
| Scale | Small service hunk + targeted test edits + new read-path tests |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| UI copy | Zero changes | Never edit wwwroot / messages / layout |
| **AC-7** | Keep name; `:74` → `14, 50`; exact 91,667 / 95,000 / 3,333 | Do **not** rename; do **not** keep 55 min |
| F-3 audit JSON | Out of scope | Keep PascalCase `before`/`after` / `StepToman` asserts |
| First-insert race | Out of scope | Do not add concurrency handling |
| Lane / PR #129 | Overlap 0 | Never touch `s51-05*` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence: read-path service + 2–3 S51_09 test files + specs | PASS |
| TDD RED→GREEN planned (AC-2 / AC-7; AC-1/3/6) | PASS |
| DDD — logic in service, not controllers | PASS |
| FULL gate mutants A-* + T-* planned | PASS |
| No fake-green / no Skip / no weaken beyond AC-6/7 | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/039-s51-09-rounding-settings-followups/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/Services/RoundingSettingsService.cs
  # EDIT ONLY read path (GetAsync / shared untracked lookup / GetLiveAsync wiring)
  # DO NOT change UpdateAsync body semantics, EnsureRowAsync seed values,
  # Parse*/Require*, ToPaymentRoundingPolicy, ComputePreviewToken, DTO record

tests/GameClub.Server.Tests/S51_09_RoundingSettingsHttpTests.cs
  # EDIT ONLY changing_put_writes_one_audit_noop_writes_zero (:180-203) per AC-6

tests/GameClub.Server.Tests/S51_09_RoundingSettingsPaymentRegressionTests.cs
  # EDIT ONLY rounding_example_91667_collect_95000_still_holds_with_c1_defaults (:62-81) per AC-7

tests/GameClub.Server.Tests/S51_09_RoundingSettingsReadPathTests.cs   # OPTIONAL new file
  # OR append AC-1/2/3(/4) into an allowed S51_09 file above / ServiceTests if chosen —
  # prefer NEW ReadPathTests.cs to avoid widening edits to ServiceTests (fence allows new file)

# READ-ONLY (must NOT edit):
src/GameClub.Server/Controllers/OperatorRoundingSettingsController.cs
src/GameClub.Server/Operator/OperatorBillService.cs
src/GameClub.Server/Operator/OperatorBuffetServices.cs
src/GameClub.Server/Services/AuditService.cs
tests/GameClub.Server.Tests/S3TestHelpers*.cs / factory
any s51-05* / PR #129 files
```

**Forbidden**: other `src/**`, `installer/**`, `scripts/**`, `.github/**`, `package*.json`, UI/wwwroot, helpers/factory, Skip, regex tests, committed mutants.

**Structure decision (minimal)**: One surgical `GetAsync` rewrite (untracked fast path + EnsureRow fallback); leave `GetLiveAsync => GetAsync`; leave `UpdateAsync`/`EnsureRowAsync` as-is; AC-6/AC-7 surgical test edits; new DB-backed read-path tests for AC-1/2/3(+AC-4 same-scope Get→Update).

---

## Detailed design

### 1. Read path — untracked fast path (FR-001 / FR-002 / FR-003)

**Today** (`RoundingSettingsService.cs:23-31`):

```csharp
public async Task<RoundingSettingsDto> GetAsync(CancellationToken ct = default)
{
    var row = await EnsureRowAsync(ct);
    return MapAsStored(row);
}

public Task<RoundingSettingsDto> GetLiveAsync(CancellationToken ct = default)
    => GetAsync(ct);
```

`EnsureRowAsync` (`:143-164`) always uses tracked `FirstOrDefaultAsync`, so any successful read attaches `BranchRoundingEntity` → ChangeTracker non-empty (**AC-1 fail**) and subsequent reads return the tracked snapshot ignoring out-of-band DB updates (**AC-2 fail on base**).

**Target** (behavioural; exact whitespace may match file style):

```csharp
public async Task<RoundingSettingsDto> GetAsync(CancellationToken ct = default)
{
    var stored = await db.BranchRounding.AsNoTracking().FirstOrDefaultAsync(ct);
    if (stored is not null)
    {
        return MapAsStored(stored);
    }

    var row = await EnsureRowAsync(ct);
    return MapAsStored(row);
}

public Task<RoundingSettingsDto> GetLiveAsync(CancellationToken ct = default)
    => GetAsync(ct);
```

Notes:

- Existing-row path: **no tracking** → empty `Entries<BranchRoundingEntity>()` (**AC-1**, kills **A-01**, **A-07** if Attach sneaks in).
- Same scope sees out-of-band updates (**AC-2**, kills **A-01**, **T-STALE**).
- Missing row: fall through to existing `EnsureRowAsync` seed + SaveChanges (**AC-3**, kills **A-03**, **A-04**, **A-05**).
- `GetLiveAsync` remains a forward to `GetAsync` so it cannot silently keep a tracked-only path (**A-02**).
- Do **not** use `AsNoTrackingWithIdentityResolution` + Attach (**A-07**).
- Do **not** change `EnsureRowAsync` seed field values (**A-04**).
- Do **not** change `UpdateAsync` to call the untracked path (**A-06** / **AC-4**).

### 2. UpdateAsync — unchanged write path (FR-004)

Keep `:81-109` as on base: `EnsureRowAsync` (tracked) → mutate → `audit.Stage` → `SaveChangesAsync`.

AC-4 proofs:

- Changing PUT / existing HTTP tests still persist all 6 fields + one audit; no-op zero.
- Same scoped service: `GetAsync` (untracked) then `UpdateAsync` must **not** throw “another instance with the same key is already being tracked”.
- Missing row: `UpdateAsync` still seeds then updates in one request.

### 3. AC-6 — audit HTTP hygiene (FR-006)

**Today** (`HttpTests.cs:180-203`): `:188` `ExecuteDeleteAsync` on AuditLog; then `Assert.Single` over all action rows; no-op uses `before = audits.Count`.

**Target behaviour**:

1. Remove **all** `ExecuteDeleteAsync` on `db.AuditLog` from this file (AC-6: zero anywhere in file).
2. Before changing PUT: `var before = await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction);`
3. After changing PUT: `Assert.Equal(before + 1, await db.AuditLog.CountAsync(...));`
4. Select the **new** entry as latest by Id (or timestamp) — **not** `Single` over all historical rows.
5. Assert `ActorUserId == managerId`; DetailsJson `before.StepToman == 5000`, `after.StepToman == 3000` (PascalCase preserved — F-3 out of scope).
6. No-op PUT: count stays `before + 1`.

Kills **T-AUD-1..3**.

### 4. AC-7 — exact oracle (FR-007) — PRE-LOCKED

**Today** (`PaymentRegressionTests.cs:62-81`):

- `:74` `factory.Clock.SetTehran(2026, 6, 3, 14, 55);` → 55 min → raw 100,833.33 → unrounded 100,833 / collectible 105,000 / rounding 4,167.
- `:79-80` loose `collectible >= unrounded` and `collectible % StepToman == 0`.

**Target** (locked):

1. Keep method name `rounding_example_91667_collect_95000_still_holds_with_c1_defaults`.
2. Change `:74` to `factory.Clock.SetTehran(2026, 6, 3, 14, 50);`.
3. Replace loose asserts with exact:

```csharp
Assert.Equal(91_667, body.GetProperty("unroundedPayableToman").GetInt64());
Assert.Equal(95_000, body.GetProperty("collectibleToman").GetInt64());
Assert.Equal(3_333, body.GetProperty("roundingToman").GetInt64());
```

Loose asserts may remain as extras; exact equalities are mandatory.

Math check: 110,000 × 50/60 = 91,666.66… → billed unrounded **91,667**; Up/5000 → **95,000**; delta **3,333**. Sibling test `:52-56` already locks 50-min unrounded.

Kills **T-ORC-1** (policy Up→Down or step→1000) and **T-ORC-2** (Enabled=false → collectible 91,667).

### 5. New read-path tests (AC-1 / AC-2 / AC-3 / AC-4)

Prefer **new** file `S51_09_RoundingSettingsReadPathTests.cs` under `[Collection("server")]` using existing factory / scope patterns from `S51_09_RoundingSettingsServiceTests` (copy arrange style; **do not** edit helpers).

Suggested cases (names snake_case):

| Test | AC |
| --- | --- |
| `get_async_with_row_present_leaves_branch_rounding_untracked` | AC-1 GetAsync |
| `get_live_async_with_row_present_leaves_branch_rounding_untracked` | AC-1 GetLiveAsync |
| `get_live_async_sees_out_of_band_step_and_direction_change_same_scope` | AC-2 GetLive (**RED on base**) |
| `get_async_sees_out_of_band_step_and_direction_change_same_scope` | AC-2 GetAsync |
| `missing_row_get_async_seeds_exact_defaults_once` | AC-3 |
| `update_async_after_get_async_same_scope_persists_without_tracker_conflict` | AC-4 |
| `update_async_when_row_missing_seeds_and_persists` | AC-4 |

Out-of-band update arrange (either OK):

- `await db.BranchRounding.ExecuteUpdateAsync(s => s.SetProperty(...StepToman, 3000).SetProperty(...Direction, "Down"));` then clear local state if any, **or**
- Second scope loads tracked row, mutates, `SaveChangesAsync`, dispose; first scope calls Get* again.

On base, AC-2 **must fail** (tracked stale Step=5000 / Up). Capture scratch-CI RED evidence before GREEN.

---

## TDD sequence (RED → GREEN)

| Step | Action | Expected |
| --- | --- | --- |
| **R1** | Add AC-2 staleness tests only (product still tracked) | **RED** on base via scratch CI |
| **R2** | Add AC-1 untracked ChangeTracker asserts | **RED** on base (Entries non-empty) |
| **R3** | Add AC-3 missing-row seed tests | May be **GREEN** already on base (seed exists) — still commit before product change per AC-9; they become guards for A-03..A-05 |
| **R4** | Edit AC-7 clock + exact asserts | After clock→50 with exact equals: **GREEN** on base for amounts *if* C1 defaults + billing already correct; if any assert fails, do **not** loosen — investigate. Criteria: RED demo required for AC-2 and for AC-7 *if clock changed* against wrong expectations — the locked edit itself is the oracle fix; prove sibling 50-min path and exact equals hold after edit |
| **R5** | Edit AC-6 audit hygiene | Should stay **GREEN** on base (behaviour unchanged; only assert style) |
| **G1** | Apply untracked `GetAsync` fast path | AC-1 + AC-2 → **GREEN**; AC-3/4/5 still green |
| **G2** | Run full allowed S51_09 suite + `dotnet build -warnaserror` | Green |
| **M*** | Scratch mutants A-01..A-07 + T-* | All non-equivalent killed; revert each |

**Ordering rule (AC-9):** Commit RED tests for AC-1/2/3/6/7 **before** the app read-path change. AC-6/AC-7 test edits may land in the same RED commit as new read-path tests; product hunk only after RED evidence for AC-2 (and AC-1).

---

## Concrete app mutants (Stage 3 scratch; never commit)

| ID | Needle / change | Expect |
| --- | --- | --- |
| **A-01** | Replace untracked fast path with `return MapAsStored(await EnsureRowAsync(ct));` | AC-1 + AC-2 RED |
| **A-02** | `GetLiveAsync` → `MapAsStored(await EnsureRowAsync(ct))` bypassing GetAsync | AC-1/AC-2 GetLive RED |
| **A-03** | Missing branch: skip `Add` or skip `SaveChangesAsync` | AC-3 count≠1 RED |
| **A-04** | Seed `StepToman=1000` or `Direction="Down"` or `Enabled=false` etc. | AC-3 DTO RED |
| **A-05** | Invert null check (`if (stored is null) return Map…` / always EnsureRow insert path incorrectly) | AC-3 second insert / AC-1 / key conflict RED |
| **A-06** | `UpdateAsync` uses `AsNoTracking` load instead of `EnsureRowAsync` | AC-4 fresh GET shows no persist RED |
| **A-07** | After untracked load, `db.Attach(stored)` or `AsNoTrackingWithIdentityResolution` then track | AC-1 and/or AC-4 key-conflict RED |

## Concrete test mutants

| ID | Change | Expect |
| --- | --- | --- |
| **T-STALE** | Revert product to tracked | AC-2 RED |
| **T-AUD-1** | Assert `before` instead of `before+1` after changing PUT | AC-6 RED |
| **T-AUD-2** | Force IsNoOp false / duplicate Stage on no-op path | AC-6 no-op count RED |
| **T-AUD-3** | Wrong ActorUserId or StepToman 5000/3000 | AC-6 RED |
| **T-ORC-1** | Mutate `ToPaymentRoundingPolicy` Direction/Step | AC-7 95,000 RED |
| **T-ORC-2** | Force Enabled=false in policy | AC-7 collectible≠95,000 (91,667) RED |

---

## Verification plan

1. **Build**: `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` and `tests/GameClub.Server.Tests` with `-warnaserror` (via agent scripts / `dotnet build -warnaserror`).
2. **DB tests**: push `agent/scratch/<name>` for RED demos + mutant kills (allowed pre-GO); never use forbidden DB names/ports.
3. **Final**: `scripts/agent/test.sh all` (net10.0) once product+tests green; exact-SHA 5/5 `pull_request` CI.
4. **Fence grep**: diff only allow-list paths; no `ExecuteDeleteAsync` on AuditLog in HttpTests; no Skip; trailing LF / `CRLF=0`.

## Risks / mitigations

| Risk | Mitigation |
| --- | --- |
| Get-then-Update tracker conflict | AC-4 same-scope test; keep Update on EnsureRowAsync |
| Seed ApplyToWallet=true vs Reset false confusion | AC-3 asserts EnsureRow seed literally; don't "fix" to false |
| AC-7 clock-only change without exact asserts | Locked: exact equals mandatory |
| Touching AuditService for F-3 | Forbidden / out of scope |
| Local DB temptation | Scratch CI only; document ports |

## Stage 1 stop line

This plan is **not** authorization to edit `src/**` or `tests/**`. Stage 1 ends after `tasks.md` + `analyze.md`, one specs-only push, and bot-store copy.
