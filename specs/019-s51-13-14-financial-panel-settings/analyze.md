# /speckit.analyze — S51-13 + S51-14 (`specs/019-s51-13-14-financial-panel-settings`)

**Date:** 2026-12-19  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `clarify-questions.md` (roster; answers locked in spec), criteria sha256 `3e78a9a181e3f8f1d8d93c44692b18f2e792295db73eb73b061f91b378f6f0f1`, Ui/Ux v2.8 sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`, Stage 2 brief sha256 `f3d70fb607a9b8dabe584acf9342444d045efb2cf80ec556d26ed8c22796c574`  
**Clarify lock:** Q1/Q3 (Stage 1); **B1 A**, **Q2/PC-1 A**, **PC-2 B**, **PC-3 A**, **T1–T5 A**, **2026-12-20 01:24 Tehran**, `ask-f22wwj` (Ui/Ux copy **2026-12-20 01:16 Tehran**)  
**Verdict:** **PASS** — ready for implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **C1..C10** are fully mapped. All nine Stage 2 locks appear in Clarifications, locked Persian tables, plan consequence tables, architecture, and RED/GREEN tasks. **Zero** invented Persian in Stage 2 artifacts. **Zero** scope creep into `cp-layer.js`, Billing, bill services, EF, CI, or `package*.json`. Criteria path shorthand `/api/operator/settings/discount-cap` is explicitly resolved by **T1 A** to the live members route. **No CRITICAL** findings. **No blockers.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, contradicts locked clarify, or allows implement outside Lane 2 fence |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Criteria C7/C8 prose cites `/api/operator/settings/discount-cap` | **Accepted** — **T1 A** locks live `/api/operator/members/settings/discount-cap`; plan/tests use members path only |
| A2 | LOW | Criteria C2 cash label «نقد» vs locked **PC-2 B** «پرداخت نقد» | **Accepted** — PC-2 B / Ui/Ux wins for displayed cash label; C2 behaviour (cash default) unchanged |
| A3 | LOW | Criteria C6 direction prose `up`/`down` vs API `Up`/`Down` | **Accepted** — **T3 A** locks PascalCase wire; UI labels Persian |
| A4 | LOW | Ui/Ux F05 “hide group when debt off” vs **B1 A** / C2 show+disable | **Accepted** — **B1 A** (C2 wins) recorded in Clarifications |
| A5 | LOW | F20 Ui/Ux wants switch/segmented; **T2 A** uses checkbox+radios | **Accepted** — T2 A; plan `f20BindDeps` approximates disable-not-hide without `cp-layer.js` |
| A6 | LOW | Mutant candidates not yet review-locked | **Expected** — Stage 3 waits for review + `APPROVED: implement …` |

**CRITICAL / HIGH:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| C1 allow/forbid | § Scope / C1 | allow-list / forbidden | T001, P5.6, T2.7 |
| C2 short-remainder | § C2 + B1/PC-2 | remainder group | T1.1–T1.3 |
| C3 token + 409 + busy | § C3 + PC-3/T5 | confirm + 409 handler | T1.4–T1.7 |
| C4 U9 | § C4 | call graph | T1.8 |
| C5 cp-layer contract / XSS / 390 | § C5 | textContent + forms | T1.10, T2.6, P1.2 |
| C6 F20 | § C6 + T2/T3/T4 | F20 architecture | T2.1–T2.4, P3.2 |
| C7 discount-cap UI | § C7 + Q2/T1/T4 | cap form | T2.5, P3.3 |
| C8 O10 server | § C8 | service/controller | T3.*, P4.* |
| C9 tests | § C9 | test plan | T1–T4, P5, V* |
| C10 MI-01..MI-12 | § C10 | mutant candidates | V4–V5 + map |

## Locked clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| Q1 both bills | Settled | confirm both routes | T1.4–T1.5, T1.9 |
| Q3 single PR | Settled | one branch later | (process) |
| B1 A show+disable | Clarifications / C2 note | remainder UI | T1.1–T1.2 |
| Q2/PC-1 A cap copy | Locked Persian | `CAP_COPY` | T2.5, P3.1 |
| PC-2 B `پرداخت نقد` | Locked Persian | radio titles | T1.1 |
| PC-3 A `stale_preview` | Locked Persian | 409 warning | T1.6 |
| T1 A members path | Clarifications | API contracts | T2.5, T3.* |
| T2 A zero cp-layer | Forbidden | architecture | T2.7, P5.6 |
| T3 A `Up`/`Down` | Clarifications | F20 radios ids | T2.3 |
| T4 A after birthday | Clarifications | index.html buttons | T2.1, P1.1 |
| T5 A extras+preview | Clarifications | `handleStalePreview409` | T1.6 |

## Ui/Ux v2.8 compliance

| Rule | Status |
|------|--------|
| F20 `set.round.*` labels/helps/toast | PASS — locked table |
| F20 six fields + deps (disable not hide) | PASS — plan binder; T2 A controls |
| F05 remainder labels + `f05.short.debt` | PASS — PC-2 B |
| §5.7 toast on manager settings save | PASS — F20 + cap toasts |
| §4.2/§4.3 money/number errors | PASS — locked reuse / Q2 errors |
| Zero invented Persian in Stage 2 docs | PASS |

## Scope creep check

| Risk | Status |
|------|--------|
| `cp-layer.js` edits | Forbidden T2 A |
| Billing / `OperatorBillService` / buffet services / `OperatorControllers` | Forbidden |
| EF / CI / `package*.json` | Forbidden |
| Editing `OperatorPanelE2eTests.cs` | Forbidden — new E2E file only |
| Changing PLL / kioskpw / users behaviour | Only coexistence; MI-12 covered |
| Route move for discount-cap | Forbidden by T1 A |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Discount-cap path members | Yes |
| Button order after `mgrBirthdayBtn` | Yes |
| Direction wire `Up`/`Down` | Yes |
| 409 sequence extras → one preview | Yes |
| Remainder cash label `پرداخت نقد` | Yes |
| E2E filename `S51_13_14_PaymentAndSettingsE2eTests.cs` | Yes |
| TDD order RED → GREEN → verify/mutants | Yes |
| `[NEEDS CLARIFICATION]` remaining in spec | **None** |
| Task count | **56** checkbox items |

## Recommended follow-ups (non-blocking)

- Review locks concrete mutants from `plan.md` candidates before Stage 3.
- At implement: bind F20 deps in a microtask after `cpForm` opens so checkbox changes update `disabled`/`aria-disabled` without `cp-layer.js`.
- Prefer 0 preview POSTs on remainder radio change; never more than 1; never recursive from `renderBill`.
- Reuse `OperatorStrictMoneyJson.ParseBirthdayPercent` for discount-cap strict parse (same `invalid_cap` catalog sentence).

## Analyze sign-off

**READY FOR IMPLEMENT GATE:** pending review mutant lock + `APPROVED: implement specs/019-s51-13-14-financial-panel-settings` only.  
**BLOCKED:** none.  
**HARD STOP** before `/speckit.implement` / push / PR.
