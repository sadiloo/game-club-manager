# Tasks: Guard restart tamper seam (Issue #80 / test4)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + [follow-ups.md](./follow-ups.md)  
**Branch**: `cursor/guard-restart-tamper-seam`  
**Status**: Stage 2 — **STOP before implement**. Do **not** mark T000 complete or write production/test code until explicit `APPROVED: implement 045-guard-restart-tamper-seam`. **NO PR** this Stage 2 push.  
**Rule**: Lean-gate TDD under allow-list **only**. Cover **AC-1..AC-9**, **OC-1..OC-6**. Gate: 3× RED on real Windows net48 + exact-SHA Windows CI GREEN; `0 src/**`.

### Implementation file fence (verbatim — Stage 3)

**Allowed**:
- `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsPcInternetGuardPersistenceIntegrationTests.cs`
- New helper file(s) under `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/`
- `specs/045-guard-restart-tamper-seam/**`

**Forbidden**: `src/**` (under OC-1 = A); `.github/workflows/**`; `scripts/**` (including `scripts/agent/**`); `.cursor/rules/**`; `specs/044-scratch-ci-hardening/**`; any other test project; unmerged r2 `FirewallTamperRaceGate` / `tolerateNonZeroExit: true` retry; committed `/tmp/dev28-artifact` contents.

No Skip; no retry-as-hide; no `tolerateNonZeroExit: true` on tamper; no sleep-as-settle for the new seam; no weakened/deleted asserts; no UI copy/layout.

---

## Phase 0 — Gate (before any test/helper edit)

- [ ] T000 Confirm explicit Stage 3 GO / `APPROVED: implement 045-guard-restart-tamper-seam` before writing test/helper code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md` / spec fence; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions**; **OC-1..OC-6** locked (**OC-2 = A**); criteria sha256 `67cb2220c11453d8629810b8b4ad4ac549e7731ab4ecbd8d95719a05c3f3b697` unchanged
- [ ] T003 [P] Confirm base SHA `ce9e46f6f63f338188e2023117d8f8f323252737` ancestry
- [ ] T004 [P] Reconfirm AC-1 lock: DEV-28 = PowerShell exit 1 at tamper `:192` (not Sanity `:193`); no Guard product defect in failing window

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED-first deterministic seam (scratch / disposable)

**Purpose**: Force the unfixed `:192` tamper path to fail every time via handshake barrier (**OC-3**, **OC-2 = A**, **AC-2**, **AC-3**).

- [ ] T1.1 [US1] Add new Guard test helper (not named `FirewallTamperRaceGate`) that establishes a competing firewall state capable of defeating `TamperOpenEgressScript`, exposes an **engaged marker**, and cleans up on dispose
- [ ] T1.2 [US1] Wire helper around the `:192` region: start → **await engaged marker** (no sleep/timed hold) → existing `WindowsIntegrationRunPowerShell.Run(TamperOpenEgressScript)`
- [ ] T1.3 [US1] On real Windows net48, capture **3 consecutive** RED failures (**OC-5**): body reached; failure is own exception/assertion from non-zero tamper exit (class of `PowerShell exit 1`); not missing `CHECKPOINT_KIOSK_SID` / setup
- [ ] T1.4 [P] Follow scratch-workflow rules if using `agent/scratch/*`: delete after capture; paste deletion evidence; do not merge scratch commits into the implement PR head as the sole GREEN proof

**Checkpoint**: 3/3 RED evidence recorded. No GREEN claims yet.

---

## Phase 2 — GREEN event-based sync (TDD)

**Allow-list**: same test file + new helper(s). Preserve all asserts (**AC-4**, **AC-5**).

- [ ] T2.1 [US2] Add event-based synchronisation so that with the seam still engaged in the RED ordering (or proving the order it guards), the tamper completes with observed exit 0 and egress open (`:193` still required) before guard2 start — wait on marker / observed exit / egress / Guard timeline only
- [ ] T2.2 [US2] Forbidden check: no new `Task.Delay`/`Start-Sleep` settles for the seam; no raised timeouts/budgets as the fix; no `tolerateNonZeroExit: true` on tamper; no catch-ignore; no Skip/Flaky; no weakened/removed asserts at `:152`, `:175`, `:188-190`, `:193`, `:240`, `:244-246`, `:263`
- [ ] T2.3 [US2] Confirm early-OFF reassert-before-`pipe_ready` intent intact: `guard.restart launched_pid_` once; pipe handling order; tamper really opened egress (**AC-5**)
- [ ] T2.4 [US3] Helper dispose + fixture cleanup leave 0 background PowerShell / restored firewall state as today (**AC-7**)
- [ ] T2.5 [P] [US2] Do **not** change `:182` `Task.Delay(500)` or `:250` 500 ms poll (**OC-6** → follow-ups.md)

**Checkpoint**: Target fact green locally/scratch with seam; asserts undiminished.

---

## Phase 3 — Sibling + fence + CI proof

- [ ] T3.1 [US3] Run full `pc internet firewall integration` job facts in the same file; sibling tamper `:317-318` green (**AC-7**)
- [ ] T3.2 [US3] `git diff ce9e46f6..HEAD -- src/` empty (**AC-6**); if not → STOP / escalate FULL
- [ ] T3.3 [US3] `git diff --name-only` ⊆ Stage 3 allow-list; **0** overlap with PR #135 paths (**AC-9**)
- [ ] T3.4 [US2] Exact-SHA `ci.yml` green including `windows-2022 kiosk integration` → `pc internet firewall integration` (**AC-8**); scratch green alone is not sufficient
- [ ] T3.5 [P] Confirm no `/tmp/dev28-artifact` or TRX/log binaries committed

**Checkpoint**: Lean gate complete; ready for review merge.

---

## Phase 4 — Paperwork

- [ ] T4.1 [P] Update spec/plan status notes only if Stage 3 outcomes require (still under `specs/045-guard-restart-tamper-seam/**`)
- [ ] T4.2 [P] Leave OC-6 delay replacement in [follow-ups.md](./follow-ups.md); do not expand scope

---

## Dependencies (summary)

```text
T000 → T001..T004 → T1.* (RED) → T2.* (GREEN) → T3.* (CI/fence) → T4.*
```

Parallel `[P]` tasks within a phase may run together after the phase gate.

## Notes

- **STOP before implement** remains in force for Stage 2: T000 must stay unchecked until بن GO.
- If RED cannot force exit ≠ 0 with a real competing firewall state, do **not** invent a fake exit wrapper that skips the real script — escalate design to بن (OC-3 allows justified alternate only if real script still runs and real result is observed).
