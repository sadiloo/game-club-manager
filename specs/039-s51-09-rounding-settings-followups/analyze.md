# /speckit.analyze — S51-09 rounding-settings follow-ups (`specs/039-s51-09-rounding-settings-followups`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `bae6d2b36bfcd809fcf16ff508e71b2fb3648bc0c11a775351bf274b1d0624e2`  
**Clarify lock:** **0 open clarify questions** (spec § Clarifications; AC-7 pre-locked)  
**Base:** `51af5c37808440b17499b4211effb0618064e66b`  
**Verdict:** **PASS** (Stage 1). Ready for parent GO → Stage 3 implement. **STOP — no implement this run.**

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-9**, app mutants **A-01..A-07**, and test/QA intents **T-STALE / T-AUD-1..3 / T-ORC-1..2** map cleanly to FRs, design sections, and task IDs. Classification (**FULL gate / `speed-1`**) is respected: Stage 3 fence is **only** read-path edits in `RoundingSettingsService.cs` + allowed S51_09 test files (+ optional new `S51_09_RoundingSettingsReadPathTests.cs`) + this specs dir, with **`0` other `src/**`**, **`0` UI/wwwroot**, **`0` AuditService / F-3**, **`0` s51-05* / PR #129**. **AC-7** is locked (keep name; clock `14:50`; exact 91,667 / 95,000 / 3,333) — no clarify fork. Ground-truth line numbers verified at `51af5c37` (`GetAsync` `:23-27`, `EnsureRowAsync` `:143-164`, HttpTests `ExecuteDeleteAsync` `:188`, PaymentRegression `:74` = `14,55`). TDD RED→GREEN and concrete mutant needles are planned. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| F1 | LOW | Optional new `ReadPathTests.cs` vs appending into an allowed existing S51_09 file | **Accepted** — plan prefers new file; either stays inside fence |
| F2 | LOW | AC-7 may already green on base once clock→50 + exact asserts (billing already correct) | **Accepted** — criteria still requires AC-2 RED on base; AC-7 is oracle hygiene + locked PO example; do not loosen if green |
| F3 | LOW | Exact whitespace of `GetAsync` body not byte-locked | **Accepted** — behaviour locked (AsNoTracking fast path + EnsureRow fallback; GetLive→GetAsync; Update untouched) |
| F4 | LOW | Out-of-band update via `ExecuteUpdateAsync` vs second-scope SaveChanges | **Accepted** — criteria allows either; both kill tracked staleness |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 untracked ChangeTracker empty | US1 + FR-001 | §1 + tests table | T1.2, T2.4 |
| AC-2 staleness eliminated (RED on base) | US1 + FR-002 | §1 + TDD R1 | T1.1, T1.7, T2.4 |
| AC-3 missing-row seed exact + idempotent | US2 + FR-003 | §1 + tests table | T1.3, T2.5 |
| AC-4 UpdateAsync unchanged / Get→Update / missing update | US2 + FR-004 | §2 | T1.4, T2.3, T2.5 |
| AC-5 DTO/API shape unchanged | FR-005 + Non-goals | §2 + structure | T2.3, T2.5, T3.1 |
| AC-6 audit hygiene (no ExecuteDeleteAsync) | US3 + FR-006 | §3 | T1.5, V9, C2 |
| AC-7 exact oracle 91,667/95,000/3,333 @ 14:50 | US3 + FR-007 + Clarifications | §4 (pre-locked) | T1.6, V10 |
| AC-8 non-weakening | FR-008 | Risks + verify | T3.1, C2 |
| AC-9 DDD/TDD RED-first | FR-009 | TDD sequence | Phase 1 → Phase 2, T000 |
| A-01..A-07 app mutants | Locked mutants + FR-011 | Concrete app mutants | V1–V7 |
| T-STALE / T-AUD-* / T-ORC-* | Locked test mutants | Concrete test mutants | V8–V10 |
| Fence read-path + S51_09 tests + specs | Scope + FR-010 | Structure | T001, T003, C1 |
| Zero UI / API-shape / F-3 / concurrency | Non-goals + Product/UX | Forbidden + risks | T5.2, C1 |
| 0 open clarify / AC-7 locked | Clarifications | Clarifications applied | T002 |
| FULL / speed-1 + CI 5/5 | Classification + SC-005 | Gate + verify | C4 |
| PR #129 / s51-05 overlap 0 | Scope fence | Structure | T003, C1 |
| Scratch CI for DB RED/mutants | Verification (criteria) | Verification plan | T1.7, T3.3, Phase 4 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| AC-7 pre-locked (name + 14:50 + exact) | Clarifications + AC-7 + FR-007 | §4 | T1.6, T002 |
| UI = zero new copy | Product/UX | Summary + forbidden | T5.2 |
| F-3 audit JSON out of scope | Non-goals | Clarifications applied | T5.2 |
| Classification FULL / speed-1 | Classification + Gate | Summary + Gate | Phase 4 / C4 |

