# Tasks: Shell autostart registry failure is non-fatal (P0) — r3

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) (**canonical T/M IDs** in plan § ID cross-reference)  
**Branch**: `cursor/shell-autostart-nonfatal`  
**Status**: Stage 1 r3 — **STOP before implement**.  
**Rule**: TDD RED→GREEN. Clarify locked. **ZERO** source-regex proofs.

**Implement unlock**: `APPROVED: implement specs/063-shell-autostart-nonfatal`.

---

## Phase 0 — Gate

- [ ] T000 Confirm approval token; clarify locked in `spec.md`
- [ ] T001 [P] Allow-list = `plan.md` § Seams
- [ ] T002 [P] Base `8817b74f`; startup order `:140` before `:148`
- [ ] T003 [P] Clarify routing: Q1 BUSINESS (صادق); Q2 TECHNICAL (بن); Q3 BUSINESS+TECHNICAL (صادق / بن)

---

## Phase 1 — RED tests (mandatory)

**Harness**: `[Collection("windows-shell-sta")]`, `[Trait("Category", "WindowsShell")]`. **F-1**: `finally` → `ResetStoreForTests()`, restore `ShellLogWrite` + `Notifications` + `RunSubKeyPath` default.

- [ ] **T1.1** NEW `ThrowingAutostartStore` — configurable throws on Get / Set / Delete / `IsOptedOut` / `SetOptedOut`
- [ ] **T1.2** `shell_load_continues_when_autostart_set_value_unauthorized` — **FAIL on base**
- [ ] **T1.2b** `shell_load_continues_when_autostart_get_run_value_unauthorized` — **FAIL on base**
- [ ] **T1.3** Mandatory matrix — UAE / `SecurityException` / `IOException` on Set, Get, Delete, **`IsOptedOut`** (with Get=null → `EnsureDefaultOn` `:48`), **`SetOptedOut`** (enable + disable) — **FAIL on base** (BL-R2-2)
- [ ] **T1.4** Log via `ShellSeams.ShellLogWrite` + one real `shell-*.log` read
- [ ] **T1.5** Real **`RegistryAutostartStore`** + `RunSubKeyPath` on `HKCU\Software\CheckpointTest\{guid}\Run`; deny **write** ACE for current user; `Store` = real store instance — survive, `autostart-register-failed`, **`WebViewReadyForTests`**
- [ ] **T1.6** Same setup; deny **read** — survive, `autostart-read-failed`, checkbox **unchecked**, **`WebViewReadyForTests`**, no dispatcher-unhandled (BL-R2-3; killer for M9/M10/M4)
- [ ] **T1.7** In `finally` for T1.5/T1.6: remove ACE, delete **`HKCU\Software\CheckpointTest\{guid}`** tree entirely
- [ ] **T1.9** Recording wrapper around **`ProductionNotificationSeam`** (forwards to production; captures `ShowBalloonTip` args)
- [ ] **T1.8** Four cases via **`PerformClick`** on real autostart menu item (BL-R2-1):
  - (a) start unchecked → enable fails → unchecked + Warning balloon + code points
  - (b) start checked → disable fails → **checked** + balloon
  - (c) write fails + re-read fails → unchecked
  - (d) success toggle → flipped, **no** balloon
- [ ] **T1.10** Deny write to placement file; `Close()` — on base **FAIL**: no `window-placement-save-failed` in log; no `UNHANDLED_EXCEPTION` (BL-R2-4)

**Checkpoint**: T1.2, T1.2b, T1.3, T1.5, T1.6, T1.8, T1.10 fail on base for documented reasons.

---

## Phase 2 — GREEN

- [ ] **T2.1** `AutostartRegistry` Try* + tri-catch incl. opt-out paths
- [ ] **T2.2** **`RunSubKeyPath`** seam (required)
- [ ] **T2.3** `ShellSeams.ShellLogWrite`
- [ ] **T2.4** `MainWindow` TryEnsure
- [ ] **T2.5** `ShellTrayHost` guarded read/toggle/revert/balloon (Warning via production path)
- [ ] **T2.6** `WindowPlacementStore.TrySave` + `SavePlacement`
- [ ] **T2.7** Autostart warning balloon: `ToolTipIcon.Warning` + `\u200f` prefix consistent with production pattern

---

## Phase 3 — Mutants M1–M17

- [ ] **T3.1** NEW `scripts/windows/shell-autostart-nonfatal-mutant-suite.ps1`
- [ ] **T3.2** Run M1–M17 per `plan.md` ID table; artifact log

---

## Phase 4 — Gates

- [ ] **T4.1–T4.3** Build + autostart-filtered tests
- [ ] **T4.4** Windows regression incl. `shell_first_run_*`
- [ ] **T4.5** `scripts/agent/test.sh all`
- [ ] **T4.6** `scripts/agent/check-branch-final-newlines.sh 8817b74fa4b80faac0e60fec2702bef6c01aef2b`
- [ ] **T4.7** Encoding audit

---

## Phase 5 — Deferred (separate specs)

- [ ] **T5.1** Q1 A/B ownership
- [ ] **T5.2** F-2 field ACL / AV evidence
- [ ] **T5.3** F-7 WebView2/profile/disk UX
