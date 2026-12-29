# Feature Specification: Shell autostart registry failure is non-fatal (P0 field crash)

**Feature Branch**: `cursor/shell-autostart-nonfatal`  
**SpecKit dir**: `specs/063-shell-autostart-nonfatal`  
**Created**: 2026-12-29  
**Status**: Stage 1 — **`specify` + `clarify` + `plan` + `tasks`**. **STOP before implement**. **NO PR** this lane. **NO `src/**` or `tests/**` edits** on this push.

**Input**: PLAN brief `/cursor/stores/bot/briefs/shell-autostart-p0/plan-brief.md` (sha256 `f01268056e0d2293a3d2b7ee1617e64b453e347057a650e104e6f926fadb1375`).

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, v0.1.1).

**Classification (planned Stage 3)**: Production defect — unhandled registry exception crashes `GameClub.Shell.exe` during `MainWindow` load. TDD RED→GREEN. DDD: keep registry persistence behind `IAutostartStore`; add an application-level “ensure autostart” operation that treats write failures as advisory (log + continue), not fatal.

---

## Incident (field)

On a gaming-cafe server machine, `GameClub.Shell.exe` crashed at startup for admin user **SL King** (process **not** elevated). Windows Error Reporting bucket **CLR20r3** reported an unhandled exception:

`UnauthorizedAccessException` → `RegistryKey.SetValue` → `GameClub.Shell.Shell.AutostartRegistry+RegistryAutostartStore.SetRunValue` → `GameClub.Shell.MainWindow.OnLoadedAsync`.

Hypothesis in the brief (HKLM Run requires elevation) is **not** what the base commit implements — see Investigation.

---

