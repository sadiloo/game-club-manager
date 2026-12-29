# Implementation Plan: Shell autostart registry failure is non-fatal

**Branch**: `cursor/shell-autostart-nonfatal` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: PLAN brief sha256 `f01268056e0d2293a3d2b7ee1617e64b453e347057a650e104e6f926fadb1375`.

**Stage**: Plan + tasks only. **STOP before implement**. **NO PR** this lane until explicit implement approval.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Summary

Field crash: `UnauthorizedAccessException` in `RegistryAutostartStore.SetRunValue` (`AutostartRegistry.cs:129-132`) during `MainWindow.OnLoadedAsync` (`MainWindow.xaml.cs:148`) — unhandled, process exit.

**Verified hive**: **HKCU** `Software\Microsoft\Windows\CurrentVersion\Run`, value `CheckpointShell` — not HKLM. Elevation is not required for the write in normal HKCU policy; denial still occurs (group policy, ACL, damaged profile, security software).

**P0 fix (pending clarify Q1 option C or equivalent)**: Application-level `TryEnsureDefaultOn` (name TBD) catching registry failures, logging via `ShellFileLog`, never blocking WebView startup. **TDD**: RED integration/unit test with throwing `IAutostartStore` before production catch exists.

**Strategic options** (installer-owned HKLM vs per-user HKCU vs non-fatal-only) are **clarify Q1** — this plan sequences tasks for the **minimal non-fatal path** first; Q1=A or B would add installer and/or hive tasks in a follow-up implement phase.

---

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Shell` **net48** (WPF + WebView2) |
| Domain | `IAutostartStore`, `AutostartRegistry` (`src/GameClub.Shell/Shell/AutostartRegistry.cs`) |
| Application | `MainWindow.OnLoadedAsync` (`MainWindow.xaml.cs:138-149`); tray `ShellTrayHost.ToggleAutostart` (`ShellTrayHost.cs:94-96`) |
| Infrastructure | `RegistryAutostartStore` (HKCU Run + opt-out DWORD) |
| Logging | `ShellFileLog.Write` (`ShellFileLog.cs:9-21`) — already swallow log failures |
| Testing | `GameClub.Shell.Tests` (net10, linked Shell helpers); `GameClub.Shell.Windows.IntegrationTests` net48 STA `[Category=WindowsShell]` |
| CI | `scripts/windows/ci-shell.ps1` — real registry writes in `shell_first_run_enables_checkpoint_shell_run_value` |
| Constraints | Behavioural tests only (no source-regex proofs); zero invented Persian UI copy |

---

## DDD layering (Stage 3)

```text
┌─────────────────────────────────────────────────────────┐
│ Application (MainWindow, ShellTrayHost)                 │
│   calls AutostartRegistry.TryEnsureDefaultOn()           │
│   (or IAsync-safe sync wrapper) — never raw Ensure…     │
└───────────────────────────┬─────────────────────────────┘
                            │
┌───────────────────────────▼─────────────────────────────┐
│ Domain / service (AutostartRegistry static façade)      │
│   EnsureDefaultOnCore(store) — business rules unchanged   │
│   TryEnsureDefaultOn — catch registry/policy failures,  │
│     map to advisory outcome + log message                 │
└───────────────────────────┬─────────────────────────────┘
                            │
