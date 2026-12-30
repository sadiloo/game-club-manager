# Tasks: GuardWatchdogLog concurrent write loss (`PIPE_TIMELINE` seq gaps)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/guard-watchdog-log-concurrency`  
**Status**: Stage 1 — tasks authored; **STOP before implement.**  
**Rule**: TDD — **RED tests first** on real Windows `net48`, then GREEN allow-list only. Fence: `src/GameClub.Kiosk.Guard/GuardWatchdogLog.cs` + `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/GuardWatchdogLogTests.cs` (+ optional `GuardWatchdogTimelineReader.cs`) + `specs/030-firewall-fifo-reassert-flake/**`. **0** `InternetPipeServer.cs`, **0** `WindowsPcInternetGuardPersistenceIntegrationTests.cs`, **0** Lane 2 (`KioskRuntimeInternetApplyTests.cs` / `specs/029-*/**`), **0** installer/Server/Core. No Sleep/Delay workarounds in tests/server; no Skip; no weakened asserts; no regex-as-proof; no unbounded retry in Append. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-6** and **M-01..M-05**. Gate: **Full Product Mutant Gate** + 5/5 PR CI.

---

## Phase 0 — Gate (before any product/test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/030-firewall-fifo-reassert-flake` (or parent GO) before writing product/test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / `tests/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `5aea6dccde21f7e6e7d63c9f71815ad6f407379818bb4319d6c343917431397b` unchanged
- [ ] T003 [P] Confirm base SHA `06d4b1e1a632e369043df749d89cf8f600bf0dc8` ancestry; confirm `InternalsVisibleTo` already names `GameClub.Kiosk.Windows.IntegrationTests` (`GameClub.Kiosk.Guard.csproj:4` / `:30-33`); confirm **0** planned overlap with Lane 2 / PipeServer / persistence test

---

## Phase 1 — RED tests (no product green yet)

**Purpose**: Prove AC-1..AC-5 gaps on base / unsync shim before durable writer exists. Must run on **real Windows `net48`**.

### US1 / US2 / US3 — GuardWatchdogLogTests (AC-1..AC-5)

- [ ] T1.1 [P] [US1] Add `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/GuardWatchdogLogTests.cs` under `#if NET48` with class/method `[Trait("Category", "PcInternetFirewall")]` so `-PcInternetFirewallOnly` executes it
- [ ] T1.2 [P] [US1] RED AC-1: ≥16 barrier-synced threads × ≥100 `AppendToPath` each (≥1600) → assert all lines present, 0 lost, 0 corrupted/interleaved — expect fail on unsync `File.AppendAllText` (**M-01** kill path)
- [ ] T1.3 [P] [US2] RED AC-2: background exclusive `FileShare.None` hold ~80–150 ms while `AppendToPath` runs → line must persist; expect fail without retry (**M-02**)
- [ ] T1.4 [P] [US3] RED AC-3: concurrent reader with `FileShare.ReadWrite | FileShare.Delete` (or `ReadWrite`) while appending → must not sharing-violate / must read line; expect fail under `FileShare.Read`-style writer (**M-03**)
- [ ] T1.5 [P] [US2][US3] RED AC-4 / AC-5: permanent lock or invalid path → no unhandled throw + lock released (later valid append OK); missing nested dir create + exact `O` timestamp / newline / UTF-8 no BOM — wire asserts that will kill **M-04** / **M-05**
- [ ] T1.6 [P] Confirm no `[Fact(Skip=…)]`, no unbounded retry in tests, no Sleep/Delay used to paper over product races in forbidden files; behavioural asserts only (no regex/source-text proof of concurrency)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons on Windows net48 (RED). No product green. Optional thin `AppendToPath` shim routing to original `File.AppendAllText` is allowed only to make RED compile — must not yet add lock/retry/share fix.

---

## Phase 2 — GREEN product writer (AC-1..AC-5)

**Target file**: `src/GameClub.Kiosk.Guard/GuardWatchdogLog.cs` **ONLY**.

- [ ] T2.1 [US1] Introduce `internal static void AppendToPath(string path, string message)` and route `Append(string)` → `AppendToPath(LogPath, message)`
- [ ] T2.2 [US1] Add in-process synchronization around create-dir + write + retry for each call (**AC-1**, **M-01**)
- [ ] T2.3 [US3] Write via `FileStream` `FileMode.Append` / `FileAccess.Write` / `FileShare.ReadWrite | FileShare.Delete` with UTF-8 no BOM `StreamWriter` (**AC-3**, **M-03**)
- [ ] T2.4 [US2] Bounded `IOException` retry with short backoff (strict maxAttempts ≥ 2; covers ~80–150 ms exclusive hold; **no unbounded loop**) (**AC-2**, **M-02**, **FR-009**)
- [ ] T2.5 [US3] Keep `Directory.CreateDirectory` for parent; exact format `"{DateTime.UtcNow:O} {message}{Environment.NewLine}"` (**AC-5**, **M-04**, **M-05**)
- [ ] T2.6 [US2] Outer non-fatal catch after exhausted retries / invalid path; ensure lock released on all paths so subsequent valid appends succeed (**AC-4**, **M-05**)
- [ ] T2.7 [US1][US2][US3] Re-run T1.2–T1.5 on Windows net48 → GREEN

