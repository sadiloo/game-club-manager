# Implementation Plan: Shell autostart registry failure is non-fatal (r4)

**Branch**: `cursor/shell-autostart-nonfatal` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)  
**Prior**: r3 `ad8b00be` — PLAN **NO-GO** per [REPORT-r3](/cursor/stores/bot/briefs/shell-autostart-p0/plan/stage2/REPORT-r3.md) (sha256 `a4ac570923e4aad7abd6eb8a02d26e2f82fd2a2c632622b61f5b87283c7cb7d1`). r1/r2 closed items unchanged.

**Clarify locked** (unchanged): Q1=C, Q2=B+B, Q3 balloon — [q3-copy.md](/cursor/stores/bot/briefs/shell-autostart-p0/q3-copy.md) sha256 `87d391d0551d4fdf4a1a59179e9dfcf6df7f1378ed63aaf89ad1326b6556f671`.

**Stage**: Plan r4 — **specs only**. **STOP before implement**. **NO PR** until `APPROVED: implement specs/063-shell-autostart-nonfatal`.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Summary

P0 non-fatal autostart I/O (**BL-1** tray read at `ShellTrayHost.cs:46` before `EnsureDefaultOn` at `MainWindow.xaml.cs:148`). **BL-2**: required **`RunSubKeyPath`** + real **`RegistryAutostartStore`** **T1.5/T1.6**. **BL-3** + **BL-R2-2** opt-out **T1.3/M17**. **BL-R2-3** **T1.6** `WebViewReadyForTests`. **BL-R2-4** **T1.10/M11**. **BL-R3-1**: **`BalloonShownForTests`** sink at `ShowBalloonTip` (fixes **M13**). **BL-R3-2**: case **(c)** starts unchecked + optional **(c2)**; **M18**.

Also: **F-3** `WindowPlacementStore.TrySave`; **F-7** out of scope (handled `MainWindow.xaml.cs:240-242` / `:312-319`).

---

## ID cross-reference (canonical — spec / plan / tasks MUST match)

### Tests (Phase 1 RED)

| ID | Name / intent | Base RED signal |
| --- | --- | --- |
| **T1.1** | `ThrowingAutostartStore` — throw on Get / Set / Delete / `IsOptedOut` / `SetOptedOut` | (harness) |
| **T1.2** | Load; fake store `SetRunValue` throws | Crash or no `WebViewReadyForTests` |
| **T1.2b** | Load; fake store `GetRunValue` throws (tray ctor, BL-1) | Same |
| **T1.3** | Matrix: UAE / `SecurityException` / `IOException` on **Set**, **Get**, **Delete**, **`IsOptedOut`** (Get=null, hits `:48`), **`SetOptedOut`** / **Delete** via **`PerformClick()`** on autostart item (enable + disable, same as T1.8) | Same per case |
| **T1.4** | Log: seam capture + one real `shell-*.log` read (F-5) | Missing expected log tokens |
| **T1.5** | Real store + deny-**write** on `HKCU\Software\CheckpointTest\{guid}\Run` | Missing register-failed / no `WebViewReadyForTests` |
| **T1.6** | Real store + deny-**read** on same pattern | Missing read-failed / unchecked / no `WebViewReadyForTests` / dispatcher fault |
| **T1.7** | **Cleanup** (not a product test): in `finally` of T1.5/T1.6 — remove deny ACE, delete entire **`HKCU\Software\CheckpointTest\{guid}`** tree; reset `RunSubKeyPath`; `ResetStoreForTests()` |
| **T1.8** | Q3 toggle **(a–d)** + optional **(c2)** via `PerformClick`; **(c)** starts **unchecked**, enable, write+re-read fail → unchecked | Balloon/checkbox/sink wrong |
| **T1.9** | Wire **`BalloonShownForTests`** in tests; restore `null` in `finally` (capture for T1.8) | (infra) |
| **T1.10** | Placement: deny write on **`ShellPaths.WindowJsonPath` only** (or ACL on that file); assert `window-placement-save-failed` via **`ShellLogWrite` seam** (do **not** deny all of `ShellRoot` — blocks `ShellLogsDir`) | Missing log line; optional no `UNHANDLED_EXCEPTION` |

