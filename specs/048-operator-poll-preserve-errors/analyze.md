# /speckit.analyze — Operator poll / background paths preserve `#error` (`specs/048-operator-poll-preserve-errors`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `2634623a834fad5bddb838aa258079b4186cd376f8545577c9d3fdd0c8ea22b5`  
**Clarify lock:** **0 open clarify questions**; **OC-1..OC-7** locked verbatim (spec § Clarifications; بن Stage 2 kickoff)  
**Base:** `2b41baa5a90ec79f8cbc28d370d638f980d4a275`  
**Verdict:** **PASS** — Stage 2 Spec Kit complete; **STOP before implement**; **NO PR**; do **not** write `APPROVED: implement 048-operator-poll-preserve-errors`

## Executive summary

Spec ↔ plan ↔ tasks are consistent with criteria **AC-1..AC-17**, pre-plan mutant intents **MI-1..MI-13**, and locked **OC-1..OC-7**. Classification (**FULL gate**) is respected: Stage 2 fence is **`specs/048-operator-poll-preserve-errors/**` only**; planned Stage 3 fence matches the brief allow-list (`app.js`, two new uniquely named test files, specs). **Zero** Lane 2 Issue #10 / server `.cs` overlap. **Zero** UI copy/layout / dismiss. **Zero** invented Persian. **Zero** source-regex AC proofs planned. All MI-1..MI-13 are reachable under OC-2 = A / OC-4 = A and map to named behavioural killers. Symbols and line anchors verified against `2b41baa5`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Exact `api()` non-empty check may use `textContent` vs `innerText` | **Accepted** — plan locks `#error.textContent` non-empty string; tasks assert exact equality |
| A2 | LOW | Chip update assert wording ("content changes") depends on mocked server-status payload | **Accepted** — selftest supplies distinct before/after payloads; MI-13 kills no-request |
| A3 | LOW | AC-11 busy-cpLayer scenario needs cp-layer loaded in harness | **Accepted** — plan allows loading `cp-layer.js` when required; routing must stay unchanged |
| A4 | LOW | Issue text mentions "dismiss"; OC-3 = A adds none | **Accepted** — locked OC-3 = A; cleared by foreground / replaced by new foreground message |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix (AC-1..AC-17)

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Chip clears on base (RED) | US1 + FR-001 | §1 | T1.1 |
| AC-2 Chip success preserves + updates | US1 + FR-002 | §1 + OC-4 | T1.2, P2.1, V1, V13 |
| AC-3 Chip failure preserves | US1 + FR-003 | §1 + OC-4 | T1.3, P2.1, V2 |
| AC-4 10 s poll success | US1 + FR-004 | §3 + §4a | T1.4, V3–V7 |
| AC-5 5 s prepaid success | US1 + FR-005 | §3 + §4a | T1.5, V4, V8 |
| AC-6 SignalR gridRefresh success | US1 + FR-006 | §4a | T1.6, V3 |
| AC-7 P5/P6 pll preserve | US2 + FR-007 | §3 | T1.9, V11 |
| AC-8 BG fail non-empty preserve + empty paint | US2 + FR-008 | §2 + OC-2 | T1.7, T1.8, P2.2, V12 |
| AC-9 Foreground still clears | US3 + FR-009 | §3 + OC-1 | T1.10, P2.4, V9, V10 |
| AC-10 Foreground failure replaces | US3 + FR-010 | §3 | T1.11, V10 |
| AC-11 cpLayer routing unchanged | US3 + FR-011 | §3 | T1.12, P2.3 |
| AC-12 No loops / no console errors | US3 + FR-012 | §4a | T1.13 |
| AC-13 Existing selftests green | US3 + FR-013 | §3 | T1.14, P2.6 |
| AC-14 No UI copy/layout / dismiss | US3 + FR-014 | §3 + OC-3 | T1.15, P2.5, T3.3 |
| AC-15 File fence / Lane 2 | US3 + FR-015 | Structure + §7 | T001, T004, P2.7, P2.10, T3.2, T3.6 |
| AC-16 Exact-SHA CI | FR-016 / SC-004 | Gate | T3.5 |
| AC-17 No weaken / callback timers | FR-017 / SC-005 | §4a | T1.15, T3.4, T3.6 |

## Mutant coverage matrix (MI-1..MI-13)

| MI | Reachable? | Killer task(s) | Notes |
|----|------------|----------------|-------|
| MI-1 | Yes | V1 ← T1.2 | Revert chip to foreground |
| MI-2 | Yes | V2 ← T1.3 | Chip failure touches `#error` |
| MI-3 | Yes | V3 ← T1.4 / T1.6 | Drop grid `background` |
| MI-4 | Yes | V4 ← T1.4 / T1.5 | Drop prepaid-global `background` |
| MI-5 | Yes | V5 ← T1.4 | Drop low-stock `background` |
| MI-6 | Yes | V6 ← T1.4 | Drop pending-c2c `background` |
| MI-7 | Yes | V7 ← T1.4 | Drop wallet-pending `background` |
| MI-8 | Yes | V8 ← T1.5 | Drop prepaid-status `background` |
| MI-9 | Yes | V9 ← T1.2 / T1.4 / T1.10 | Invert clear guard |
| MI-10 | Yes | V10 ← T1.10 / T1.11 | Default background=true |
| MI-11 | Yes | V11 ← T1.9 | Drop pll suppressError (OC-2 = A) |
| MI-12 | Yes | V12 ← T1.7 | Drop non-empty preserve gate (OC-2 = A) |
| MI-13 | Yes | V13 ← T1.2 chip-update | Skip chip request |