## Preflight

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/063-shell-autostart-nonfatal` (063 unused) |
| Git branch | **PASS** — `cursor/shell-autostart-nonfatal` |
| Stage 1 fence | **PASS** — specs only |
| Open clarify | **OPEN** — see `clarify-questions.md` (product Q1 + technical Q2–Q3) |
| `docs/CONTEXT.md` | Unfilled — README Domain→Still open has **no** shell autostart rule |
| Prior specs/docs autostart | **None found** — grep `specs/`, `docs/`, `docs/specs/` (see Investigation) |

---

## Investigation (base `8817b74f`, file:line)

### Registry target (writes)

| Item | Value | Code |
| --- | --- | --- |
| Hive | **`HKEY_CURRENT_USER`** (not HKLM) | `Registry.CurrentUser` at `AutostartRegistry.cs:125-132`, `137-138`, `143-144`, `151-158` |
| Subkey | `Software\Microsoft\Windows\CurrentVersion\Run` | `AutostartRegistry.cs:20`, `125-132` |
| Run value name | `CheckpointShell` | `ShellPaths.AutostartValueName` → `ShellPaths.cs:26` |
| Opt-out flag value | `CheckpointShellDisabled` (DWORD `1` when opted out) | `AutostartRegistry.cs:121`, `149-158` |
| Written payload | Quoted absolute path to `GameClub.Shell.exe` | `AutostartRegistry.cs:36-37`, `53`, `61`, `95-97` |

`RegistryAutostartStore.SetRunValue` opens/creates the Run key with write access and calls `SetValue` — the stack frame named in the incident (`:129-132`).

### When it is written

| Call site | When | Code |
| --- | --- | --- |
| First window load | `MainWindow.OnLoadedAsync` calls `AutostartRegistry.EnsureDefaultOn()` **before** `EnsureWebViewAsync()` | `MainWindow.xaml.cs:148-149` |
| `EnsureDefaultOn` logic | If a Run value exists but path differs → update; if no Run value and user has not opted out → create Run value | `AutostartRegistry.cs:34-54` |
| Tray menu toggle ON | `ShellTrayHost.ToggleAutostart` → `AutostartRegistry.SetEnabled(true)` → `SetRunValue` | `ShellTrayHost.cs:94-96`, `AutostartRegistry.cs:56-62` |
| Tray menu toggle OFF | Deletes Run value + sets opt-out | `AutostartRegistry.cs:63-67` |

There is **no** try/catch on the `OnLoadedAsync` path today; any exception from `EnsureDefaultOn` is unhandled and can terminate the process (`MainWindow.xaml.cs:138-149`).

### Who reads it

| Consumer | Behaviour |
| --- | --- |
| **Windows** | Standard per-user logon: entries under `HKCU\...\Run` start the quoted executable for that Windows user. |
| **Shell UI** | `AutostartRegistry.IsEnabled` → non-null `CheckpointShell` Run string; tray checkbox reads this on menu open (`ShellTrayHost.cs:46`). |
| **Shell logic** | `EnsureDefaultOn` reads existing value and opt-out before writing (`AutostartRegistry.cs:37-51`). |

### Installer / postinstall (does **not** register Run)

| Artifact | Shell autostart behaviour |
| --- | --- |
| `installer/server/CheckpointServer.iss` | Copies Shell payload to `{app}\Shell`; desktop/start-menu shortcuts; **`[Run]`** launches Shell once after install (`:146`, `runasoriginaluser`, `nowait postinstall`) — **not** a registry Run entry. |
| `installer/server/ServerPostinstallRun.iss` / `server-postinstall.ps1` | Service/database/firewall phases — **no** `CheckpointShell` registry write found. |
| `installer/server/ServerWizard.inc.iss` | `StopCheckpointShellForInstall` kills running Shell during install — **no** Run registration. |

**Conclusion**: Autostart at logon is **entirely Shell-managed** via HKCU today; the installer only starts Shell once post-install.

### Documented product behaviour elsewhere

| Location | Autostart content |
| --- | --- |
| `README.md` (Domain → Still open) | **None** |
| `specs/**` | **No** matches for autostart / `CheckpointShell` / `EnsureDefaultOn` |
| `docs/**` | Only `docs/reports/pr42-sub-round-a-verification.md` lists integration test name `shell_autostart_uncheck_removes_run_value` — not a product requirement |
| `docs/specs/**` | **No** shell autostart behaviour |

**Do not invent** autostart policy beyond code behaviour above and clarify answers.

### Existing tests (why green did not catch the crash)

| Test | What it proves | Gap |
| --- | --- | --- |
| `AutostartRegistryTests` | Path update + opt-out respect with `MemoryAutostartStore` | Never exercises registry I/O or `MainWindow` load |
| `shell_first_run_enables_checkpoint_shell_run_value` | Real HKCU write succeeds after `MainWindow.Show` | Assumes runner can write `HKCU\...\Run` (typical **elevated / permissive** `windows-2022` CI admin session) |
| `shell_autostart_uncheck_removes_run_value` | Toggle off clears Run value | Same registry access assumption |

**Root cause of escape**: CI and acceptance run Shell integration under contexts that **can** write HKCU Run; there is **no** RED test where `IAutostartStore.SetRunValue` throws `UnauthorizedAccessException` during `OnLoadedAsync`, and **no** non-elevated / ACL-denied registry scenario in automation.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Shell starts when autostart registration fails (Priority: P0)

As an operator on the server PC, when Windows or policy blocks writing the Run value, Shell must still open the panel tray/WebView flow instead of crashing.

**Independent Test**: With `AutostartRegistry.Store` replaced by a fake that throws `UnauthorizedAccessException` on `SetRunValue`, showing `MainWindow` reaches post-load state (e.g. `WebViewReadyForTests` or poller wired) and does **not** log `UNHANDLED_EXCEPTION` from autostart; a warning line is written to the shell log.

**Acceptance Scenarios**:

1. **Given** a throwing `IAutostartStore` on first `SetRunValue`, **When** `MainWindow` loads, **Then** the process stays alive, `EnsureWebViewAsync` runs, and no unhandled exception escapes `OnLoadedAsync`.
2. **Given** the same throw, **When** load completes, **Then** `ShellFileLog` receives a single warning line tagged for autostart failure (exact text per clarify Q2).
3. **Given** a store that already has a correct Run value, **When** `EnsureDefaultOn` would only call `SetRunValue` because paths differ, **Then** the same non-fatal behaviour applies if the update throws.

---

### User Story 2 — Tray autostart toggle failure is non-fatal (Priority: P1, scope per clarify Q3)

As an operator using the tray menu, a failed enable/disable attempt must not crash Shell.

---

## Requirements *(mandatory)*

### Functional

- **FR-001**: `MainWindow.OnLoadedAsync` must have **no unhandled exception path** from autostart registration. `AutostartRegistry.EnsureDefaultOn()` (direct or via a thin wrapper) must catch at least `UnauthorizedAccessException`, `SecurityException`, and `IOException`, log a warning, and continue load (including `await EnsureWebViewAsync()`).
- **FR-002**: Warning logging must use the existing `ShellFileLog.Write` pipeline (same as other shell diagnostics), with a stable searchable token prefix (English; exact string per clarify Q2).
- **FR-003**: Domain seam `IAutostartStore` / `AutostartRegistry.Store` remains the persistence abstraction; registry specifics stay in `RegistryAutostartStore`.
- **FR-004**: Mutant suite (Stage 3): **zero survivors** for listed mutants — each killed by a behavioural test (see `plan.md` § Mutants).
- **FR-005**: Stage 3 gates: `scripts/agent/build.sh` net48 Shell + net10 Shell.Tests; full affected test projects; `scripts/agent/check-branch-final-newlines.sh`; encoding rules (`.ps1` non-ASCII → UTF-8 BOM LF; `.iss` UTF-8 no BOM LF; all files LF).

### Non-functional / process

- **NFR-001**: Long-term autostart ownership (installer HKLM vs Shell HKCU vs non-fatal only) is **not** decided in this spec — **clarify Q1**.
- **NFR-002**: No new Persian user-visible strings without clarify approval; tray label `اجرای خودکار پنجره با ویندوز` already exists (`ShellTrayHost.cs:42`).

---

## Out of scope (Stage 1 / unless Q1 selects installer HKLM work)

- Changing installer to write `HKLM\...\Run` (elevated) — option in clarify Q1 only.
- Switching hive to HKLM inside Shell without elevation — not viable; would remain option A via installer only.

---

## Stage 1 fence

### Allowed this push

- `specs/063-shell-autostart-nonfatal/**`

### Forbidden this push

- `src/**`, `tests/**`, `installer/**`, `scripts/**`, `docs/**`
- Open / close / merge PRs
- Implementation

---

## Open questions

All numbered in `clarify-questions.md`. **Agent did not answer product questions.**