**T1.5/T1.6 store rule**: `AutostartRegistry.Store` **must be** a new **`RegistryAutostartStore`** instance (production type), with **`RunSubKeyPath`** pointed at the test subkey — **not** `MemoryAutostartStore`, not `ThrowingAutostartStore`.

### Mutants (Phase 3 — zero survivors)

| ID | Mutant | Killer(s) |
| --- | --- | --- |
| **M1** | Remove load-path autostart catch | T1.2 |
| **M2** | Catch only `IOException` | T1.2 (UAE) |
| **M3** | Catch, log, rethrow | T1.2 |
| **M4** | Early `return` in `OnLoadedAsync` before `EnsureWebViewAsync` | T1.2, **T1.6** |
| **M5** | Catch without log | T1.4 |
| **M6** | Raw `EnsureDefaultOn()` bypassing Try* | T1.2 |
| **M7** | Omit `SecurityException` | T1.3 |
| **M8** | Omit `IOException` | T1.3 |
| **M9** | Remove read guard (tray ctor path) | T1.2b, **T1.6** |
| **M10** | Read guard rethrows | T1.2b, **T1.6** |
| **M11** | `Save` without TrySave | **T1.10** |
| **M12** | No balloon on toggle failure | T1.8 (a,b,c) |
| **M13** | Balloon uses `Info` not `Warning` | T1.8 (a,b,c) — **sink icon** |
| **M14** | Balloon text altered (e.g. hamza fallback) | T1.8 (a,b,c) — **sink text** |
| **M15** | On failure, keep clicked checkbox state | T1.8 **(b)** |
| **M16** | On failure, always uncheck | T1.8 **(b)** |
| **M17** | Opt-out calls unguarded (`IsOptedOut` / `SetOptedOut`) | T1.3 opt-out cases |
| **M18** | On re-read failure, keep clicked checkbox state | T1.8 **(c)** |

---

## r2 → r3 mapping (REPORT-r2)

| Blocker / follow-up | r3 fix |
| --- | --- |
| **BL-R2-1** | T1.8 (a–d), T1.9, M12–M16, `PerformClick`, production notification wrapper |
| **BL-R2-2** | T1.3 opt-out matrix, M17 |
| **BL-R2-3** | T1.6 + `WebViewReadyForTests`; T1.6 kills M9/M10/M4 |
| **BL-R2-4** | T1.10 log-positive RED; align IDs; M11 → T1.10 |
| **F-R2-1** | Required `RunSubKeyPath` (not optional) |
| **F-R2-2** | Real `RegistryAutostartStore` explicit in T1.5/T1.6 |
| **F-R2-3** | Throw frames below |
| **F-R2-4** | T1.7 deletes `CheckpointTest\{guid}` tree |
| **F-R2-5** | FR-005 M1–M17 |
| **BL-R3-1** | `BalloonShownForTests` sink; T1.9; M13 killer |
| **BL-R3-2** | Case (c) unchecked; optional (c2); M18 |
| **F-R3-1** | T1.10: `window.json` only + `ShellLogWrite` |
| **F-R3-2** | T1.3 Delete/SetOptedOut via `PerformClick` |
| **F-R3-4** | Text body: `U+200F + Line1 + U+000A + Line2` |

---

## Deny-ACL expected throw frames (`AutostartRegistry.cs`)

| Variant | Expected throw site | Test expects |
| --- | --- | --- |
| **Deny write** (T1.5) | Usually **`OpenSubKey(RunKey, writable: true)` or `CreateSubKey`** at **`:131`** when write/create is denied; alternatively **`:132` `SetValue`** if key opens read-only | `autostart-register-failed …`; `WebViewReadyForTests`; process alive |
| **Deny read** (T1.6) | **`OpenSubKey(RunKey, writable: false)` or `GetValue`** at **`:125-126`** | `autostart-read-failed …`; checkbox unchecked; **`WebViewReadyForTests`**; no dispatcher-unhandled |

Stage 3 evidence must record **actual** frame if ACL shape differs on runner.

