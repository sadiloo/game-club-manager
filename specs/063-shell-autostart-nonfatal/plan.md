# Implementation Plan: Shell autostart registry failure is non-fatal (r2)

**Branch**: `cursor/shell-autostart-nonfatal` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)  
**Prior plan**: r1 `abffdfeb` — PLAN **NO-GO** per [stage2 REPORT](/cursor/stores/bot/briefs/shell-autostart-p0/plan/stage2/REPORT.md) (BL-1..BL-3).

**Clarify locked**: Q1=**C**, Q2=**B+B**, Q3=non-fatal + balloon (verbatim [q3-copy.md](/cursor/stores/bot/briefs/shell-autostart-p0/q3-copy.md), sha256 `87d391d0551d4fdf4a1a59179e9dfcf6df7f1378ed63aaf89ad1326b6556f671`).

**Stage**: Plan r2 — specs only. **STOP before implement**. **NO PR** until `APPROVED: implement specs/063-shell-autostart-nonfatal`.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Summary

P0: unhandled registry exceptions on autostart I/O crash Shell during `OnLoadedAsync`. **BL-1**: tray constructor reads `IsEnabled` at `ShellTrayHost.cs:46` **before** `EnsureDefaultOn` at `MainWindow.xaml.cs:148`. **BL-2**: RED must include **real** `RegistryAutostartStore` + deny ACE on test-only HKCU key. **BL-3**: mandatory `SecurityException` / `IOException` killers + mutants M7/M8.

Hotfix (Q1=C): guard **all** autostart Get/Set/Delete/opt-out paths; honest tray checkbox; Q3 Warning balloon; `ShellSeams.ShellLogWrite`; optional key-path seam; **F-3** guard `WindowPlacementStore.Save` on close.

---

## Review item mapping (r2)

| Report item | r2 response |
| --- | --- |
| **BL-1** | FR-001 extended; `ShellTrayHost.cs` on allow-list; `TryQueryIsEnabled` / guarded init; RED tests for `GetRunValue` throw; mutants read-guard removed / rethrow |
| **BL-2** | **Required** real-registry deny-ACL integration tests; internal `RunSubKeyPath` seam; drop “optional stretch” language |
| **BL-3** | T1.3 mandatory; throws on Get+Set+Delete; M7/M8 |
| **F-1** | `finally` + `ResetStoreForTests()` on every new test |
| **F-2** | Field-evidence follow-up in spec Investigation |
| **F-3** | `TrySave` in hotfix scope + test + mutant |
| **F-4** | T003: Q1 BUSINESS (صادق); Q2 TECHNICAL (بن); Q3 BUSINESS+TECHNICAL (صادق/بن) |
| **F-5** | Injectable log seam + ≥1 real log file assertion |
| **F-6** | Q3 copy cites `q3-copy.md`; code-point tests |
| **F-7** | § below — WebView2 profile write failure on base |

---

## F-7 — WebView2 user-data folder not writable (base `8817b74f`)

**Paths**: `ShellPaths.ShellRoot` → `%LOCALAPPDATA%\Checkpoint\Shell` (`ShellPaths.cs:19-21`); WebView2 folder `ShellPaths.WebView2UserData` → `...\WebView2` (`:25`).

**Startup path**: `EnsureWebViewCoreAsync` (`MainWindow.xaml.cs:238-320`):

1. `:242` — `Directory.CreateDirectory(ShellPaths.WebView2UserData)` — throws if ACL/disk denies create.
2. `:243` — `CoreWebView2Environment.CreateAsync(userDataFolder: …)` — may throw on unusable folder.
3. `:246+` — `EnsureCoreWebView2Async` — further failures.

**Outcome on base**: entire block wrapped in `catch (Exception ex)` (`:312-319`) — logs `ensure-webview-failed` via `LogOfflineTrace`, shows **native fallback** UI (`NativeTitle` / `NativeBody` Persian strings already in product). **`_webViewReady` stays false** — process **does not** exit via unhandled exception.

**Relation to field**: same broken profile / disk pressure as Run-key denial; operator may see empty/native panel, not CLR20r3 — **different failure mode** than autostart crash.

**This hotfix**: do **not** add WebView2 ACL recovery beyond existing catch.

**Proposed follow-up spec** (separate ID): detect/profile `%LOCALAPPDATA%\Checkpoint` ACL + disk space; operator-visible guidance (Persian via Ui/Ux); optional non-fatal degraded mode metrics. **Out of scope** for `063`.

---

## DDD layering (Stage 3)