**Zero source-regex killers planned.** All MIs map to behavioural asserts. No unreachable MIs under the locked OC set.

## Ground-truth symbol verification (`2b41baa5`)

| Symbol / claim | Verified |
|----------------|----------|
| `index.html:241` `#error` `role="alert"` | Yes |
| `showError` `:178–185` busy cpLayer → dialog else `#error` | Yes |
| `api()` `:296–339`; clear `:300–302`; failure paint `:322–324` | Yes |
| `refreshServerStatusChip` `:972–988`; foreground `:976`; interval `:1022` | Yes |
| 10 s poll `:1027–1032`; `__operatorPollIntervalMs` | Yes |
| SignalR `gridRefresh` `:1038` | Yes |
| `refreshGrid` `:1117–1120` `{ background: true }` | Yes |
| `refreshPrepaidGlobalAlerts` `:1102` `{ background: true }` | Yes |
| `refreshLowStock` `:346` `{ background: true }` | Yes |
| `refreshPendingC2c` `:1249` `{ background: true }` | Yes |
| `refreshPendingWalletTopups` `:2015` `{ background: true }` | Yes |
| `refreshPrepaidStatus` `:2073` `{ background: true }`; 5 s interval `:2093–2096` | Yes |
| `PLL_POLL_MS` `:4817`; pll poll `:5110–5115`; expiry `:5158–5161`; suppress `:5513–5516` | Yes |
| IM11A N6/r6c-1c / N6/r6c-3 empty `#error` + grid BG 500 must paint | Yes |
| `void-role-visibility-selftest.mjs` setInterval recorder + 10000 ms finder + signalR fake | Yes |
| `VoidRoleVisibilityJsTests.cs` NodeScriptRunner pattern | Yes |
| Lane 2 Issue #10 paths disjoint from Stage 3 allow-list | Yes |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications | Clarifications applied | T002 |
| OC-1..OC-7 verbatim | Clarifications | Clarifications applied table | Phases 1–3 + V* |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Zero UI copy / dismiss (OC-3 = A) | FR-014 / Out of scope | Constraints | P2.5, T3.3 |
| IM11A empty paint kept (OC-2 = A) | AC-8 / FR-008 | §2 | T1.8, P2.2, V12 |
| `[NEEDS CLARIFICATION]` remaining | **None** | **None** | **None** |
| No `APPROVED: implement` | Status | STOP | T000 / T3.7 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| Stage 2 touches non-specs | **None** — specs only |
| Server `.cs` / `OperatorControllers.cs` | **Forbidden** |
| `index.html` / CSS / `cp-layer.js` product edits | **Forbidden** (cp-layer may load in tests only) |
| Existing selftest expectation edits | **Forbidden** |
| Lane 2 Issue #10 / `specs/047-*` | **Forbidden** — overlap 0 |
| Invented Persian / dismiss UI | **Forbidden** |
| Source-regex AC proofs | **Forbidden** |
| New `Skip=` / sleeps / weaken IM11A | **Forbidden** |
| Foreground→helper paths (OC-5) | **Out of scope** |
| Opening a PR this stage | **Forbidden** |
| Implementing product code in Stage 2 | **None** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Chip `{ background: true, suppressError: true }` (OC-4 = A) | Yes |
| Background failure preserve-non-empty + empty paint (OC-2 = A) | Yes |
| Foreground clear/paint unchanged (OC-1 = A) | Yes |
| No dismiss / UI copy/layout (OC-3 = A) | Yes |
| New selftest + xUnit only (OC-6 = A) | Yes |
| AC-1..AC-17 mapped to tasks | Yes |
| MI-1..MI-13 all reachable + killers | Yes |
| FULL gate TDD AC-1 / AC-8-non-empty red-first | Yes |
| Spec number `048` vs Lane 2 `047` | Yes |
| STOP before implement / NO PR | Yes |

## Pipeline status

| Phase | Status |
|-------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open**; OC-1..OC-7 verbatim; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **NOT STARTED** — blocked on explicit parent `APPROVED: implement 048-operator-poll-preserve-errors` |

## Verdict

**PASS.** Stage 2 artifacts for Issue #25 / `048-operator-poll-preserve-errors` are complete and consistent. Single push of `specs/048-operator-poll-preserve-errors/**` only. **STOP before implement.** **NO PR.**
