# /speckit.analyze — S51-01 test-DB leftover gate follow-ups (`specs/042-s51-01-testdb-gate-followups`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `3b79973d8b43d0293b1e5576214e876cca68a95e0cadebd3356ede82a68afaa1`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications; **OC-1..OC-6** verbatim)  
**Base:** `9cd993d3e2515c8832be54551d75d626cd97431a`  
**Verdict:** **PASS** — Stage 1 artifacts consistent; **STOP before implement**; **NO PR**

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-10**, locked **OC-1..OC-6**, and RED intents **R-1..R-8** + control. Classification (**Test/CI-only `t1566` lean / `speed-1`**) is respected: Stage 3 fence matches criteria §3 exactly, with **`0 src/**`**, **0** Lane 1 (`S51_03_*` / `specs/009-*`), **0** app-code mutants, **0** 20× loops. Ground-truth line pins on `9cd993d3` (`ci.yml` 75–92, PrefixedTestDatabase scan/teardown/marker, gate fixture on `server` only, bypass prefixes, unset-template fail-open) match criteria §1. Scratch-workflow rule (separate script, no `run: |` embed, `yaml.safe_load`, delete `agent/scratch/*`) is documented in plan + tasks. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact marker path strategy (BaseDirectory vs temp vs step-local truncate) left to Stage 3 | **Accepted** — AC-1 requires attributable + fail on missing/stale; plan lists defenses; OC-6 bounds edit site |
| A2 | LOW | Whether every collection gets a gate fixture vs teardown+CI-only | **Accepted** — OC-1 prefers record-before-cleanup + CI check alongside `server` throw; tasks say prefer teardown+CI over attaching fixtures everywhere |
| A3 | LOW | Stem-prefix RED may be one combined demo with R-5 | **Accepted** — criteria: if OC-2=widen, one extra stem demo; tasks T5.5 includes it |
| A4 | LOW | Server.Tests exact duration number not yet known (recorded at exact-SHA CI) | **Accepted** — AC-6 / OC-3 require recording from CI log at Stage 3 |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 LEFTOVER line + missing marker fails | US1 + FR-001/007 | §1 | T2.2, T3.*, T5.1–T5.2, V1–V2 |
| AC-2 leak outside `server` | US2 + FR-001 | §1 | T2.1, T5.3, V3 |
| AC-3 widen names / templates excluded | US3 + FR-003 | §2 | T2.3, T5.4–T5.5, T5.9, V4–V5 |
| AC-4 real-path guards | US4 + FR-008 | §5 | T4.2–T4.4, V11 |
| AC-5 catch audit / marker fail-closed | US5 + FR-009 | §6 | T2.5, T3.1, C2 |
| AC-6 serial keep + comment + runtime | US5 + FR-004 | §4 | T4.1, T6.4, V9 |
| AC-7 stale red-green-log | US5 + FR-010 | §7 | T4.5, V10 |
| AC-8a shared factory / no live exclude | US4 + FR-009 | §6 | T2.5, T5.6, V6 |
| AC-8b unset template CI/Release | US4 + FR-005 | §3 | T2.4, T5.7, V7 |
| AC-9 non-weakening / N-1 / B-6 | FR-011 + Edge | §8 | T2.6, T5.8, T6.5, T6.7, V8 |
| AC-10 fence / Lane 1 | Scope + FR-012 | Structure | T001, T6.6, C1, V12 |
| OC-1 pre-cleanup record + CI fail | Clarifications + FR-001 | §1 | T2.1, T3.* |
| OC-2 widen all prefixes | Clarifications + FR-003 | §2 | T2.3, T5.5 |
| OC-3 keep serial | Clarifications + FR-004 | §4 | T4.1 |
| OC-4 unset template | Clarifications + FR-005 | §3 | T2.4, T5.7 |
| OC-5 Kiosk IT via OC-1 | Clarifications + FR-006 | §1 | T3.3 |
| OC-6 ci.yml 75–92 only | Clarifications + FR-007 | §1 | T3.*, C5 |
| R-1..R-8 + control | Success + US | RED demos § | Phase 5 |
| Scratch-workflow rule | Assumptions | Scratch-workflow hard rule | Phase 5 header |
| Clarify = 0 | Clarifications | Clarifications applied | T002 |
| `t1566` / speed-1 / no app mutants | Classification + Gate | Summary + Gate | Phase 0–7 / C4 |
| STOP before implement / NO PR | Status | Summary | Status + Phase 6 note |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1..OC-6 verbatim | Clarifications | Clarifications applied table | Phases 2–3 + C6 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero UI copy/design | Classification | Constraints | C7 |
| Classification Test/CI-only | Goal + Scope | Summary | T000 fence |

## Scope creep / Lane 1 fence check

| Risk | Status |
|------|--------|
| `src/**` | **Forbidden** |
| `S51_03_*` / `specs/009-*` / Lane 1 Issue #91 | **Forbidden** — overlap 0 |
| `scratch-ci.yml` / other ci.yml steps / G2 112–129 | **Forbidden** (OC-5 via `"test net10"` only) |
| `tests/GameClub.Kiosk.Windows.IntegrationTests/**` | **Forbidden** unless بن approves |
| `installer/**` / `scripts/**` / `wwwroot/**` / csproj package bump / xUnit v3 | **Forbidden** |
| Custom `XunitTestFramework` / `TestCollectionOrderer` | **Forbidden** (OC-1) |
| Skip / retry / `\|\| true` / continue-on-error / sleep / weaken asserts | **Forbidden** |
| App-code mutants / 20× loops / committed scratch demos | **Forbidden** |
| Implementing harness/CI in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Base SHA `9cd993d3` | Yes |
| Criteria hash | Yes |
| OC-1..OC-6 text | Yes (verbatim in spec; applied in plan/tasks) |
| File fence §3 | Yes |
| RED R-1..R-8 + control | Yes |
| Scratch-workflow (separate script, `yaml.safe_load`, delete branches) | Yes — plan § + tasks Phase 5 |
| `ci.yml` 75–92 only | Yes |
| N-1 non-regression | Yes |
| Zero UI | Yes |
| Analyze before implement | Yes — this file; no implement tasks executed |

## Ground-truth pin audit (sample)

| Pin | Status on `9cd993d3` |
|-----|----------------------|
| `ci.yml` `"test net10"` 75–92; `dotnet test` 80; `PIPESTATUS` 81 | **Match** |
| Gate fixture Dispose → throw 22–25; `server` wiring 14–17 | **Match** |
| `ListLeftover` 300–320; `IsMinted` 275–298; no-template 330–336 | **Match** |
| `WriteLeftoverLine` 361–369; empty marker catches 391/395 | **Match** |
| `RunSuiteTeardown` 441–448 order DisposeLeaked→Drop→check | **Match** |
| Bypass: `gc_pr4_mig_` :151; `sqlchk_` :81; stems harnesssql/restoreold/seedval/mig/s5109/pr52r5/gridfence/kiosk_attach | **Match** |
| Serial attribute `:7` | **Match** |
| Kiosk IT ProjectReference → Server.Tests; linux.slnf includes both | **Match** |

## Open questions

**None.** Clarify count = **0**.

## Verdict

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→7 under the criteria §3 fence with **`t1566` lean / `speed-1`** evidence (R-1..R-8, exact-SHA 5/5 CI, `0 src/**`, zero Lane 1). No test or CI code in this commit. **NO PR** this stage.
)
