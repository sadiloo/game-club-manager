# Tasks: FakeKioskHubTransport HeartbeatCallCount race (`latch_fast_path` SyncContext flake)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/kick-latch-transport-flake`  
**Status**: Stage 3 implement complete (ADJ-1..ADJ-5). Local proof recorded in bot `stage3-verification.md`. **NO PR** this push.  
**Rule**: Test-only TDD — scratch **RED** injection first (`t1566`), then GREEN fake/wait fix. Fence: `tests/GameClub.Kiosk.Core.Tests/**` + `specs/032-kick-latch-transport-flake/**` only. **`0 src/**`** (unless AC-2 PRODUCT reclass), **`0 installer/**`** (Lane 1), **`0 .github/**`**. No Sleep/Delay polling as fix; no timeout bumps; no Skip; no retries; no weakened/removed AC-2. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-7** and **M-01..M-05**. Gate: **`t1566` TEST-ONLY fast gate** + scratch RED→GREEN + exact-SHA 5/5 CI.

---

## Phase 0 — Gate (before any test/fake edit)

- [x] T000 Confirm explicit `APPROVED: implement specs/032-kick-latch-transport-flake` (or parent GO) before writing test/fake code
- [x] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / `installer/**` / `.github/**` edits from Stage 1
- [x] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `b7fa28074c20a4f1934013f06fc691cab4b50b9a87affb54cb649395b737a919` unchanged
- [x] T003 [P] Confirm base SHA `cc05470f1c92c45339d929208c46e0c29b24de53` ancestry; reconfirm AC-4 audit (1 MUST-FIX at PendingKickLatch `:804-806`; candidates COUNT-ONLY; ALREADY-OK TCS sites); confirm **0** planned overlap with Lane 1 `installer/**`

---

## Phase 1 — RED scratch demo (`t1566`)

**Purpose**: Prove the count-before-handler race deterministically. Injection is **scratch-only / not committed**.

- [x] T1.1 [P] [US1] Add scratch-only gate in `FakeKioskHubTransport.InvokeAsync("Heartbeat")` between `HeartbeatCallCount++` (`:65`) and handler await (`:74`) — e.g. test-only delay hook released after the test observes count advance
- [x] T1.2 [US1] Run `latch_fast_path_does_not_resume_on_captured_synchronization_context` against **unfixed** wait (`:804`) under injection → expect RED with `"prompted Invoke did not enter handler"` (`:805`)
- [x] T1.3 [P] Capture RED evidence for parent / bot store as required; do **not** commit the injection

**Checkpoint**: Deterministic RED on pre-fix SyncContext fact. No GREEN yet. No committed injection.

---

## Phase 2 — GREEN fake + SyncContext wait (AC-1..AC-3)

**Allow-list**: `FakeKioskHubTransport.cs` + `KioskHeartbeatPendingKickLatchTests.cs` (MUST-FIX).

- [x] T2.1 [US2] Make `HeartbeatCallCount` thread-safe (`Interlocked` / `Volatile`); preserve count-per-Invoke on both `HeartbeatHandler` and `HeartbeatRequestHandler` paths (**AC-3**)
- [x] T2.2 [P] [US2] Optionally expose fake handler-entered / completed signal if chosen as the shared AC-1 mechanism (**AC-3**)
- [x] T2.3 [US1] Change SyncContext fact (`:804-806`) to wait on handler-entry signal (TCS inside handler or fake signal), **not** `HeartbeatCallCount`, before reading `postsAtPromptedInvokeEntry` (**AC-1**)
- [x] T2.4 [US1] Keep `Assert.Equal(0, Volatile.Read(ref postsAtPromptedInvokeEntry))` verbatim in meaning (**AC-2**); keep "did not enter handler" failure mode for true non-entry
- [x] T2.5 [US1] Re-run under same scratch injection → GREEN; remove injection (still not committed) (**RED→GREEN**)
- [x] T2.6 [P] [US1] If AC-2 fails with **real** `PostCount != 0` after correct wait → **STOP**, reclassify PRODUCT, escalate (do not claim `t1566` close)

**Checkpoint**: SyncContext fact green under injection; fake count safe; AC-2 still strong; `0 src/**` unless reclass.

---

## Phase 3 — Sibling audit apply (AC-4) + forbidden tactics (AC-5)

