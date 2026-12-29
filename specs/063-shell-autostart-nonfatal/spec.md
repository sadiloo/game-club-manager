# Feature Specification: Shell autostart registry failure is non-fatal (P0 field crash)

**Feature Branch**: `cursor/shell-autostart-nonfatal`  
**SpecKit dir**: `specs/063-shell-autostart-nonfatal`  
**Created**: 2026-12-29  
**Status**: Stage 1 **r4** — **`specify` + `clarify` + `plan` + `tasks`** (addresses PLAN NO-GO on r3 `ad8b00be`). **STOP before implement**. **NO PR** this lane. **NO `src/**` or `tests/**` edits** on spec-only pushes.

**Input**: PLAN brief `/cursor/stores/bot/briefs/shell-autostart-p0/plan-brief.md` (sha256 `f01268056e0d2293a3d2b7ee1617e64b453e347057a650e104e6f926fadb1375`). Reviews: [REPORT-r2](/cursor/stores/bot/briefs/shell-autostart-p0/plan/stage2/REPORT-r2.md), [REPORT-r3](/cursor/stores/bot/briefs/shell-autostart-p0/plan/stage2/REPORT-r3.md) (sha256 `a4ac570923e4aad7abd6eb8a02d26e2f82fd2a2c632622b61f5b87283c7cb7d1`).

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, v0.1.1).

**Classification (planned Stage 3)**: Production defect — unhandled registry exception crashes `GameClub.Shell.exe` during `MainWindow` load. TDD RED→GREEN. DDD: registry I/O behind `IAutostartStore` + guarded façade methods; advisory failures (log + continue), never fatal for autostart or window-placement save.

---

## Clarifications

**Source**: coordinator بن, ask-hs5emn, 2026-12-29 03:51 (UTC+3:30)

### Q1 — Long-term autostart ownership

**Answer**: **C** — P0 hotfix only. Current HKCU writes become non-fatal with a log line. The A/B ownership decision is deferred to a **separate spec**; do not block implement on it.

### Q2 — Warning log observation and format

**Answer**: **B + B** — Injectable `ShellSeams.ShellLogWrite` seam (default `ShellFileLog.Write`). Log format for write failures:

`autostart-register-failed hive=HKCU key=Run value=CheckpointShell exception={TypeName}`

Add a **read-failure** variant with a distinct token for `GetRunValue`, e.g. `autostart-read-failed hive=HKCU key=Run value=CheckpointShell exception={TypeName}` (and analogous tokens for delete/opt-out if surfaced separately). Per **F-5**, at least one test must still read the **real** shell log file to prove the production sink.

### Q3 — Tray autostart toggle

**Answer**: Non-fatal **plus a short balloon**. After a failure the toggle checkbox must **revert to the REAL registry state**, never lie, and stay **unknown/unchecked** if the read also fails. Balloon copy is **verbatim** from Ui/Ux via `/cursor/stores/bot/briefs/shell-autostart-p0/q3-copy.md` (sha256 `87d391d0551d4fdf4a1a59179e9dfcf6df7f1378ed63aaf89ad1326b6556f671`):

| Field | Verbatim |
| --- | --- |
| Title | `Checkpoint` |
| Line1 | `تنظیم اجرای خودکار ذخیره نشد.` |
| Line2 | `ویندوز اجازهٔ تغییر نداد. دوباره امتحان کنید.` |
| Icon | `Warning` (`ToolTipIcon.Warning`) |
| Typography | `اجازهٔ` = U+0647 U+0654; **no** U+2068/U+2069 |

Tests assert the exact strings **by code point**. Reference file **F-6** in `plan.md` / tasks.

**0 open clarify questions** (locked 2026-12-29).

---

## Incident (field)

On a gaming-cafe server machine, `GameClub.Shell.exe` crashed at startup for admin user **SL King** (process **not** elevated). Windows Error Reporting bucket **CLR20r3** reported an unhandled exception:

`UnauthorizedAccessException` → `RegistryKey.SetValue` → `GameClub.Shell.Shell.AutostartRegistry+RegistryAutostartStore.SetRunValue` → `GameClub.Shell.MainWindow.OnLoadedAsync`.

`OnLoadedAsync` is `async void` (`MainWindow.xaml.cs:138`). Exceptions before the first `await` are dispatcher-unhandled; `App.OnDispatcherUnhandledException` (`App.xaml.cs:43-46`) logs `UNHANDLED_EXCEPTION` and does **not** set `e.Handled` → process exit.

Brief HKLM hypothesis is **wrong**; hive is **HKCU** (Investigation).

**Related field signal (F-7)**: same machine — WebView2 cannot write `%LOCALAPPDATA%\Checkpoint\Shell\WebView2` (profile ACL or near-full `C:`). Investigated on base; see `plan.md` § F-7 — **handled without crash**; separate follow-up spec if product UX must improve.

---

