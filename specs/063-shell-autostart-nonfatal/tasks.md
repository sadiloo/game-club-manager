# Tasks: Shell autostart registry failure is non-fatal (P0) — r2

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/shell-autostart-nonfatal`  
**Status**: Stage 1 r2 — **STOP before implement**.  
**Rule**: TDD RED→GREEN. Clarify **locked** (Q1=C, Q2=B+B, Q3 balloon). **ZERO** source-regex proofs.

**Implement unlock**: `APPROVED: implement specs/063-shell-autostart-nonfatal`.

---

## Phase 0 — Gate

- [ ] T000 Confirm approval token; Q1–Q3 recorded in `spec.md` § Clarifications
- [ ] T001 [P] Stage 3 allow-list matches `plan.md` (incl. `ShellTrayHost.cs`, `WindowPlacementStore.cs`, `ShellSeams.cs`)
- [ ] T002 [P] Base `8817b74f`; verify startup order `MainWindow.xaml.cs:140` before `:148`; `ShellTrayHost.cs:46`
- [ ] T003 [P] Clarify routing (**F-4**): Q1 BUSINESS (صادق); Q2 TECHNICAL (بن); Q3 BUSINESS+TECHNICAL (صادق / بن)

---

## Phase 1 — RED tests (mandatory; no product green)

**Harness**: `[Collection("windows-shell-sta")]`, `[Trait("Category", "WindowsShell")]`. **F-1**: every test `try/finally` → `AutostartRegistry.ResetStoreForTests()`, restore `ShellSeams.ShellLogWrite`, clear key-path override.

### Fake store (exception matrix) — BL-3

- [ ] T1.1 NEW `ThrowingAutostartStore` — configurable throw on Get / Set / Delete / opt-out methods
- [ ] T1.2 [US1] `shell_load_continues_when_autostart_set_value_unauthorized` — **FAIL on base**
- [ ] T1.2b [US1] **BL-1** `shell_load_continues_when_autostart_get_run_value_unauthorized` — Get throws before `:148` — **FAIL on base**
- [ ] T1.3 [US1] **Mandatory** — separate cases (or parameterized): `UnauthorizedAccessException`, `SecurityException`, `IOException` on **SetRunValue**, **GetRunValue**, **DeleteRunValue** — **FAIL on base**
- [ ] T1.4 [US1] Log assertions: in-memory via `ShellSeams.ShellLogWrite`; **plus** one test reads **real** `shell-{date}.log` under `ShellPaths.ShellLogsDir` (**F-5**)

### Real registry deny-ACL — BL-2 (required)

- [ ] T1.5 [US1] Helper: create `HKCU\Software\CheckpointTest\{guid}\Run`, apply **deny Write/WriteKey** ACE for current user SID; set `RegistryAutostartStore` key-path seam; restore production store type; show `MainWindow` → survive, `WebViewReadyForTests`, `autostart-register-failed` in log
- [ ] T1.6 [US1] Same subkey with **deny Read/QueryValues** → survive, `autostart-read-failed`, tray autostart checkbox **unchecked**
- [ ] T1.7 [P] **Finally** on T1.5/T1.6: remove ACE, delete key tree

### Tray toggle + balloon — Q3 / F-6

- [ ] T1.8 [US2] Toggle throws on Set — Warning balloon with code-point asserts for title + line1 + line2 from `q3-copy.md`; checkbox matches real registry after revert; read-fail → unchecked
- [ ] T1.9 [P] [US2] Extend `ShellSeams.Notifications` (or tray test seam) so tests capture `ToolTipIcon.Warning` — not `Info`

### Window placement — F-3

- [ ] T1.10 [US3] Deny write to `ShellPaths.WindowJsonPath` (or `ShellRoot`), close `MainWindow` → no unhandled; `window-placement-save-failed` logged — **FAIL on base**

**Checkpoint**: T1.2, T1.2b, T1.3, T1.5, T1.6 fail on base for correct reasons.

---

## Phase 2 — GREEN (allow-list only)

- [ ] T2.1 `AutostartRegistry`: shared fault handler; `TryEnsureDefaultOn`, `TrySetEnabled`, `TryQueryIsEnabled` (or equivalent); tri-catch + Q2 log tokens
- [ ] T2.2 `RegistryAutostartStore`: internal `RunSubKeyPath` seam (default `Software\Microsoft\Windows\CurrentVersion\Run`)
- [ ] T2.3 `ShellSeams.ShellLogWrite` defaulting to `ShellFileLog.Write`; production autostart + placement logs use seam
- [ ] T2.4 `MainWindow.xaml.cs:148` — `TryEnsureDefaultOn` only
- [ ] T2.5 `ShellTrayHost.cs` — guarded `:46` read; `ToggleAutostart` TrySet + balloon (Q3 verbatim) + checkbox honesty
- [ ] T2.6 `WindowPlacementStore.TrySave` + `MainWindow` close path (`:2143`)
- [ ] T2.7 Warning balloon icon path for autostart failure only

**Checkpoint**: Phase 1 GREEN.

---

## Phase 3 — Mutants (M1–M11, zero survivors)

- [ ] T3.1 NEW `scripts/windows/shell-autostart-nonfatal-mutant-suite.ps1`
- [ ] T3.2 Run M1–M11 per `plan.md`; artifact log

| Mutant | Killer |
| --- | --- |
| M1–M6 | T1.2 / T1.4 |
| M7 | T1.3 `SecurityException` |
| M8 | T1.3 `IOException` |
| M9–M10 | T1.2b |
| M11 | T1.10 |

---

## Phase 4 — Gates

- [ ] T4.1–T4.3 Build + `FullyQualifiedName~Autostart` (+ new test filters)
- [ ] T4.4 Windows: new tests + `shell_first_run_*` regression
- [ ] T4.5 `scripts/agent/test.sh all` (once)
- [ ] T4.6 `scripts/agent/check-branch-final-newlines.sh 8817b74fa4b80faac0e60fec2702bef6c01aef2b`
- [ ] T4.7 Encoding on touched `.ps1` / `.iss`

---

## Phase 5 — Deferred (separate specs, not blocking P0)

- [ ] T5.1 **Q1 follow-up** — autostart ownership A vs B (installer HKLM vs HKCU policy) — **new spec ID**
- [ ] T5.2 **F-2** — field ACL / AV capture on affected cafe PC (process only; no code)
- [ ] T5.3 **F-7** — WebView2 / `%LOCALAPPDATA%\Checkpoint` profile ACL + disk UX — **new spec ID**

```text
Phase 0 → 1 (RED) → 2 (GREEN) → 3 (mutants) → 4 (gates)
Phase 5 = parallel track, not P0 implement gate
```
