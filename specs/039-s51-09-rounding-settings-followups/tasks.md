# Tasks: S51-09 rounding-settings follow-ups (Issue #94)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-09-rounding-settings-followups`  
**Status**: Stage 1 — tasks authored; **STOP before implement.**  
**Rule**: TDD — **RED** AC-1/AC-2 (and commit AC-3/6/7 test edits) before **GREEN** untracked read path. Fence: `RoundingSettingsService.cs` **read path only** + `S51_09_RoundingSettingsHttpTests.cs` + `S51_09_RoundingSettingsPaymentRegressionTests.cs` + optional `S51_09_RoundingSettingsReadPathTests.cs` + `specs/039-s51-09-rounding-settings-followups/**`. **Forbidden**: other `src/**`, UI/wwwroot, AuditService, helpers/factory, `installer/**`, `scripts/**`, `.github/**`, `package*.json`, `s51-05*` / PR #129, Skip, regex tests. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-9**, **A-01..A-07**, **T-STALE / T-AUD-* / T-ORC-***. Gate: **FULL / `speed-1`**. DDD: logic in service only.

---

## Phase 0 — Gate (before any src/test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/039-s51-09-rounding-settings-followups` (or parent GO) before writing product/test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental non-fence edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `bae6d2b36bfcd809fcf16ff508e71b2fb3648bc0c11a775351bf274b1d0624e2` unchanged; **AC-7** still locked (name + `14:50` + exact 91,667/95,000/3,333)
- [ ] T003 [P] Confirm base SHA `51af5c37808440b17499b4211effb0618064e66b` ancestry; reconfirm `GetAsync`→`EnsureRowAsync` at `:23-27`; `GetLiveAsync` `:30-31`; tracked `EnsureRowAsync` `:143-164`; `UpdateAsync` `:81-109`; HttpTests `ExecuteDeleteAsync` `:188`; PaymentRegression end clock `:74` = `14, 55`; PR #129 / `s51-05*` overlap 0

---

## Phase 1 — RED (read-path + oracle + audit tests; product still tracked)

**Purpose**: Prove staleness / tracking on unfixed service; land AC-6/AC-7 test edits; land AC-3 guards. **No** product edit yet.

- [ ] T1.1 [US1] Add AC-2 tests: same scope `GetLiveAsync` → out-of-band Step 5000→3000 + Direction Up→Down → `GetLiveAsync` expects 3000/`Down` (**RED** on base); mirror for `GetAsync`
- [ ] T1.2 [P] [US1] Add AC-1 tests: after `GetAsync` / after `GetLiveAsync` (fresh scopes, row present) assert `ChangeTracker.Entries<BranchRoundingEntity>()` empty (**RED** on base)
- [ ] T1.3 [P] [US2] Add AC-3: delete row → `GetAsync` seed DTO exact `{true,5000,"Up",true,5000,true}` + count Id=1 == 1; second `GetAsync` count stays 1
- [ ] T1.4 [P] [US2] Add AC-4 guards: `UpdateAsync` after `GetAsync` same scope persists; missing-row `UpdateAsync` seeds+persists (may already green on base — still commit before product change)
- [ ] T1.5 [US3] AC-6: rewrite `changing_put_writes_one_audit_noop_writes_zero` — remove `ExecuteDeleteAsync`; before-count; latest entry; StepToman 5000→3000; no-op keeps before+1; grep file for zero `ExecuteDeleteAsync` on AuditLog
- [ ] T1.6 [US3] AC-7: keep name `rounding_example_91667_collect_95000_still_holds_with_c1_defaults`; change `:74` to `14, 50`; assert exact `91_667` / `95_000` / `3_333`
- [ ] T1.7 [P] Capture scratch-CI **RED** evidence for AC-2 (required) and AC-1; do **not** “fix” by weakening expects; prefer new `S51_09_RoundingSettingsReadPathTests.cs`

**Checkpoint**: Deterministic RED on AC-1/AC-2; AC-6/AC-7/AC-3(/AC-4) tests committed; **0** product hunk yet.

---

## Phase 2 — GREEN product fix (untracked read path)

**Allow-list**: `RoundingSettingsService.cs` read path only.