---

## T1.8 / T1.9 — Q3 toggle + balloon capture (BL-R2-1, BL-R3-1)

- Access `_autostartItem` for **`PerformClick()`** only — **`ToggleAutostart` stays private** (`ShellTrayHost.cs:94`).
- **Case (c)**: start **unchecked** → click enable → write fails → re-read fails → checkbox **unchecked** (proves unknown≠clicked). Optional **(c2)**: start checked → disable → both fail → unchecked.
- **Capture (BL-R3-1)**: add `internal static Action<string, string, ToolTipIcon>? BalloonShownForTests` (e.g. on `ShellSeams` or adjacent to `ProductionNotificationSeam`), **null by default**, invoked with **exact** arguments to **`ShowBalloonTip`** after `\u200f` prefix and `ToolTipIcon` are chosen — at **every** `ShowBalloonTip` call site on the autostart failure path (and optionally all sites in that class if simpler). `ProductionNotificationSeam` is **sealed**; `IShellNotificationSeam.ShowBalloon(title,text)` has **no icon** — wrapper cannot observe icon/prefix (`ShellSeams.cs:33`, `:132`, `:187`).
- **Assertions** (code point): `icon == Warning`; `title == "\u200f" + "Checkpoint"`; `text == "\u200f" + Line1 + "\n" + Line2` where **`"\n"`** is U+000A only (**F-R3-4**).
- **T1.9**: assign sink in test setup; **`finally`** set sink to `null` (**F-1**). **M12–M16** use sink; **M18** killed by **(c)** checkbox assert.
- Do not depend on balloon `catch` swallowing errors.

---

## T1.10 — Placement RED on base (BL-R2-4)

On base `8817b74f`, `SavePlacement()` → `WindowPlacementStore.Save` → `File.WriteAllText` (`:86-87`) throws when ACL denies write. Called from `OnClosing` (`:2138`) or `ExitShell` (`:2123`). WPF may **swallow** closing-handler exceptions — **DispatcherUnhandledException** may not fire.

**RED demonstration (required before GREEN)**:

1. Deny write to **`ShellPaths.WindowJsonPath` only** (**F-R3-1** — not entire `ShellRoot`).
2. `window.Close()` (or first hide-close path).
3. **Assert fails on base** because log lacks substring `window-placement-save-failed` (and TrySave not implemented).
4. Assert log lacks `UNHANDLED_EXCEPTION` (documents swallow vs crash).
5. After GREEN, same test asserts line **present**.

---

## F-7 — WebView2 (unchanged — kept out of hotfix)

`EnsureWebViewCoreAsync` `try` at `MainWindow.xaml.cs:240` covers `Directory.CreateDirectory(WebView2UserData)` `:242` and `CreateAsync` `:243`; `catch (Exception)` `:312-319` — no rethrow; native fallback UI. Follow-up **T5.3** separate spec.

---

## DDD layering (Stage 3)

Unchanged from r2: `AutostartRegistry` Try* façade; `ShellTrayHost` honest checkbox + Warning balloon via production notification path; `WindowPlacementStore.TrySave`.

---

## Seams (allow-list)

| Component | Change |
| --- | --- |
| `AutostartRegistry.cs` | Try*; **`RunSubKeyPath` required** |
| `ShellSeams.cs` | `ShellLogWrite`; **`BalloonShownForTests`** sink |
| `ShellTrayHost.cs` | Guarded read/toggle; Warning balloon |
| `MainWindow.xaml.cs` | TryEnsure; `SavePlacement` → TrySave |
| `WindowPlacementStore.cs` | TrySave |

---

## Gates

net48 Shell; net10 Shell.Tests; Windows integration; mutant suite **M1–M18**; `check-branch-final-newlines.sh 8817b74f`; encoding rules.

---

## Constitution check (r4)

| Gate | Status |
| --- | --- |
| BL-R3-1..2 | Balloon sink + case (c) + M18 |
| BL-R2-* / r1 closed | Unchanged |
| T/M IDs aligned | PASS (this table canonical) |
| Clarify locked | PASS |
| Spec-only push | PASS |
