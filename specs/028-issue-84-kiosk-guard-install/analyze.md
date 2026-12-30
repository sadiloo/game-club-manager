# /speckit.analyze — Issue #84 (`specs/028-issue-84-kiosk-guard-install`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `db5dfae39efc6d8f6543fcc2d88e4ae265a3f0a27443a4c8dde6e6a30f5b401d`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` (installer allow-list identical to criteria diagnosis SHA `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1`)  
**Verdict:** **PASS** — ready for implement approval only (no installer/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-8** and **M-01..M-08** map cleanly to FRs, design sections, and task IDs. Classification (**PROVEN INSTALLER PRODUCT DEFECT** — uninstall→reinstall SCM delete-pending race, exit 150) is respected: Stage 3 fence is `installer/**` (named files) + diagnostics-only `scripts/windows/Write-InstallerAcceptanceStepDiagnostics.ps1` + optional `docs/install/**` + this specs dir, with **zero** planned edits to `src/GameClub.Kiosk.Guard/**`, `src/GameClub.Kiosk.Core/**`, or `tests/GameClub.Kiosk.Core.Tests/**` (Lane 2 overlap **0**). Plan references **real** symbols and line numbers verified at `29596bb1` (`CheckpointKiosk.iss:59-61`, `kiosk-postinstall.ps1:96-104` / `:109-126`, `Wait-CheckpointGuardRunning` `:313-350`, `Invoke-B5-KioskInstall.ps1:12-14` / `:41-50`, `KioskWizard.inc.iss:25-33`, diagnostics `:32-42`). Forbidden tactics (fake-green, fixed-sleep fix, stability timeout bump, regex-as-behavioural-proof, pkill, Postgres) are explicit across all three docs. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open business ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | New helper names (`Wait-CheckpointGuardServiceDeleted` / `Wait-CheckpointGuardReadyForRegister`) are plan suggestions | **Accepted** — behaviour locked by AC; Stage 3 may rename if exported consistently |
| A2 | LOW | Uninstall wait may be inline powershell `-Command` vs staged `kiosk-uninstall-guard.ps1` | **Accepted** — plan allows either; packaging + quoted paths required |
| A3 | LOW | AC-8 tests may extend `KioskInstallStatic.Tests.ps1` or a sibling file | **Accepted** — plan/tasks allow either under `installer/tests/**` |
| A4 | LOW | M-08 may be follow-up class if sole survivor | **Accepted** — criteria §4 states this; tasks V8 note it |
| A5 | LOW | Criteria header base `edc6ee2a` vs Stage 1 branch root `29596bb1` | **Accepted** — installer allow-list `git diff --stat` empty between SHAs; Stage 1 uses user-mandated `29596bb1` |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 uninstall Stopped+deleted ≤60 s poll; no silent deadline | US1 + FR-001 | §1 | T2.1–T2.4, V1 |
| AC-2 pending-delete wait; never Start marked-for-delete | US2 + FR-002 | §2 | T3.1–T3.2, T1.2, V2–V3 |
| AC-3 reuse reapplies path/start/failure/SDDL (current SID) | US2 + FR-003 | §2 | T3.3, V5 |
| AC-4 exit 150 + `phase=guard-register`; keep `guard-running` | US3 + FR-004 | §3 | T3.4–T3.5, T1.3, V4, V7 |
| AC-5 Wait 30/5 unchanged | US3 + FR-005 | §3 | T3.5, V6 |
| AC-6 B-5 print log2; fail ∉{0,3010}; fingerprints; no sleep-fix | US4 + FR-006 | §4 | T4.1–T4.4, T1.4, V8 |
| AC-7 Windows CI B-5 + B-7 green | US4 + FR-007 | §5 | C3 |
| AC-8 injected status/clock Pester (4 shapes) | US1/US2 + FR-008 | §6 | T1.1–T1.3, T3.6 |
| M-01 fire-and-forget uninstall | FR-009 | §7 | V1 |
| M-02 skip pending-delete wait | FR-009 | §7 | V2 |
| M-03 Missing-as-ready while exists | FR-009 | §7 | V3 |
| M-04 deadline → success/0 | FR-009 | §7 | V4 |
| M-05 reuse skips SDDL/failure | FR-009 | §7 | V5 |
| M-06 stability wait changed | FR-009 | §7 | V6 |
| M-07 abort missing phase/reason | FR-009 | §7 | V7 |
| M-08 B-5 no log2 print | FR-009 | §7 | V8 |
| Fence 0 Guard / 0 Lane 2 Core | Scope + FR-010 | Structure | T001, T003, C1 |
| Forbidden tactics (sleep/fake-green/regex/pkill/Postgres/BOM/quotes) | FR-011/012 | Risks + Constitution | C2 |
| Business clarify = 0 | Clarifications | Clarifications applied | T002 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria) | Clarifications rationale | Summary | T000 gate only |
| Classification product defect | Goal + Scope | Summary | T5.1 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| `src/GameClub.Kiosk.Guard/**` (incl. OnStop Join) | **Forbidden** — wait in installer instead |
| `src/GameClub.Kiosk.Core/**` / `tests/GameClub.Kiosk.Core.Tests/**` | **Forbidden** — Lane 2 overlap 0 |
| Exit-code rewrite / fake-green | **Forbidden** |
| Fixed `Start-Sleep` / blind timeout bump as the fix | **Forbidden** — polling + deadline only |
| Raising stability `TimeoutSeconds` / zeroing `StableSeconds` | **Forbidden** — AC-5 / M-06 |
| Regex/source-text as behavioural proof for new waits | **Forbidden** — AC-8 injected |
| `pkill -f/-P`, Postgres, `:55432` | **Forbidden** |
| Implementing installer/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = uninstall→reinstall delete-pending → exit 150 | Yes |
| B-5 lines `:12-14` / `:41-45` / `:47-50` | Yes |
| `[UninstallRun]` `:59-61` fire-and-forget | Yes |
| Postinstall skip `:96-104`; Start `:109-115`; wait `:118` | Yes |
| `Wait-CheckpointGuardRunning` `:313-350` injectable pattern reuse | Yes |
| Exit 150 via wizard `:25-33` + PS `:19` | Yes |
| Diagnostics first-log-only `:32-42` / Common `:853-863` | Yes |
| AC-1..AC-8 + M-01..M-08 mapped to tasks | Yes |
| Helper naming flexible but behaviour locked | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **38** (T000–T003, T1.1–T1.4, T2.1–T2.4, T3.1–T3.6, T4.1–T4.5, V1–V8, C1–C4, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| Uninstall → 1060 within ≤60 s poll; deadline not silent | Yes — T2.* / V1 |
| Pending-delete wait; marked-for-delete never started | Yes — T3.1–T3.2 / T1.2 |
| Reuse reapplies failure + SDDL with current SID | Yes — T3.3 / V5 |
| Abort `phase=guard-register` + reason/state/elapsed_ms → 150 | Yes — T3.4 / V4 / V7 |
| Stability still 30/5 + `phase=guard-running` | Yes — T3.5 / V6 |
| B-5 prints log2 before throw; fingerprints; no sleep-fix | Yes — T4.* / V8 |
| Injected Pester four AC-8 shapes | Yes — T1.1–T1.3 / T3.6 |
| Windows CI B-5 + B-7 green | Yes — C3 |
| M-01..M-08 empirical kills | Yes — V1–V8 |
| Fence 0 Guard / 0 Core | Yes — C1 |
| No fixed-sleep fix / fake-green / pkill / Postgres | Yes — C2 |

## Line-number verification (base `29596bb1`)

| Reference in Stage 1 docs | Verified |
|---------------------------|----------|
| `Invoke-B5-KioskInstall.ps1` install `:12-14`; uninstall `:41-45`; second `:47-50` | Yes |
| B-5 fingerprint + post-ok sleep `:51-56` | Yes |
| `CheckpointKiosk.iss` `[UninstallRun]` `:59-61`; `[UninstallDelete]` `:64-66`; `PrepareToInstall` `:79-84` | Yes |
| `KioskWizard.inc.iss` exit 150 `:2`; quoted `-File` `:16`; Rc map `:25-33` | Yes |
| `kiosk-postinstall.ps1` SID/ACL `:77-93`; register skip `:96-104`; Start `:109-115`; stability `:117-126` | Yes |
| `Wait-CheckpointGuardRunning` `:313-350` (GetStatus/Sleep injectables `:321-327`) | Yes |
| `checkpoint-setup-exit-codes.ps1:19` = 150 | Yes |
| `Write-InstallerAcceptanceStepDiagnostics.ps1:32-42` first B-5 log only | Yes |
| `Invoke-AcceptanceCommon.ps1:853-863` first B-5 log only | Yes |
| `KioskInstallStatic.Tests.ps1:32-57` injected Wait-CheckpointGuardRunning cases | Yes |
| `Program.cs:77-84` OnStop Join 5 s (read-only evidence) | Yes |
| BOM on kiosk-postinstall / Common / B-5 / AcceptanceCommon | Yes (`file` → UTF-8 with BOM) |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open business questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→5 under the installer allow-list with injected Pester RED→GREEN, M-01..M-08 kills, and Windows CI B-5/B-7 on the exact SHA. No installer or product code in this commit. **NO PR** this stage.