## Preflight

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Feature dir | **PASS** — `specs/063-shell-autostart-nonfatal` |
| Git branch | **PASS** — `cursor/shell-autostart-nonfatal` |
| Clarify | **PASS** — **0 open**; Q1–Q3 locked above |
| Stage 1 fence | **PASS** — specs only on r4 push |
| `docs/CONTEXT.md` | Unfilled — README Domain→Still open has **no** shell autostart rule |
| Prior specs/docs autostart | **None** in `specs/`, `docs/specs/` (see Investigation) |

---

## Investigation (base `8817b74f`, file:line)

### Registry target

| Item | Value | Code |
| --- | --- | --- |
| Hive | **`HKEY_CURRENT_USER`** (not HKLM) | `Registry.CurrentUser` — `AutostartRegistry.cs:125-132`, `137-138`, `143-144`, `151-158` |
| Subkey | `Software\Microsoft\Windows\CurrentVersion\Run` | `AutostartRegistry.cs:20` |
| Run value | `CheckpointShell` | `ShellPaths.cs:26` |
| Opt-out | `CheckpointShellDisabled` | `AutostartRegistry.cs:121`, `149-158` |

### Startup order (BL-1)

`OnLoadedAsync` (`MainWindow.xaml.cs:138-149`):

1. `:140` — `new ShellTrayHost(this)` → constructor sets `_autostartItem.Checked = AutostartRegistry.IsEnabled` (`ShellTrayHost.cs:46`) → **`GetRunValue`** (`AutostartRegistry.cs:125-126`).
2. `:148` — `AutostartRegistry.EnsureDefaultOn()` → may **`SetRunValue`** (`:129-132`).

An unguarded **read** at `:46` can crash **before** any write guard at `:148`.

### All autostart registry operations (FR-001 scope)

| Operation | API | Store method |
| --- | --- | --- |
| Read enabled | `IsEnabled` / tray checkbox init | `GetRunValue` |
| Read opt-out | `EnsureDefaultOn` / `SetEnabled` | `IsOptedOut`, `GetRunValue` |
| Write Run | `EnsureDefaultOn`, `SetEnabled(true)` | `SetRunValue` |
| Delete Run | `SetEnabled(false)` | `DeleteRunValue` |
| Write opt-out | `SetEnabled` | `SetOptedOut` |

Tray toggle: `ShellTrayHost.cs:94-96` → `SetEnabled` (all of the above).

### Installer (no Run registration)

Unchanged from r1 — `CheckpointServer.iss:146` is Inno post-install **launch**, not a Run value. No `RegWrite` / Run registration in `installer/`.

### CI escape

Fake-store-only RED (r1) plus elevated-runner happy path (`shell_first_run_enables_checkpoint_shell_run_value`). **r2 requires** real-registry deny-ACL test on `HKCU\Software\CheckpointTest\<guid>\Run` (BL-2).

### Field root-cause evidence (F-2 follow-up, non-blocking)

Plausible causes for HKCU Run denial (admin **SL King**, non-elevated) — **none confirmed**:

1. **ACL**: Run key grants write only to **Administrators**; UAC split token has Administrators as **deny-only** when not elevated.
2. **AV/EDR** Run-key protection — `OpenSubKey` may succeed, `SetValue` fails (matches field stack).
3. **Mandatory integrity label** on the key.

**Follow-up evidence to collect**: `Get-Acl 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'` (owner, ACEs), integrity label, AV/EDR product name.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Shell starts when autostart registry I/O fails (P0)

As an operator, when registry read/write/delete for autostart fails, Shell must still load (tray + WebView path).

**Acceptance**:

1. Fake store throws `UnauthorizedAccessException`, `SecurityException`, or `IOException` on **Get**, **Set**, **Delete**, **`IsOptedOut`**, and **`SetOptedOut`** (**T1.3**) — `IsOptedOut` on load path; **Delete** / **SetOptedOut** via **`PerformClick()`** on the real autostart menu item (same as T1.8). Load completes, `WebViewReadyForTests`, warning logged (Q2 format).
2. **Real** `RegistryAutostartStore` (not a fake store; T1.5/T1.6) on test subkey with deny ACE — write-deny (T1.5) and read-deny (T1.6) — survival, matching log token, **`WebViewReadyForTests`**, no dispatcher-unhandled exception (T1.6 also kills read-path mutants M9/M10/M4).
3. Tray constructor read failure → checkbox **unchecked** (unknown), warning `autostart-read-failed`, load continues.

### User Story 2 — Tray toggle failure is non-fatal with honest checkbox (Q3)

Trigger via **`PerformClick()`** on the real tray autostart `ToolStripMenuItem` (`CheckOnClick`; `ToggleAutostart` stays **private** at `ShellTrayHost.cs:94`). Four cases (**T1.8**):