**Checkpoint**: Durable logger; AC-1..AC-5 green on Windows; Linux Guard build still compiles.

---

## Phase 3 — Optional reader share parity + AC-6 consumers

- [ ] T3.1 [P] [US4] Optional: `GuardWatchdogTimelineReader.ReadLinesSince` (`:96`) add `| FileShare.Delete` to match `ReadAllTextWithShare` (`:64-68`) — harness only
- [ ] T3.2 [US4] On Windows firewall phase: confirm `internet_pipe_mutating_apply_fifo_during_early_reassert_hold` passes with both `pipe_request_hold_release ticket=0` and `ticket=1` present (**AC-6.1**) — **do not edit** the persistence test
- [ ] T3.3 [US4] Confirm `GuardWatchdogLogTests` execute under `Category=PcInternetFirewall` and pass (**AC-6.2**)
- [ ] T3.4 [US4] Scan firewall-phase `watchdog.log` for **0** `PIPE_TIMELINE seq=` gaps (**AC-6.3**)

**Checkpoint**: Existing FIFO hold test green via product fix; new tests in firewall category; 0 seq gaps.

---

## Phase 4 — Mutants + full CI (AC-6.4) + fence

- [ ] V1 M-01: remove in-process lock / revert unsync `File.AppendAllText` → AC-1 red → revert → green
- [ ] V2 M-02: `maxAttempts = 1` / remove IOException retry → AC-2 red → revert → green
- [ ] V3 M-03: `FileShare` → `None` or `Read` → AC-3 red → revert → green
- [ ] V4 M-04: remove `Directory.CreateDirectory` → AC-5 red → revert → green
- [ ] V5 M-05: rethrow on permanent failure **or** drop UTC `O` prefix / `Environment.NewLine` → AC-4 / AC-5 red → revert → green
- [ ] C1 Diff fence: only `GuardWatchdogLog.cs` + `GuardWatchdogLogTests.cs` (+ optional `GuardWatchdogTimelineReader.cs`) + `specs/030-*/**`; **0** PipeServer / persistence test / Lane 2 / installer / Server / Core
- [ ] C2 Grep: no Sleep/Delay workarounds in forbidden files; no Skip; no weakened `Assert.Equal(2, holdReleases.Count)`; no regex-as-concurrency-proof; Append retry strictly bounded
- [ ] C3 Windows `pull_request` CI: **5/5 green** on exact Stage 3 SHA (**AC-6.4**)
- [ ] C4 [P] Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: All mutants killed on real Windows net48; fence clean; 5/5 CI green.

---

## Phase 5 — Polish

- [ ] T5.1 [P] Reconfirm classification remains **REAL PRODUCT DEFECT** in `GuardWatchdogLog.cs` — Full Product Mutant Gate (not test-only / not t1566)
- [ ] T5.2 [P] Record mutant + CI + 0-seq-gap evidence as parent requires (bot store / PR body in implement stage)
- [ ] T5.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all product/test work.
- Phase 1 RED (Windows) before Phase 2 GREEN.
- Phase 3 after GREEN (AC-6 consumers).
- Phase 4 after GREEN; C3 needs full PR CI; V1–V5 need Windows net48.
- **M-01..M-05** are mandatory behavioural kills (empirical).

## Implementation strategy

1. Gate → RED GuardWatchdogLogTests on Windows (AC-1..AC-5).
2. GREEN AppendToPath (lock + share + bounded retry + format/dir + non-fatal).
3. Optional reader Delete share; confirm FIFO hold + 0 seq gaps.
4. Mutants + 5/5 CI + fence.
5. Never edit PipeServer / persistence test / Lane 2; never fake-green; never unbounded retry.

## Notes

- Product retry backoff Sleep inside `AppendToPath` is allowed (AC-2); Sleep/Delay in `WindowsPcInternetGuardPersistenceIntegrationTests` / `InternetPipeServer` to space out writers is **forbidden**.
- `InternalsVisibleTo` already covers the Windows integration test assembly — do not drive-by edit the csproj unless a real build break appears.
- Linux build of Guard is compile-only; do not claim mutant or RED/GREEN proof from Linux.