```text
Application
  MainWindow.OnLoadedAsync     → TryEnsureDefaultOn only (no raw Ensure*)
  ShellTrayHost                → TryQueryIsEnabled for checkbox; TrySetEnabled + balloon on toggle
  WindowPlacementStore.Save    → TrySave (F-3)

Domain façade (AutostartRegistry)
  TryEnsureDefaultOn / TrySetEnabled / TryQueryIsEnabled
  Shared HandleRegistryFault(op, ex) → ShellSeams.ShellLogWrite (Q2 tokens)

Infrastructure
  RegistryAutostartStore + RunSubKeyPath seam (default = production Run key)
  IAutostartStore (tests: ThrowingAutostartStore, real store + ACL)
```

**Checkbox honesty (Q3)**: After failed toggle, re-query registry; on read failure → `Checked = false` (unknown); never leave UI matching failed intent.

**Balloon (F-6)**: Extend notification path to support `ToolTipIcon.Warning` for this message only (today `ShellSeams.Notifications.ShowBalloon` uses `Info` — `ShellSeams.cs:183-187`); or call `NotifyIcon.ShowBalloonTip` with Warning via small seam for testability.

---

## TDD strategy

### Phase 1 — RED (mandatory set)

| ID | Test | Notes |
| --- | --- | --- |
| T1.2 | Fake store `SetRunValue` → UAE | Load + `WebViewReadyForTests` |
| T1.2b | Fake store `GetRunValue` → UAE | **BL-1** — must pass tray ctor |
| T1.3 | **Mandatory** — UAE, `SecurityException`, `IOException` on **Get**, **Set**, **Delete** (separate cases or matrix) | Kills M7/M8 |
| T1.4 | Log via seam + **one** real `shell-*.log` file read (F-5) |
| T1.5 | **Real registry** — create `HKCU\Software\CheckpointTest\{guid}\Run`, deny **Write** for current user SID, point `RunSubKeyPath` seam, production `RegistryAutostartStore`, show `MainWindow` | Survival + register-failed log |
| T1.6 | Same key, deny **Read** / **QueryValues** | Survival + read-failed log + checkbox unchecked |
| T1.7 | Toggle failure — assert balloon code points (Q3), checkbox matches registry |
| T1.8 | `WindowPlacementStore` save deny — close window, no unhandled (F-3) |

**Cleanup**: `finally` remove deny ACE, delete test key, `ResetStoreForTests()`, restore `ShellSeams.ShellLogWrite` (F-1).

**Deny ACE note**: Admin runner still honors **deny ACE for current user SID** on keys it owns (stage2 REPORT). Record whether throw is at `OpenSubKey(..., true)` or `SetValue`.

### Phase 2 — GREEN

Single catch helper in `AutostartRegistry`; guarded public APIs; `MainWindow` / `ShellTrayHost` use only Try* methods.

### Mutants (zero survivors)

| ID | Mutant | Killer |
| --- | --- | --- |
| M1 | Remove load-path catch | T1.2 |
| M2 | Catch only `IOException` | T1.2 UAE |
| M3 | Log then rethrow | T1.2 |
| M4 | Early `return` before `EnsureWebViewAsync` | T1.2 |
| M5 | Catch without log | T1.4 |
| M6 | Bypass Try* — raw `EnsureDefaultOn` | T1.2 |
| M7 | Omit `SecurityException` | T1.3 |
| M8 | Omit `IOException` | T1.3 |
| M9 | Remove read guard on tray ctor path | T1.2b |
| M10 | Read guard rethrows | T1.2b |
| M11 | Save without TrySave (F-3) | T1.8 |

---

## Seams (Stage 3 allow-list)

| Component | Change |
| --- | --- |
| `AutostartRegistry.cs` | Try* APIs; `RegistryAutostartStore.RunSubKeyPath` (internal, test-settable) |
| `ShellSeams.cs` | `ShellLogWrite` → `ShellFileLog.Write` |
| `ShellTrayHost.cs` | Guarded read + toggle + balloon |
| `MainWindow.xaml.cs` | TryEnsure only |
| `WindowPlacementStore.cs` | TrySave |
| `ShellFileLog.cs` | Route through `ShellSeams.ShellLogWrite` if all call sites go via seam |

---

## Gates (unchanged from brief)

net48 Shell build; net10 Shell.Tests; Windows `ci-shell` new tests; mutant suite; `check-branch-final-newlines.sh 8817b74f`; encoding rules.

---

## Constitution check (r2)

| Gate | Status |
| --- | --- |
| BL-1..BL-3 addressed | PASS (plan) |
| Clarify locked, 0 open | PASS |
| TDD RED includes real registry | PASS |
| DDD façade guards | PASS |
| F-3/F-7 scoped | PASS |
| Spec-only r2 push | PASS |
