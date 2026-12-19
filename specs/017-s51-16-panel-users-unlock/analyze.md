# /speckit.analyze — S51-16 (`specs/017-s51-16-panel-users-unlock`)

**Date:** 2026-12-19  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, `clarify-questions.md` (roster; answers locked in spec), criteria sha256 `a28258076d8b325a2b20b679055226b8f1d5fe9f67c4117c81037589e73cff02`, Ui/Ux v2.8 sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`  
**Clarify lock:** Q1–Q4 (Stage 1 brief); T1–T7 (**بن**) + PC-1–PC-6 (**Ui/Ux**), **2026-12-19 22:21 Tehran**, `ask-rbsw2v`  
**Verdict:** **PASS** — ready for implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. In-scope criteria **C1..C5 + C10..C11** are fully mapped. Settled Q1–Q4 and locked T1–T7 / PC-1–PC-6 appear in Clarifications, plan consequence tables, locked Persian table, DOM/API contracts, and RED/GREEN tasks. Ui/Ux v2.8 §5.10 (`users.unlock`) and §5.7 silent success (**T2 A**) are honored. **Zero** invented Persian in Stage 2 artifacts. **Zero** scope creep into C6–C9, Create User, `cp-layer.js`, or C# product. **No CRITICAL** findings. **No blockers.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, contradicts locked clarify, or allows implement outside Track P |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Criteria C3 historically cited refresh label `بروزرسانی`; locked **PC-1** is `تازه‌سازی` | **Accepted** — PC-1 / Ui/Ux lock wins; recorded in Clarifications; plan/`USERS_COPY` use `تازه‌سازی` only |
| A2 | LOW | Server remaps `self_unlock_forbidden` to generic Persian; UI must show **PC-4** instead | **Documented** — plan `usersClassifyUnlockError` prefers PC-4 on `code === "self_unlock_forbidden"` |
| A3 | LOW | `GET /api/operator/users` lacks server `RequireManager()` | **Accepted** — panel zero-GET for Operator (C2); no C# fix in Track P |
| A4 | LOW | Mutant candidates not yet review-locked | **Expected** — Stage 3 waits for review + `APPROVED: implement …` |

**CRITICAL / HIGH:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| C1 allow/forbid + PLL/kioskpw intact | § Scope | allow-list / forbidden | T001, P4.5, T1.13 |
| C2 identity + role mount + 0 Operator GET + dup GET guard | § C2 / FR-001–002 | login vars + `usersRefreshForRole` | T1.1–T1.4, P2.1, P2.3, P2.6 |
| C3 list / badges / remaining / loading / errors | § C3 | render + classify GET | T1.5–T1.6, T1.12, P3.1–P3.3 |
| C4 unlock / busy / 204 / errors | § C4 | `usersUnlock` + classify unlock | T1.7–T1.11, P3.4 |
| C5 390 / SEC-U1 / copy hygiene | § C5 | DOM + CSS + text helpers | T1.14, P1.1, P3.5 |
| C10 jsdom + Playwright | § C10 | test matrix | T1.*, T2.*, P4.* |
| C11 MI-01..MI-09 | § C11 | mutant candidates | V4–V5 |
| C6–C9 | Deferred Q1 A | Forbidden | Not tasked |

## Locked clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| Q1 A Track P | Settled + allow-list | Forbidden C# / package / EF | P4.5 |
| Q2 after kioskpw | C2 / FR-002 | `usersInsertSection` | T1.2, P2.3, P2.6 |
| Q3 no Create User | Out of scope | Forbidden | P1.2 |
| Q4 + T3 A `pllFmtRemaining` | C3 | exact helper reuse | T1.6, P3.3 |
| T1 A dynamic | Clarifications | ensure/destroy | T1.2, P2.3 |
| T2 A silent 204 | Clarifications / C4 | no toast/sentence | T1.9, P3.4 |
| T4 A suppressError + AbortController | Clarifications | `usersApi` / timeout | T1.5, T1.11, T1.15, P2.4 |
| T5 A zero `cp-layer.js` | Clarifications / forbidden | Forbidden | P4.5 |
| T6 A new E2E file | Clarifications / C10 | `S51_16_UsersUnlockPanelE2eTests.cs` | T2.* |
| T7 A 1s tick / ≤0 no GET | Clarifications / C3 | tick lifecycle | T1.12, P3.3 |
| PC-1..PC-6 | Locked Persian table | `USERS_COPY` | T1.2, T1.5–T1.7, T1.10 |

## Ui/Ux v2.8 compliance

| Rule | Status |
|------|--------|
| §5.10 `users.unlock` = «باز کردن قفل» | PASS — locked table + C4 |
| §5.10 no self unlock (server 403) | PASS — button gate + PC-4 |
| §5.7 success: page shows change → no toast | PASS — **T2 A** |
| Account unlock ≠ IP unlock | PASS — separate section/keys |
| Zero invented Persian in Stage 2 docs | PASS — only locked / criteria / existing reuse strings |

## Scope creep check

| Risk | Status |
|------|--------|
| «حساب من» / PIN / `Kind=Password` | Absent from plan/tasks |
| Create User UI | Explicitly forbidden |
| `cp-layer.js` edits | Forbidden T5 A |
| `src/**/*.cs` / EF / CI / package | Forbidden Q1 A |
| Editing `OperatorPanelE2eTests.cs` | Forbidden T6 A |
| Changing PLL / kioskpw behaviour | Only coexistence hooks; MI-09 covered |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| DOM ids (`usersAdminSection`, refresh, loading, list host, data-users-*) | Yes |
| Helper names (`usersRefreshForRole`, `usersUnlock`, tick helpers) | Yes |
| Error copy PC-4 / PC-5 / timeout / generic | Yes |
| E2E filename | Yes |
| TDD order RED → GREEN → verify/mutants | Yes |
| `[NEEDS CLARIFICATION]` remaining in spec | **None** |

## Recommended follow-ups (non-blocking)

- Review locks concrete mutants from `plan.md` candidates before Stage 3.
- At implement: call `usersRefreshForRole` **after** `kioskpwRefreshForRole` so Q2 insertAfter has a sibling.
- Prefer PC-4 over remapped generic whenever `err.code === "self_unlock_forbidden"` even if `message` is already Persian generic.

## Analyze sign-off

**READY FOR IMPLEMENT GATE:** pending review mutant lock + `APPROVED: implement specs/017-s51-16-panel-users-unlock` only.  
**BLOCKED:** none.  
**HARD STOP** before `/speckit.implement` / push / PR.