## Scope creep / fence check

| Risk | Status |
|------|--------|
| Edits outside read path in `RoundingSettingsService.cs` | **Forbidden** — UpdateAsync/EnsureRow seed/parse/policy untouched |
| Other `src/**` (AuditService, controllers, Operator*, entities, migrations, wwwroot) | **Forbidden** |
| Test helpers / factory | **Forbidden** |
| `s51-05*` / PR #129 | **Forbidden** — overlap 0 |
| `installer/**` / `scripts/**` / `.github/**` / `package*.json` | **Forbidden** |
| UI copy / layout / API-shape | **Forbidden** |
| Skip / regex/source-text / weakened asserts beyond AC-6/7 | **Forbidden** |
| Committed scratch mutants | **Forbidden** |
| First-insert concurrency “fix” | **Out of scope** |
| Implementing product/test code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = tracked GetAsync/GetLive → staleness + audit wipe + wrong-duration oracle | Yes |
| `GetAsync` `:23-27`; `GetLiveAsync` `:30-31`; `EnsureRowAsync` `:143-164`; `UpdateAsync` `:81-109` | Yes |
| HttpTests `ExecuteDeleteAsync` `:188`; PaymentRegression `:74` = `14,55` loose `:79-80` | Yes |
| Untracked fast path + EnsureRow fallback; GetLive→GetAsync; Update tracked | Yes |
| AC-7 keep name; clock 14:50; exact 91,667/95,000/3,333 | Yes |
| PS5 110,000/h; sibling `:52-56` 50-min = 91,667 | Yes |
| AC-1..AC-9 + A-01..A-07 + T-* mapped | Yes |
| TDD RED AC-1/2 before GREEN product | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **37** |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 empty tracker after Get/GetLive | Yes — T1.2, T2.4 |
| AC-2 RED→GREEN staleness | Yes — T1.1, T1.7, T2.1, T2.4 |
| AC-3 seed exact + idempotent | Yes — T1.3, T2.5 |
| AC-4 Update preservation | Yes — T1.4, T2.3, T2.5 |
| AC-5 API/DTO non-regression | Yes — T2.5, T3.1 |
| AC-6 audit before-count hygiene | Yes — T1.5 |
| AC-7 exact oracle @ 14:50 | Yes — T1.6 |
| AC-8 non-weakening | Yes — T3.1, C2 |
| AC-9 RED-first / DDD | Yes — Phase 1→2, T000 |
| A-01..A-07 kills | Yes — V1–V7 |
| T-STALE / T-AUD / T-ORC kills | Yes — V8–V10 |
| Fence + CI 5/5 | Yes — C1–C4 |
| Scratch CI DB proofs | Yes — T1.7, T3.3, Phase 4 |

## Cross-check vs criteria.md (verbatim themes)

| Criteria section | Reflected? |
|------------------|------------|
| Verified facts on `51af5c37` (line pins) | Yes — Preflight ground truth |
| Hand-oracle AC-7 decision (keep name / 14:50 / exact) | Yes — Clarifications + FR-007 + plan §4 |
| Out of scope F-3 + first-insert race + Update semantics | Yes — Non-goals |
| File fence allow/forbid | Yes — Scope + structure + C1 |
| AC-1..AC-9 | Yes — coverage matrix |
| Pre-plan mutants A-01..A-07 + T-* | Yes — locked mutants + Phase 4 |
| Verification scratch CI / forbidden DBs | Yes — Gate profile + verify plan |
| FULL / speed-1 / warnaserror / 5/5 CI | Yes — Classification + C4 |

## Stage 1 deliverable check

| Artifact | Present | Trailing LF / CRLF=0 (Stage 1 target) |
|----------|---------|----------------------------------------|
| `spec.md` | Yes | Required on commit |
| `plan.md` | Yes | Required on commit |
| `tasks.md` | Yes | Required on commit |
| `analyze.md` | Yes | Required on commit |
| `clarify-questions.md` | **No** (0 open) | N/A |
| `src/**` / `tests/**` edits | **None** this stage | N/A |
| PR opened | **No** | N/A |

## Final verdict

**PASS** — Stage 1 Spec Kit complete for `039-s51-09-rounding-settings-followups`. **0 open clarify questions.** Fence, ACs, TDD sequence, and zero-survivor mutant bar are coherent with locked criteria. **Do not implement** until parent issues `APPROVED: implement specs/039-s51-09-rounding-settings-followups` (or equivalent GO).
