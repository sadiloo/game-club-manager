# /speckit.analyze — Hide void invoice button from Operator (`specs/046-operator-hide-void-button`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `follow-ups.md`, criteria sha256 `ec077e10e5e5da4c4108735f3775c90b933c3268167f78f13c6bc5f2a8bd98ef`  
**Clarify lock:** **0 open clarify questions**; `@Ui/Ux` ruling + **OC-1..OC-5** locked verbatim (spec § Clarifications; بن + `@Ui/Ux` `2026-12-22 10:44 Tehran`, `ask-cpl6xc`)  
**Base:** `5cd9cb1d5acc8611261c8ee66cab853b920e9a80`  
**Verdict:** **PASS** — Stage 2 Spec Kit complete; **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks ↔ follow-ups are consistent with criteria **AC-1..AC-17**, pre-plan mutant intents **MI-1..MI-13**, locked `@Ui/Ux` ruling, and **OC-1..OC-5**. Classification (**FULL gate**) is respected: Stage 2 fence is **`specs/046-operator-hide-void-button/**` only**; planned Stage 3 fence matches the brief allow-list (`index.html`, `app.js`, new jsdom + xUnit + Playwright under Server.Tests, specs). **Zero** Lane 2 Issue #80 overlap. **Zero** invented Persian. **Zero** source-regex AC proofs planned. Reachable MIs have named behavioural killers; **MI-8** / **MI-12** explicitly unreachable under OC-1 = A / OC-2 = A. Symbols and line anchors verified against `5cd9cb1d`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Helper name `refreshVoidForRole` is suggested, not mandated | **Accepted** — plan/tasks allow equivalent name; behaviour locked |
| A2 | LOW | New test class / selftest filenames may vary within Server.Tests | **Accepted** — tasks suggest names; fence is path-prefix |
| A3 | LOW | MI-13 is a server mutant outside the change | **Accepted** — criteria §3: confirm scenario 14 still guards; do not commit server weaken |
| A4 | LOW | Playwright may need green UI before some asserts; jsdom carries mandatory RED-first | **Accepted** — tasks require AC-2 RED via jsdom on base first |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix (AC-1..AC-17)

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Default hidden before auth | US1 + FR-001 | §1 | T1.1, P2.1, V1 |
| AC-2 Operator hidden | US1 + FR-002 | §2 + §4a | T1.2, P2.2–P2.4, V2/V4/V9 |
| AC-3 Operator no void path | US1 + FR-003 | §4a | T1.3, V10 |
| AC-4 Manager visible + working | US2 + FR-004 | §3 + §4a | T1.4, P2.5, V6 |
| AC-5 Owner visible + working | US2 + FR-005 | §4a | T1.5, V3 |
| AC-6 Role change via reload | US3 + FR-006 | §4 + OC-1 | T1.7, V7 |
| AC-7 Unauthenticated / reload | US3 + FR-007 | §4 + OC-1 | T1.8 (MI-8 unreachable) |
| AC-8 Initial restore / no early show | US3 + FR-008 | §1 + §4 | T1.8 → AC-1 |
| AC-9 Label unchanged | US2/US3 + FR-009 | §1 | T1.6, P2.1, V11 |
| AC-10 Unknown role → hidden | US3 + FR-010 | §2 | T1.9, V5 |
| AC-11 Server unchanged | US3 + FR-011 | §3 | T1.12, P2.6, V13 |
| AC-12 Behavioural proof (no regex) | FR-012 / SC-001 | §4 + §5 | Phase 1–3; C note |
| AC-13 Existing UI tests green | US2 + FR-013 | §3 | T1.11, P2.7 |
| AC-14 No console errors / extra requests | US3 + FR-014 | §4a | T1.10 |
| AC-15 Other Manager gating unchanged | US3 + FR-015 | §2 | P2.8 |
| AC-16 Exact-SHA CI | FR-016 / SC-004 | Gate | T3.5 |
| AC-17 File fence | FR-017 / SC-005 | Structure + §7 | T001, T004, P2.10, T3.2, T3.6 |

## Mutant coverage matrix (MI-1..MI-13)