- [x] T3.1 [US3] Re-walk `rg HeartbeatCallCount tests/GameClub.Kiosk.Core.Tests/**` vs plan audit table; confirm still **1 MUST-FIX** (or fix any newly found MUST-FIX the same way)
- [x] T3.2 [P] [US3] Leave COUNT-ONLY sites unchanged (`PendingKickLatch` `:60`, `:201`, `:212`, `:254`, `:305`, `:404`, `:431`, `:494`, `:578`, `:648`; `ConnectedKick` `:35`, `:77`, `:163`, `:192`; Reconnect / InternetApply count uses)
- [x] T3.3 [P] [US3] Do not regress ALREADY-OK TCS waits (`ac2` `:137-163`, `ac5` `:327-361`, ConnectedKick in-flight `:97-134`, reconnect `seenSession`, etc.)
- [x] T3.4 [P] Confirm no Sleep/Delay polling added as race fix; no timeout bumps; no Skip; no retries; no weakened/removed asserts (**AC-5**)

**Checkpoint**: AC-4 table honored; AC-5 clean.

---

## Phase 4 — Local stability + mutants + CI (AC-6, AC-7, M-01..M-05)

- [x] T4.1 [US4] Run `KioskHeartbeatPendingKickLatchTests` **50×** green on net10 (`scripts/agent/test.sh … --filter FullyQualifiedName~KioskHeartbeatPendingKickLatchTests`) (**AC-6**)
- [x] T4.2 [US4] Run full `GameClub.Kiosk.Core.Tests` (then `scripts/agent/test.sh all` once at end) green (**AC-6**)
- [x] T4.3 [P] [US4] Windows CI path: net48 coverage via PR CI (local Linux cannot execute net48 runtime) (**AC-6** / **AC-7**)
- [x] V1 M-01: remove `ConfigureAwait(false)` / capturing resume on fast path (`KioskRuntime.cs:543`) → AC-2 red → revert → green (scratch)
- [x] V2 M-02: prompted Connected kick not dispatched / fast path skipped → test red → revert → green (scratch)
- [x] V3 M-03: duplicate prompted Invoke per kick → count asserts red → revert → green (scratch)
- [x] V4 M-04: SyncContext restore / before-publish hook ordering broken → asserts red → revert → green (scratch)
- [x] V5 M-05: revert test wait to `HeartbeatCallCount` → scratch injection RED → restore fix → green
- [x] C1 Diff fence: only `tests/GameClub.Kiosk.Core.Tests/**` + `specs/032-*/**`; **0** `src/**` / `installer/**` / `.github/**`
- [x] C2 Grep: no Sleep/Delay race workaround; no Skip; no weakened AC-2; no committed injection hook
- [ ] C3 `pull_request` CI: **5/5 green** on exact Stage 3 SHA incl. windows net48 and net10 (**AC-7**) — pending after Stage 3 push (NO PR this stage; parent opens/gates CI)
- [x] C4 [P] Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: Mutants killed; fence clean; 5/5 CI; `t1566` evidence complete.

---

## Phase 5 — Polish

- [x] T5.1 [P] Reconfirm classification remains **CONDITIONAL TEST-ONLY (`t1566`)** — or document PRODUCT reclass if AC-2 real `PostCount != 0`
- [x] T5.2 [P] Record scratch RED→GREEN + mutant + CI evidence as parent requires (bot store / PR body in implement stage)
- [x] T5.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all test/fake work.
- Phase 1 RED (scratch) before Phase 2 GREEN.
- Phase 3 audit after GREEN (confirm no missed MUST-FIX).
- Phase 4 after GREEN; C3 needs full PR CI; V1–V5 scratch then restore.
- **M-01..M-05** are mandatory behavioural kills (empirical).

## Implementation strategy

1. Gate → scratch injection RED on SyncContext fact (`t1566` evidence).
2. GREEN: Interlocked count + handler-entry wait; keep AC-2.
3. Confirm sibling audit; no forbidden tactics.
4. 50× + suite + mutants + 5/5 CI + fence.
5. Never commit injection; never touch installer/Lane 1; never weaken AC-2; escalate if real `PostCount != 0`.

## Notes

- Prefer matching existing TCS-in-handler patterns (`ac2` / `ac5`) if that is the smallest AC-1 fix; fake-level signal is fine if it also serves AC-3 cleanly.
- Linux proves net10; Windows CI proves net48 — do not claim net48 local runtime on Linux.
- Product latch lines (`KioskRuntime.cs:539-544`) are mutant targets only under TEST-ONLY scratch.
)
