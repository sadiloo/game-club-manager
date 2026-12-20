# /speckit.analyze — Issue #81 (`specs/027-shell-recovery-81`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `8092e4a4e4dde179ed1ca52ef9f20225c80e4e2ff794cf0c7c6c5da741937618`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1`  
**Verdict:** **PASS** — ready for implement approval only (no test/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-7** and **M-01..M-05** map cleanly to FRs, design sections, and task IDs. Classification (TEST SEAM / HARNESS GAP — 0 product defect) is respected: Stage 3 fence is strictly `tests/GameClub.Shell.Windows.IntegrationTests/**` + this specs dir, with **zero** planned `src/**` / Server / migrations / `.github/**` / PR #117 overlap. Plan references **real** symbols and line numbers verified at `edc6ee2a` (`WaitForPanelUnavailableOfflineAsync` `:1801-1823`, test5 `:1321-1452`, flap `:1375-1415`, `FakeShellSeams.Http.OperatorPageOk` `:54-72`, `ci-shell.ps1:110-160`, `PanelNavigationHttpOutcomeTests`, FailureTests `TryReadOfflineSampleObjectAsync` `:1377-1410`). Gate profile is correctly scoped to **`t1566` test-only fast gate** (ForceEmpty RED demo + exact-SHA CI + M-04 green). AC-3 dual-evidence rule explicitly forbids FIX log-only weakening. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Optional `PanelWebViewScriptSample.cs` vs inline ForceEmpty | **Accepted** — plan/tasks allow either; both under allow-list |
| A2 | LOW | Duplicate TryRead helper vs shared Wpf helper | **Accepted** — FR-014 prefers FailureTests pattern; either stays in fence |
| A3 | LOW | test5 recovery today is pathname-only; AC-3 adds log check | **Accepted** — intentional strengthen; 60 s bound unchanged |
| A4 | LOW | M-03 is review-only under lean bar | **Accepted** — criteria states it does not block under lean bar; tasks V3 cover review |
| A5 | LOW | Pure parse unit tests optional and only inside Windows IntegrationTests | **Accepted** — keeps 0 edits to `GameClub.Shell.Tests/**` |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 empty/non-JSON → not yet; no JsonException; success predicates | US1 + FR-001 | §1 | T2.1–T2.2 |
| AC-2 ForceEmpty(N≥8) RED→GREEN | US1 + FR-002 | §2 | T1.1–T1.4, T2.4, V1 |
| AC-3 60 s + log **and** pathname/complete; no log-alone | US2 + FR-003 | §3 | T3.1–T3.3, V3 |
| AC-4 real `:5000` / ci-shell; never FakeHttp-only proof | US3 + FR-004 | §4 | T4.1–T4.2, T1.3 |
| AC-5 flap `:1375-1415` + flash unchanged | US3 + FR-005 | §3 keep | T3.4 |
| AC-6 probe-ok + failed nav ≠ panel-ok (0 src) | US3 + FR-006 | §5 | T4.2–T4.3 |
| AC-7 no sleep/timeout/Skip/weaken; suites untouched | US4 + FR-007 | §6 | C2, T2.2, T5.1 |
| M-01 unguarded Parse → ForceEmpty RED | FR-008 | §7 | T1.*, V1 |
| M-02 empty ⇒ offline observed → fail | FR-009 | §7 | V2 |
| M-03 log-only recovery → review reject | FR-010 | §7 | V3 |
| M-04 PanelNavigationHttpOutcomeTests kill http 0 | FR-011 | §5 | T4.3, V4 |
| M-05 sibling recovers_exactly_once / nav-failure | FR-012 | §5 | T4.4, V4 |
| Fence 0 `src/**` / 0 PR #117 / t1566 | Scope + FR-013 | Structure + Summary | T001, T003, C1, C3 |
| Business clarify = 0 | Clarifications | Clarifications applied | T002 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Offline Persian title locked (assert only) | AC-1 / Goal | §1 success predicate | T2.1 |
| 0 product defect | Classification + Out of Scope | Constitution + Summary | T5.1 |

## Scope creep / PR #117 fence check

| Risk | Status |
|------|--------|
| `src/GameClub.Shell/**` / MainWindow / PanelNavigationHttpOutcome | **Forbidden** (0 product defect) |
| `GameClub.Server/**` / OperatorAuth / OperatorUsers | **Forbidden** — PR #117 disjoint |
| EF migrations | **Forbidden** |
| `.github/**` / `ci-shell.ps1` edits | **Forbidden** — reference only |
| `tests/GameClub.Shell.Tests/**` edits | **Forbidden** — M-04 verify-only |
| FIX `d9f70cab` log-only recovery | **Forbidden** |
| Sleeps / timeout increases / Skip | **Forbidden** |
| Implementing tests/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| test5 name = `shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop` | Yes |
| Helper lines `:1801-1823` / parse `:1812` | Yes |
| Flap `:1375-1415` unchanged | Yes |
| FailureTests guard pattern reuse | Yes |
| Optional `PanelWebViewScriptSample` | Yes |
| AC-3 dual evidence inside 60 s | Yes |
| `t1566` = ForceEmpty RED + 0 src + exact-SHA CI + M-04 | Yes |
| FakeShellSeams OperatorPageOk probe-only | Yes |
| ci-shell.ps1 `:110-160` reference, 0 edit | Yes |
| M-01..M-05 mapped to tasks | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **32** (T000–T003, T1.1–T1.4, T2.1–T2.4, T3.1–T3.4, T4.1–T4.4, V1–V4, C1–C4, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| Empty/non-JSON samples never throw; real offline predicates required | Yes — T2.1 |
| ForceEmpty(8) RED on unguarded + GREEN on guard | Yes — T1.*, T2.4, V1 |
| Recovery = log `nav-completed-panel-ok` **and** `/operator/`+complete ≤60 s | Yes — T3.1–T3.3 |
| Flap + flash asserts unchanged | Yes — T3.4 |
| Real `:5000` via ci-shell; FakeHttp alone insufficient | Yes — T4.1–T4.2 |
| M-04 `PanelNavigationHttpOutcomeTests` green | Yes — T4.3 |
| M-05 sibling / nav-failure on Windows CI | Yes — T4.4, V4 |
| 0 src / 0 PR #117 / fence diff | Yes — C1 |
| No sleep/timeout/Skip | Yes — C2 |
| Exact-SHA CI under t1566 | Yes — C3 |

## Line-number verification (base `edc6ee2a`)

| Reference in Stage 1 docs | Verified |
|---------------------------|----------|
| `ShellPlanAIntegrationTests.WaitForPanelUnavailableOfflineAsync` `:1801-1823` | Yes |
| Unguarded `JsonDocument.Parse` `:1812` | Yes |
| test5 `:1321-1452`; recovery `:1343-1366`; flap `:1375-1415` | Yes |
| Sibling recovers_exactly_once `:1100-1175` | Yes |
| `UnquoteWebViewScriptString` `:2141-2156` | Yes |
| `FakeShellSeams.Http.OperatorPageOk` `:54-72` | Yes |
| FailureTests `TryReadOfflineSampleObjectAsync` `:1377-1410` | Yes |
| `ci-shell.ps1` publish/service/wait `:110-160` | Yes |
| `ShellPaths.PanelOrigin` `:8-9`; `ResolvePanelUrl` `:314` | Yes |
| `ServerStatePoller` 5 s `:36`; probe due `:795-806`; core `:985-1024`; navigate `:1131-1132` | Yes |
| OnNavCompleted panel-ok `:703-733`; `ShouldRecoverFromPanelNavigation` `:1640-1645` | Yes |
| `PanelNavigationHttpOutcome` `:23-46` | Yes |
| `PanelNavigationHttpOutcomeTests` (3 facts) | Yes |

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

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→5 under the Windows IntegrationTests fence with **`t1566`** evidence (ForceEmpty RED→GREEN, M-04 green, exact-SHA CI, 0 `src/**`). No test or product code in this commit. **NO PR** this stage.