┌───────────────────────────▼─────────────────────────────┐
│ Infrastructure (RegistryAutostartStore : IAutostartStore) │
│   HKCU Run / CheckpointShell / CheckpointShellDisabled    │
└─────────────────────────────────────────────────────────┘
```

**Invariant**: Persistence rules (opt-out, path normalization, quote format) stay in `EnsureDefaultOn` / `SetEnabled`; only the **caller-facing** entry adds fault tolerance.

**Optional refinement**: Return type `AutostartRegistrationResult` (Succeeded / FailedLogged) for testability without parsing log files — still maps to same FR-001 behaviour.

---

## TDD strategy

### RED (before production catch)

**Primary (behavioural, Windows integration)** — `GameClub.Shell.Windows.IntegrationTests`:

1. `ThrowingAutostartStore : IAutostartStore` in test project — `SetRunValue` throws `UnauthorizedAccessException`; other members minimal/no-op.
2. Test `shell_load_survives_autostart_unauthorized_access` (name TBD):
   - `AutostartRegistry.Store = throwingStore` (existing internal setter `:22`).
   - `FakeShellSeams.RestoreProduction()` if needed (pattern from `shell_first_run_enables_checkpoint_shell_run_value` `:37-39`).
   - Show `MainWindow`, wait for `WebViewReadyForTests` or bounded delay + assert poller/tray constructed (mirror `:44-51` timing).
   - Assert process did not hit `App` unhandled handler for this scenario (no `UNHANDLED_EXCEPTION` substring in today’s log file **if** Q2 selects file assertion — else assert outcome only per Q2).

**Secondary (Linux-fast, optional)** — if Q2 allows log injection:

- Unit test on `TryEnsureDefaultOn` with `MemoryAutostartStore` subclass throwing + `Action<string>` log capture injected via new production seam (see § Seams).

**RED proof on base `8817b74f`**: Integration test must **fail** (crash or Xunit failure) before FR-001 code exists.

### GREEN

- Implement `TryEnsureDefaultOn` (or wrap `EnsureDefaultOn` in try/catch at single application boundary — prefer **one** domain method to avoid duplicate catch blocks).
- `OnLoadedAsync` calls safe API only (`MainWindow.xaml.cs:148`).

### REFACTOR

- Share catch/log helper between `OnLoadedAsync` and tray toggle if Q3 = A.

---

## Seams (minimal)

| Seam | Status on base | Stage 3 change |
| --- | --- | --- |
| `AutostartRegistry.Store` | Exists (`:22`) | Used by RED test |
| `ShellFileLog.Write` | Static | Prefer **optional** `ShellSeams.ShellLogWrite` delegate defaulting to `ShellFileLog.Write` for log assertions without disk IO (mirror `ShellBlankRaceDiagnostics` pattern) — only if Q2 requires injectable sink |

If log remains file-only, integration test reads `%ShellRoot%\logs\shell-yyyyMMdd.log` after load.

---

## Mutants (app code — zero survivors)

Apply via `scripts/windows/shell-autostart-nonfatal-mutant-suite.ps1` (NEW, temp-copy pattern like `shell-blank-race-mutant-suite.ps1`) or inline `mutant-evidence` script recorded in Stage 3.

| ID | Mutant | Expected killer test |
| --- | --- | --- |
| M1 | Remove try/catch around autostart ensure on load | RED integration test — crash or unhandled |
| M2 | Catch only `IOException`, not `UnauthorizedAccessException` | RED with `UnauthorizedAccessException` throw |
| M3 | Catch, log, then `throw;` | RED — load does not complete |
| M4 | On failure `return` early from `OnLoadedAsync` before `EnsureWebViewAsync` | RED — `WebViewReadyForTests` false |
| M5 | Empty catch — no `ShellFileLog.Write` | RED — log assertion (per Q2) |
| M6 | Call raw `EnsureDefaultOn()` from `OnLoadedAsync` (bypass Try*) | RED — same as M1 |

---

## Root cause & prevention (CI gap)

| Factor | Detail |
| --- | --- |
| Elevated / permissive runner | `windows-2022` GitHub Actions default session can write HKCU Run — `shell_first_run_enables_checkpoint_shell_run_value` (`ShellPlanAIntegrationTests.cs:37-56`) passes without modeling denial |
| In-memory unit tests | `AutostartRegistryTests` never uses `RegistryAutostartStore` on Linux |
| No negative path | No fake store throw on load path |

**Planned closure**: Throwing-store integration test (deterministic on any Windows runner). **Optional stretch**: Document field repro as standard Windows user `gamenet` / `SL King` without admin; true ACL-locking of `HKCU\...\Run` in CI is **fragile** (per-user hive, teardown). If attempted, use dedicated test-only store implementation rather than breaking real registry ACLs on shared runners.

---

## Gates (Stage 3 exit)

1. `scripts/agent/build.sh src/GameClub.Shell/GameClub.Shell.csproj` (net48)
2. `scripts/agent/build.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj`
3. `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter "FullyQualifiedName~Autostart"`
4. Windows: `scripts/agent/test.sh` / `ci-shell.ps1` filter including new `WindowsShell` test
5. Mutant suite RED/GREEN log artifact
6. `scripts/agent/check-branch-final-newlines.sh <base>`
7. Encoding: any touched `.ps1` with non-ASCII → UTF-8 BOM LF; `.iss` UTF-8 no BOM LF

---

## Project structure (Stage 3 allow-list — preview)

```text
specs/063-shell-autostart-nonfatal/
├── spec.md
├── plan.md
├── tasks.md
└── clarify-questions.md

src/GameClub.Shell/
├── MainWindow.xaml.cs          # EDIT OnLoadedAsync autostart call
├── Shell/AutostartRegistry.cs  # EDIT TryEnsure + catch/log
└── Shell/ShellTrayHost.cs      # EDIT if Q3=A

tests/GameClub.Shell.Windows.IntegrationTests/
├── Wpf/ShellAutostartFailureTests.cs   # NEW — RED/GREEN
└── Fakes/ThrowingAutostartStore.cs     # NEW

tests/GameClub.Shell.Tests/
└── AutostartRegistryFailureTests.cs    # NEW optional if domain-level Try* unit tests

scripts/windows/
└── shell-autostart-nonfatal-mutant-suite.ps1   # NEW — mutant runners
```

**Forbidden until Q1**: `installer/**` HKLM Run registration (option A).

---

## Constitution check

| Gate | Status |
| --- | --- |
| Stage 1 specs only | PASS (this push) |
| TDD RED before fix planned | PASS |
| DDD layers documented | PASS |
| Clarify unanswered by agent | PASS |
| No PR / no implement without approval | PASS |
