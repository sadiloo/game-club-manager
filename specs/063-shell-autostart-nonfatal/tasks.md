# Tasks: Shell autostart registry failure is non-fatal (P0)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/shell-autostart-nonfatal`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first** on base `8817b74f`, then GREEN on allow-list only. **ZERO** regex/source-text production proofs. Do **not** answer clarify questions in this file — blocked on `clarify-questions.md`.

**Implement unlock**: explicit `APPROVED: implement specs/063-shell-autostart-nonfatal` **and** locked clarify answers.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm implement approval token + clarify Q1–Q3 locked in `spec.md` § Clarifications
- [ ] T001 [P] Re-read Stage 3 allow-list (`plan.md`); working tree matches fence
- [ ] T002 [P] Confirm base ancestry `8817b74fa4b80faac0e60fec2702bef6c01aef2b`; reproduce investigation lines (`AutostartRegistry.cs:129-132`, `MainWindow.xaml.cs:148-149`)
- [ ] T003 [P] Record clarify routing: Q1 product (صادق), Q2/Q3 technical (بن / coordinator)

**Checkpoint**: No code until T000 + clarify lock.

---

## Phase 1 — RED tests (no production green yet)

### US1 — MainWindow load survives store throw

**Harness**: `[Collection("windows-shell-sta")]`, `[Trait("Category", "WindowsShell")]`, `WpfStaApplicationFixture` (same as `ShellPlanAIntegrationTests`).

- [ ] T1.1 [US1] NEW `ThrowingAutostartStore` implementing `IAutostartStore`; `SetRunValue` → `UnauthorizedAccessException`; `GetRunValue` → null; `IsOptedOut` → false
- [ ] T1.2 [US1] NEW test `shell_load_continues_when_autostart_set_value_unauthorized` — assign `AutostartRegistry.Store`, show `MainWindow`, assert post-load readiness (`WebViewReadyForTests` or equivalent observable) — **must FAIL on base** (crash or assertion)
- [ ] T1.3 [P] [US1] Same test with `SecurityException` and `IOException` throws if FR-001 requires tri-catch — **FAIL on base**
- [ ] T1.4 [US1] Assert warning logged per clarify **Q2** outcome (file tail or injected sink) — **FAIL on base** until logging exists

**Checkpoint**: T1.2 fails for the right reason on `8817b74f`. No `Skip`. No catch in product yet.

---

## Phase 2 — GREEN product (allow-list)

### Domain / application

- [ ] T2.1 [US1] `AutostartRegistry`: add `TryEnsureDefaultOn` / `TryEnsureDefaultOn(string exePath)` — invoke existing `EnsureDefaultOn` logic inside try/catch (`UnauthorizedAccessException`, `SecurityException`, `IOException`); log warning (Q2 text); never rethrow
- [ ] T2.2 [US1] `MainWindow.OnLoadedAsync`: replace `AutostartRegistry.EnsureDefaultOn()` with Try* API (`MainWindow.xaml.cs:148`)
- [ ] T2.3 [P] [US1] Optional `ShellSeams` log delegate if Q2=B — wire `ShellFileLog` through seam for tests
- [ ] T2.4 [US2] If Q3=A: wrap `AutostartRegistry.SetEnabled` tray path (`ShellTrayHost.cs:94-96`) with same fault tolerance; if Q3=B/C skip or document

**Checkpoint**: T1.x GREEN. `OnLoadedAsync` has no unhandled autostart escape.

---

## Phase 3 — Mutants (zero survivors)

- [ ] T3.1 NEW `scripts/windows/shell-autostart-nonfatal-mutant-suite.ps1` (temp-copy; never mutate tracked tree)
- [ ] T3.2 Run M1–M6 (`plan.md` § Mutants); each RED on mutant, GREEN on revert; save log under `artifacts/shell-autostart-nonfatal/` or spec dir evidence

| Mutant | Task |
| --- | --- |
| M1 remove catch | T3.2a — killed by T1.2 |
| M2 wrong exception type | T3.2b — killed by T1.2 |
| M3 rethrow | T3.2c — killed by T1.2 |
| M4 skip WebView | T3.2d — killed by T1.2 |
| M5 no log | T3.2e — killed by T1.4 |
| M6 bypass Try* | T3.2f — killed by T1.2 |

---

## Phase 4 — Regression & gates

- [ ] T4.1 [P] `scripts/agent/build.sh src/GameClub.Shell/GameClub.Shell.csproj`
- [ ] T4.2 [P] `scripts/agent/build.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj`
- [ ] T4.3 `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter "FullyQualifiedName~Autostart"`
- [ ] T4.4 Windows job / local: run new + existing autostart integration tests (`shell_first_run_enables_checkpoint_shell_run_value`, `shell_autostart_uncheck_removes_run_value`) — still GREEN
- [ ] T4.5 `scripts/agent/test.sh all` (once, end of implement turn)
- [ ] T4.6 `scripts/agent/check-branch-final-newlines.sh 8817b74fa4b80faac0e60fec2702bef6c01aef2b`
- [ ] T4.7 Encoding audit on touched `.ps1` / `.iss` if any

---

## Phase 5 — Strategic follow-ups (only if clarify Q1 ≠ C)

**Blocked on Q1 answer — do not start without new spec/amendment.**

- [ ] T5.1 [Q1=A] Installer: elevated `HKLM\...\Run` `CheckpointShell` + Shell read-only verify — `CheckpointServer.iss` + postinstall script; acceptance assertion
- [ ] T5.2 [Q1=B] Explicit HKCU-only policy doc + remove stale-path rewrite behaviour if product wants pure per-user
- [ ] T5.3 [Q1=A|B] Update `spec.md` clarifications + migration note for cafes with existing HKCU values

---

## Dependencies

```text
Phase 0 → Phase 1 (RED) → Phase 2 (GREEN) → Phase 3 (mutants) → Phase 4 (gates)
Phase 5 parallel only after Q1 ≠ C and separate approval
```
