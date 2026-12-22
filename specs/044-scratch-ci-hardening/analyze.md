# /speckit.analyze — scratch-ci hardening (`specs/044-scratch-ci-hardening`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `follow-ups.md`, criteria sha256 `b8195303d56c8fe4049f06871d3a957866227a74d0b6bad069403e730b2d1465`  
**Clarify lock:** **0 open clarify questions**; **OC-1..OC-8** locked verbatim (spec § Clarifications; بن `2026-12-22 09:02 Tehran`, `ask-cgmizw`)  
**Base:** `e7b06c0d770873abeda2022628e7c4a651da1433`  
**Verdict:** **PASS** — Stage 2 Spec Kit complete; Stage 3 implement under **ADJ-1..ADJ-7** + **FU-1**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks ↔ follow-ups are consistent with criteria **AC-1..AC-14**, inventory **I-1a..I-5b** / **C-1**, locked **OC-1..OC-8**, and RED intents **R-1..R-9** with concrete exit codes. Classification (**`t1566` lean gate**) is respected: Stage 2 fence is **`specs/044-scratch-ci-hardening/**` only**; planned Stage 3 fence matches the brief allow-list exactly, with **`0 src/**`**, **0** `tests/**` app projects, **0** PR #134 overlap, **0** CODEOWNERS, **0** app mutants, **0** 20× loops. Preflight wrapper (**OC-1** / **AC-12**) and script-side `exit 0` (Lane 2) have zero file overlap. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | OC-4 brief says allowed triggers "`push` on `agent/scratch/**` only" while AC-1 retains `workflow_dispatch` | **Accepted** — AC-1 is authoritative for `on:` keys `{push, workflow_dispatch}`; OC-4's push clause is the branch allow-list; FR-001 / plan §1 state both |
| A2 | LOW | Optional `--root` flag is a Stage 3 interface addition not named in Issue #77 | **Accepted** — required for AC-8 subprocess fixtures without mutating the tree; plan locks default = repo root |
| A3 | LOW | Exact unittest discover vs `python3 -m unittest scripts.agent…` | **Accepted** — plan/tasks lock **discover** form (no `__init__.py`) |
| A4 | LOW | Whether filter-parity vs ci.yml windows step remains after absolute ci.yml check | **Accepted** — plan keeps non-conflicting existing checks; Stage 3 must not reintroduce origin/main empty-diff fail |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 allow-list triggers | US1 + FR-001 | §1 | T2.1, T3.3, T7.2 |
| AC-2 no error swallowing | US1 + FR-004 | §1 | T2.4, T3.4, T7.3 |
| AC-3 permissions allow-list | US1 + FR-003 | §1 | T2.3, T3.4, T7.3 |
| AC-4 secrets | US1 + FR-004 | §1 | T2.5, T3.4, T7.3 |
| AC-5 cleanup structure / tip==SHA | US1 + FR-005 | §1 | T2.6–T2.7, T3.5, T7.4 |
| AC-6 post-merge absolute ci.yml | US1 + FR-006 | §1 | T2.8, T3.6, T7.1 |
| AC-7 clean FAIL / no traceback | US1 + FR-007 | §1 | T2.9, T3.7, T7.5 |
| AC-8 own unittest | US2 + FR-008 | §2 | Phase 3, T3.8 |
| AC-9 runs in CI | US2 + FR-009 | §3 | Phase 4, T7.7 |
| AC-10 github.ref via env (+ sha/status) | US3 + FR-010 | §4 | T5.1–T5.2, T7.8 |
| AC-11 rules ~5 min + scratch≠CI | US3 + FR-011 | §6 | T6.1–T6.3 |
| AC-12 C-1 wrapper | US3 + FR-012 | §5 | T5.3–T5.5, T7.9 |
| AC-13 fence | US4 + FR-013 | Structure | T001, T8.2–T8.3, C1 |
| AC-14 follow-ups S-2 / I-5b | US4 + FR-014 | §7 | T6.4; follow-ups.md |
| I-1a..I-1f | Gaps | Summary + §1–3 | Phases 2–4 |
| I-3 / I-5a | Gaps | §6 | Phase 6 |
| I-4 | Gaps | §4 | Phase 5 |
| I-5b N/A | Clarifications OC-7 | §7 | T6.4 |
| C-1 | Gaps | §5 | T5.3, T7.9 |
| OC-1..OC-8 | Clarifications | Clarifications applied | Phases 2–6 + C5 |
| R-1..R-9 | Success + US | RED demos table | Phase 1 + Phase 7 |
| `t1566` lean / no app mutants | Classification | Summary + Gate | Phase 0–9 / C3 |
| 0 open clarify | Clarifications | Clarifications applied | T002 |
| STOP before implement / NO PR | Status | Summary | Status + T000 / C7 |