| MI | Reachable? | Killer task(s) | Notes |
|----|------------|----------------|-------|
| MI-1 | Yes | V1 ← T1.1 | Drop default `hidden` |
| MI-2 | Yes | V2 ← T1.2/T1.4 | Invert allow-list |
| MI-3 | Yes | V3 ← T1.5 | Drop Owner |
| MI-4 | Yes | V4 ← T1.2/T1.3 | Always show / weak show |
| MI-5 | Yes | V5 ← T1.9 | Deny-list |
| MI-6 | Yes | V6 ← T1.4/T1.5 | Never update after login |
| MI-7 | Yes | V7 ← T1.7 | One-way show |
| MI-8 | **Unreachable** | V8 record | OC-1 = A — no logout path; AC-7 via reload |
| MI-9 | Yes | V9 ← T1.2 after-load | Force-show on load/poll |
| MI-10 | Yes | V10 ← T1.2/T1.3 | disabled/opacity vs `hidden` |
| MI-11 | Yes | V11 ← T1.6 | Label change |
| MI-12 | **Unreachable** | V12 record | OC-2 = A — no handler guard |
| MI-13 | Confirm-only | V13 ← T1.12 | Server outside change; scenario 14 |

**Zero source-regex killers planned.** All reachable MIs map to behavioural asserts.

## Ground-truth symbol verification (`5cd9cb1d`)

| Symbol / claim | Verified |
|----------------|----------|
| `index.html:436` `#voidInvoiceBtn` without `hidden`; label `باطل (مدیر)` | Yes |
| `index.html:21` `.hidden { display: none; }` | Yes |
| `#managerPanel` / `#cafeSettings` / `#reportsPanel` default-`hidden` | Yes (`:315`, `:378`, `:406`) |
| `app.js:3` `let currentRole = "Operator"` | Yes |
| Login `#loginBtn` `:990–1019`; `#managerPanel` toggle `:1008`; `refreshCafeSettingsUi()` `:1016` | Yes |
| `refreshCafeSettingsUi` `:3852–3883`; `isMgr` `:3854` | Yes |
| Void handler `:1981–2009` — no role check; POST void; `باطل شد.` | Yes |
| No panel logout / `/me` restore in `app.js` | Yes (criteria + spot search) |
| `OperatorBillService.VoidAsync` `:1589`; check `:1591–1594` | Yes |
| `OperatorControllers.cs` void route `:392–396` | Yes |
| F6 in `s51-06-bill-flows-selftest.mjs` `:399–446` | Yes |
| `S51_06_BillFlowsJsTests.cs` NodeScriptRunner wrapper | Yes |
| Lane 2 paths disjoint from Stage 3 allow-list | Yes |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| `@Ui/Ux` ruling verbatim + timestamp `ask-cpl6xc` | Clarifications | Clarifications applied table | Phase 0 / P2.* |
| OC-1..OC-5 = A (OC-5 = specs/046-*) | Clarifications | Clarifications applied | Phases 1–3 + V8/V12 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero invented Persian | Ruling + FR-009 | Constraints | T1.6, T3.3 |
| `[NEEDS CLARIFICATION]` remaining | **None** | **None** | **None** |
| No `APPROVED: implement` | Status | STOP | T000 / T3.7 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| Stage 2 touches non-specs | **None** — specs only |
| `Operator/**` / `Controllers/**` / server void edit | **Forbidden** |
| `cp-layer.js` | **Forbidden** |
| Lane 2 Guard/** + specs/045-* | **Forbidden** — overlap 0 |
| `installer/**` / Kiosk* / Shell / workflows / PackageRemoval | **Forbidden** |
| Invented Persian / label change | **Forbidden** |
| Source-regex AC proofs | **Forbidden** |
| New `Skip=` / sleeps / weaken F6 or scenario 14 | **Forbidden** |
| Panel logout feature / handler JS guard | **Out of scope** (OC-1/OC-2 = A) |
| Opening a PR this stage | **Forbidden** |
| Implementing product code in Stage 2 | **None** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Default `hidden` + Manager/Owner allow-list via `hidden` class | Yes |
| Shared helper from login + `refreshCafeSettingsUi` (OC-3 = A) | Yes |
| Handler + server byte-identical (OC-2 = A / AC-11) | Yes |
| Reload semantics for role flip / unauthenticated (OC-1 = A) | Yes |
| jsdom + xUnit + Playwright (OC-4 = A) | Yes |
| AC-1..AC-17 mapped to tasks | Yes |
| MI-1..MI-13 reachable/unreachable + killers | Yes |
| FULL gate TDD AC-2 red-first | Yes |
| Spec number `046` vs Lane 2 `045` | Yes |
| STOP before implement / NO PR | Yes |

## Pipeline status

| Phase | Status |
|-------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open**; ruling + OC-1..OC-5 verbatim; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **NOT STARTED** — awaiting `APPROVED: implement 046-operator-hide-void-button` |

## Verdict

**PASS.** Stage 2 Spec Kit artifacts for Issue #27 / `046-operator-hide-void-button` are complete, consistent, and FULL-gate ready. Single push of `specs/046-operator-hide-void-button/**` only. **STOP before implement. DO NOT open a PR. DO NOT write the approval token.**