| Case | Start state | Action | Expected |
| --- | --- | --- | --- |
| **(a)** | Unchecked | Enable fails (`SetRunValue`) | Checkbox **unchecked**; Warning balloon (verbatim Q3); log |
| **(b)** | Checked | Disable fails (`DeleteRunValue` / `SetOptedOut`, `:63-67`) | Checkbox **checked** (revert); balloon |
| **(c)** | **Unchecked** | Enable: write fails and re-read fails | Checkbox **unchecked** (unknown — not clicked-checked) |
| **(c2)** | Checked *(optional)* | Disable: write fails and re-read fails | Checkbox **unchecked** (unknown) |
| **(d)** | Either | Success toggle | State flips; **no** balloon |

Balloon: internal production sink **`BalloonShownForTests`** (`Action<string, string, ToolTipIcon>?`, null in production) invoked with the **exact** `title`, `text`, and `icon` passed to `ShowBalloonTip` **after** prefix and icon are chosen (BL-R3-1). Tests assert `ToolTipIcon.Warning`; title = U+200F + `Checkpoint`; text = U+200F + Line1 + **`"\n"`** (U+000A) + Line2 — by code point. Restore sink in `finally`. Mutants **M12–M18**; capture for **T1.8** / **T1.9**.

### User Story 3 — Window placement save on close (F-3)

`WindowPlacementStore.Save` (`WindowPlacementStore.cs:72-87`, `MainWindow.SavePlacement` → `OnClosing` `:2127-2138`, `:2143`) is unguarded today. **In scope**: `TrySave` + `window-placement-save-failed exception={TypeName}`. **T1.10** RED on base: **absence** of that log line after `Close()` (WPF may swallow `OnClosing` exceptions — do not rely on dispatcher-unhandled alone); assert **no** `UNHANDLED_EXCEPTION` in shell log. Mutant **M11**.

---

## Requirements *(mandatory)*

### Functional

- **FR-001**: **Every** autostart registry access during `OnLoadedAsync` and in the tray autostart toggle (`GetRunValue`, `SetRunValue`, `DeleteRunValue`, opt-out read/write) must be non-fatal: catch `UnauthorizedAccessException`, `SecurityException`, `IOException`; log per Q2; never unhandled. Includes **`ShellTrayHost` constructor read** (`ShellTrayHost.cs:46`) **before** `EnsureDefaultOn` (`MainWindow.xaml.cs:148`).
- **FR-002**: Logging via `ShellSeams.ShellLogWrite` (default `ShellFileLog.Write`). Write token: `autostart-register-failed hive=HKCU key=Run value=CheckpointShell exception={TypeName}`. Read token: `autostart-read-failed …`. **F-5**: ≥1 test reads real log file on disk.
- **FR-003**: `IAutostartStore` + injectable `AutostartRegistry.Store`; **required** internal **`RunSubKeyPath`** seam on `RegistryAutostartStore` (default production `RunKey`; T1.5/T1.6 set seam + **`AutostartRegistry.Store =` real `RegistryAutostartStore`**, not `MemoryAutostartStore` / fake). Cleanup (**T1.7**): remove deny ACE, then delete entire `HKCU\Software\CheckpointTest\<guid>` tree in `finally`.
- **FR-004**: Q3 balloon — verbatim `q3-copy.md`; **T1.8** cases (a–d, optional c2); **`BalloonShownForTests`** sink on allow-list; asserts Warning icon + exactly one U+200F prefix per title/text + **`"\n"`** (U+000A) between Line1 and Line2 inside `text`. Tests must not depend on balloon `catch` swallowing errors.
- **FR-005**: Mutants **M1–M18** — **zero survivors**; ID table in `plan.md`.
- **FR-006**: `WindowPlacementStore.TrySave` — non-fatal; log `window-placement-save-failed exception={TypeName}`; **T1.10** asserts via **`ShellLogWrite` seam** and/or deny write on **`window.json` only** (not all of `ShellRoot`, which would block shell logs); no `UNHANDLED_EXCEPTION`; **M11**.
- **FR-007**: Stage 3 gates: net48 + net10 Release build, affected tests, final-newline scan, encoding rules (brief).

### Non-functional

- **NFR-001**: Q1=C — no installer HKLM change in this spec; A/B → **separate spec**.
- **NFR-002**: **F-1** — every test restores `AutostartRegistry.Store` / seams in `finally` (`ResetStoreForTests()`).
- **NFR-003**: **F-7** — WebView2 user-data folder not writable: **do not expand this hotfix**; see `plan.md` for base behaviour and follow-up spec proposal.

### Out of scope (this hotfix)

- Long-term autostart ownership (Q1 A/B) — separate spec.
- Deep WebView2/profile/disk-full product UX beyond existing `ensure-webview-failed` path (F-7 follow-up spec).

---

## Stage 1 fence

**Allowed**: `specs/063-shell-autostart-nonfatal/**` only. **Forbidden**: `src/**`, `tests/**`, PR open/close/merge, implement without `APPROVED`.