## RED coverage (exit codes)

| Demo | Exit / observable locked in plan+tasks |
|------|----------------------------------------|
| R-1 | Base exit **1**; head exit **0** (also without `origin/main`) |
| R-2 | Head exit **1** per forbidden trigger |
| R-3 | Head exit **1** per continue-on-error / id-token / secrets / `\|\| true` |
| R-4 | Head exit **1** per if/needs/tip mutants |
| R-5 | Head exit **1**; one FAIL; no Traceback |
| R-6 | Head exit **0** control |
| R-7 | Mutated step cmds ≠ 0; clean = 0 |
| R-8 | Env used; summary line match |
| R-9 | (a)(b) pass head; (c) fail; (d) NA |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1..OC-8 verbatim + timestamp `ask-cgmizw` | Clarifications | Clarifications applied table | Phases 2–6 + C5 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero UI copy/design | Classification | Constraints | C6 |
| Classification `t1566` lean | Goal + Scope | Summary | T000 fence |
| No `APPROVED: implement` | Status | STOP | T000 / C7 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| `src/**` / `tests/**` | **Forbidden** |
| PR #134 / Issue #85 paths | **Forbidden** — overlap 0; wrapper-only C-1 |
| `.github/CODEOWNERS` | **Forbidden** (OC-2) |
| `scripts/windows/**` / `scripts/ci/**` / `installer/**` | **Forbidden** |
| Other `ci.yml` jobs/steps beyond one addition | **Forbidden** |
| Skip / `\|\| true` / continue-on-error / weaken | **Forbidden** |
| App-code mutants / 20× loops / committed scratch demos | **Forbidden** |
| Implementing workflow/script/rules in Stage 2 | **None** — specs only |
| Push / PR this stage | Single push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Base SHA `e7b06c0d` | Yes |
| Criteria hash `b8195303…1465` | Yes |
| OC-1..OC-8 text | Yes (verbatim in spec; applied in plan/tasks) |
| Stage 2 / Stage 3 fences | Yes |
| RED R-1..R-9 + concrete exits | Yes |
| Test file name `test_validate_scratch_ci.py` | Yes |
| Unittest discover / OC-5 | Yes |
| `ci.yml` after PyYAML pin | Yes |
| Wrapper needle rule | Yes |
| follow-ups S-2a/S-2b + I-5b | Yes |
| Zero UI | Yes |
| Analyze before implement | Yes — this file; no implement tasks executed |

## Ground-truth pin audit (sample)

| Pin | Status on `e7b06c0d` |
|-----|----------------------|
| `validate-scratch-ci.py` deny-list :75–79; weak perms :81–97; weak tip :99–112; empty-diff fail :193 | **Match** |
| `scratch-ci.yml` preflight :41–44; job summary inline :85/:88/:89; cleanup tip :124–128 | **Match** |
| `ci.yml` PyYAML pin :52–58 | **Match** |
| `.cursor/rules/scratch-ci.mdc:12` `~10 min` | **Match** |
| No validator unittest; no CI reference | **Match** |

## Open questions

**None.** Clarify count = **0**. No `clarify-questions.md`.

## Verdict

**PASS** — Stage 2 Spec Kit complete for `044-scratch-ci-hardening`. Specs are consistent with locked criteria (incl. **OC-1..OC-8**) and the `e7b06c0d` codebase. **0 open clarify questions.** Ready for parent **review** / implement approval only. **Do not implement. Do not open a PR. Do not write `APPROVED: implement 044-scratch-ci-hardening`.**