- [ ] T2.1 [US1] Rewrite `GetAsync` to `AsNoTracking().FirstOrDefaultAsync` fast path → `MapAsStored`; if null → `EnsureRowAsync` then `MapAsStored` (**FR-001..003**; kills A-01)
- [ ] T2.2 [US1] Keep `GetLiveAsync => GetAsync(ct)` (**A-02** guard); do **not** give GetLive a tracked-only body
- [ ] T2.3 [P] [US2] Confirm `UpdateAsync` / `EnsureRowAsync` seed values / parse / `ToPaymentRoundingPolicy` / DTO **unchanged** (diff hunk = read path only)
- [ ] T2.4 [US1] Re-run AC-1 + AC-2 → **GREEN**
- [ ] T2.5 [US2] Re-run AC-3 + AC-4 + existing S51_09 HTTP/service/payment tests → **GREEN** (**AC-5**)

**Checkpoint**: Staleness fixed; tracker empty on reads; writes/seed preserved.

---

## Phase 3 — Preservation + local/CI verify (AC-5 / AC-8)

- [ ] T3.1 [P] Confirm no existing assert deleted/loosened beyond AC-6/AC-7 replacements; no Skip/Delay/regex/source-text; no helper/factory edits (**AC-8**)
- [ ] T3.2 [P] `dotnet build -warnaserror` clean for Server + Server.Tests
- [ ] T3.3 Run allowed S51_09 filters via scratch/`scripts/agent/test.sh` as environment allows; never touch forbidden DBs/ports
- [ ] T3.4 [P] `scripts/agent/test.sh all` once at end (Linux net10.0)

**Checkpoint**: Suite green; non-weakening holds.

---

## Phase 4 — Mutants + CI fence (`speed-1`)

- [ ] V1 **A-01**: restore tracked `EnsureRowAsync` in GetAsync → AC-1/AC-2 RED → revert → green
- [ ] V2 **A-02**: GetLiveAsync calls tracked EnsureRowAsync directly → AC-1/AC-2 GetLive RED → revert → green
- [ ] V3 **A-03**: skip insert or SaveChanges on missing → AC-3 RED → revert → green
- [ ] V4 **A-04**: change any seed field → AC-3 DTO RED → revert → green
- [ ] V5 **A-05**: invert null check / always insert path → AC-3/AC-1/key-conflict RED → revert → green
- [ ] V6 **A-06**: UpdateAsync loads AsNoTracking instead of EnsureRowAsync → AC-4 RED → revert → green
- [ ] V7 **A-07**: Attach / AsNoTrackingWithIdentityResolution on fast path → AC-1 and/or AC-4 RED → revert → green
- [ ] V8 **T-STALE**: tracked revert → AC-2 RED → revert
- [ ] V9 **T-AUD-1..3**: off-by count / no-op audit / actor-StepToman → AC-6 RED → revert
- [ ] V10 **T-ORC-1..2**: policy Up→Down or step→1000 / Enabled=false → AC-7 RED → revert
- [ ] C1 Diff fence: only allow-list paths + `specs/039-*/**`; **0** other `src/**` / helpers / `s51-05*` / installer / scripts / `.github/**` / wwwroot
- [ ] C2 Grep: no Skip; no weakened asserts beyond AC-6/7; no committed mutant; zero `ExecuteDeleteAsync` on AuditLog in HttpTests; no UI copy churn
- [ ] C3 Trailing LF / `CRLF=0` on touched text files
- [ ] C4 `pull_request` CI: **5/5 green** on exact Stage 3 SHA → `speed-1`

**Checkpoint**: 0 non-equivalent app survivors; T-* kills documented; fence clean; CI 5/5.

---

## Phase 5 — Polish / close

- [ ] T5.1 [P] Record RED→GREEN + mutant kill evidence as parent requires (bot store / PR body in implement stage)
- [ ] T5.2 [P] Reconfirm zero UI / API-shape / AuditService / F-3 / concurrency-race “fixes”
- [ ] T5.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all src/test work.
- Phase 1 RED (and AC-6/7/3 commits) before Phase 2 GREEN.
- Phase 3 after GREEN.
- Phase 4 mutants after green suite; scratch-only, never commit mutants.
- Phase 5 last.

## Parallel opportunities

- T001–T003 parallel in Phase 0.
- T1.1–T1.6 may be authored together in one RED commit set; AC-2 evidence is the critical RED proof.
- V1–V10 sequential on scratch branches (or one-at-a-time) to avoid cross-contamination.
- C1–C3 parallel after mutants.

## Task count (checkbox items excl. headers)

**37** — T000–T003 (4), T1.1–T1.7 (7), T2.1–T2.5 (5), T3.1–T3.4 (4), V1–V10 (10), C1–C4 (4), T5.1–T5.3 (3).
