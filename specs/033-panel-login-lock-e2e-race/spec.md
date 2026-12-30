# Feature Specification: PanelLoginLockUiE2eTests late `page.Request` attachment race

**Feature Branch**: `cursor/panel-login-lock-e2e-race` (git); SpecKit dir `specs/033-panel-login-lock-e2e-race`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/panel-login-lock-e2e-race/criteria.md`, sha256 `1c781533bb9b0450d51644da15ea644ce4ff8e81683c031992deeb4c7b99dbc5`) — root-cause proof, file fence, **AC-1..AC-8**, **M-01..M-05**, TEST-ONLY (`t1566` fast gate). Issue: `sadiloo/game-club-manager#76`. Target failure: `PanelLoginLockUiE2eTests.e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` (Assert.Contains at `:199`).

**Base commit (Stage 1 branch root)**: `17b8871e8ca93a9184fab010a9020a4799b4c41d` (`main`, merge of PR #122).

**Classification (Stage 3)**: **TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Product panel-login-lock paths in `OperatorControllers` / `app.js` are **untouched**. Classification stays TEST-ONLY unless implementation discovers a real product defect (e.g. panel never issues `GET …/client-ips`) — then **STOP and escalate** to full gate / بن; do **not** patch `src/**` in this lane.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - Tests: `tests/GameClub.Server.Tests/**` — primarily `PanelLoginLockUiE2eTests.cs` (expected diff: that file only; helper change inside same file allowed)
  - Specs: `specs/033-panel-login-lock-e2e-race/**`
- **Forbidden**:
  - **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**
  - **0** overlap with Lane 1 PR #123 (`installer/**`, `scripts/windows/ci-installer.ps1`, `specs/031-kiosk-postinstall-password/**`)
  - No committed `Task.Delay`/sleep as the race fix; no timeout increases; no Skip/Trait exclusion; no retry loops / xunit retry attributes; no weakened or removed assertions; no forcing an extra GET (e.g. clicking `#pllRefreshBtn`) to manufacture the request

**Product / UX**: No operator-facing change. Persian UI strings and unlock behaviour stay as already asserted. Under TEST-ONLY, only the Playwright request-collector arming order changes.

**Stage 3 Gate Profile (`t1566`)**:
- Exact-SHA **5/5 `pull_request` CI green**; ubuntu net10 job MUST run and pass this test (visible in log/TRX) (**AC-8**)
- Scratch-only delay injection **RED→GREEN** (not committed) (**AC-5**)
- Fixed test **≥20** consecutive local runs (if Playwright runnable) or CI green; full `GameClub.Server.Tests` unaffected (**AC-7**)
- Mutants **M-01..M-05** killed (test-proof mutants under `t1566`; no app-code mutant gate)
- **0** surviving forbidden tactics (**AC-6**)

---

## Goal

Eliminate the nondeterministic failure in `e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` caused by attaching `page.Request +=` **after** `LoginAsAsync` returns — i.e. after login already triggered `GET /api/operator/panel-login-lock/client-ips`. Arm the panel-login-lock request collector **before** the login click (and before Goto) that triggers that GET; keep every existing assertion (including method GET + URL `client-ips`); leave sibling OK listeners alone; prove via scratch RED→GREEN + mutants + exact-SHA CI — without touching product code.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `17b8871e8ca93a9184fab010a9020a4799b4c41d` |
| Criteria hash | **PASS** — sha256 `1c781533bb9b0450d51644da15ea644ce4ff8e81683c031992deeb4c7b99dbc5` |
| Feature dir | **PASS** — `specs/033-panel-login-lock-e2e-race` |
| Git branch | **PASS** — `cursor/panel-login-lock-e2e-race` |
| Goal already met on base? | **NO** — `:153` still `LoginAsAsync` then `:154-160` attach; `:199` Assert.Contains still race-prone |
| Lane 1 overlap | **PASS** — Stage 3 allow-list has **0** `installer/**` / `scripts/**` / `specs/031-*` |
| Business clarify | **PASS** — **0** open (criteria §7: PO / business decision none needed) |

### Observed `main` (`17b8871e`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **TEST-ONLY (`t1566`)** — flake is late Playwright listener; app UI/asserts before `:199` pass |
| Flaky fact | `PanelLoginLockUiE2eTests.cs:136` — `e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` |
| Late listener | `:153` `LoginAsAsync` → `:154-160` `page.Request +=` collector → `:199` Assert.Contains GET+client-ips |
| `LoginAsAsync` | `:85-94` — `NewPanelPageAsync` → Goto → fill → click `#loginBtn` → WaitForSelector `#app:not(.hidden)` → return |
| Post-login refresh | `app.js:1017` / `:3873-3874` → `pllRefreshForRole` (`:5141`) → `pllLoadList` → `GET …/client-ips` (`:5533`) |
| Unlock path | `app.js:5473` POST `client-ips/unlock` then local `pllRenderList` — **no** second GET client-ips |
| Unlock listener (OK) | `:173-179` attached **before** unlock click `:181` |
| Owner/operator listener (OK) | `:220-226` attached **before** GotoAsync/login `:228-231` |
| Sibling audit | Exactly **1** LATE site (`:154`); all other Request/Response / WaitFor* sites OK (see plan table / AC-4) |
| CI evidence (criteria) | Fail jobs `152453217205` (run `49519007147`), `152420328928` (run `49509528141`) on `21a0efc5`; same SHA green job `152419343106` (run `49509241954`) |
| QA repro | main `2c31f0b6` + 3 s delay before `page.Request +=` → fails |
| Collection | `[Collection("server")]` (`:10`) |
| TFM | Linux CI runs net10.0 (ubuntu job that hosts this Playwright E2E) |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale: Locked `criteria.md` §7 states **PO / business decision: None needed**. AC-1..AC-8, M-01..M-05, TEST-ONLY/`t1566` classification, file fence, sibling audit (exactly 1 LATE site), scratch RED→GREEN shape, and forbidden tactics are fully specified. No operator-facing copy, UX, pricing, or policy choice is introduced. No non-obvious technical ambiguity remains that would change Stage 3 behaviour (allowed fix shapes in AC-1 are equivalent: arm listener before Goto/login click).

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-RACE** | Collector attached after login returns; first GET client-ips may already have fired | **AC-1** — arm collector before Goto / `#loginBtn` click |
| **G-ASSERT** | Temptation to loosen GET+client-ips check or force a refresh GET | **AC-2** / **AC-6** — keep method GET + URL client-ips; no manufactured GET |
| **G-SIB** | Other listener sites might share late-attach pattern | **AC-4** — full audit; exactly 1 LATE; no other file needs change |
| **G-OTHER** | Helper change must not break other LoginAsAsync callers | **AC-3** — owner/operator + ip-settings + unlock listener semantics unchanged |
| **G-FAKE** | Sleep / timeout bump / Skip / retry / weaken | **AC-6** — forbidden |
| **G-DEMO** | Need deterministic RED before GREEN | **AC-5** — scratch 3 s delay at old attach point |
| **G-STABLE** | Need local/CI stability | **AC-7** / **AC-8** — ≥20 local or CI green; 5/5 exact-SHA CI |
| **G-MUT** | Fix-regression / assertion weaken survivors | **M-01..M-05** scratch kills |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Listener armed before login-triggered GET (Priority: P1)

As CI on ubuntu net10, `e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` MUST register the panel-login-lock request collector on the page **before** the Goto / `#loginBtn` click that triggers the first `GET …/client-ips`, so `:199` observes that GET even when it fires immediately after login.

**Why this priority**: Direct fix for Issue #76 / AC-1 / M-01 / M-05.

**Independent Test**: After fix, fact green under race pressure; scratch 3 s delay between login completion and the **old** late-attach point makes **pre-fix** fail at Assert.Contains GET+client-ips and **post-fix** pass with the same delay after login (**RED→GREEN**).

**Acceptance Scenarios**:

1. **Given** a locked client IP and a manager login, **When** the collector is armed before Goto/login click, **Then** `Assert.Contains(panelCalls, GET && client-ips)` passes (**AC-1**, **AC-2**).
2. **Given** scratch `Task.Delay(3000)` at the old post-login attach point on unfixed code, **When** the test runs 3/3, **Then** it fails at the GET client-ips Assert.Contains; with the same delay after the fixed login returns, 3/3 pass (**AC-5**).
3. **Given** a mutant that moves the listener back after login (M-01) or invokes a LoginAsAsync hook after `#loginBtn` click (M-05), **When** scratch delay is present, **Then** the test goes RED (**M-01**, **M-05**).

---

### User Story 2 — Assertions and sibling tests preserved (Priority: P1)

As a reviewer, every existing assertion in the flaky fact MUST keep equal or stronger semantics; the other two facts in the file and all audited sibling listener sites MUST keep their behaviour; callers of `LoginAsAsync` that do not need a listener MUST behave identically.

**Why this priority**: AC-2, AC-3, AC-4.

**Independent Test**: Diff touches only `PanelLoginLockUiE2eTests.cs` (+ specs); owner/operator and ip-settings facts stay green; sibling files unchanged.

**Acceptance Scenarios**:

1. **Given** the fixed fact, **When** it runs, **Then** IsIpLocked pre-check; `#pllIpLocksSection` and `[data-pll-client-ip=lockedIp]` appear; titles `قفل‌های IP` / `پایان قفل`; unlock POST body `clientIp == lockedIp`; row disappears or `قفل این دستگاه باز شد.`; IP unlocked server-side; re-login 200; GET+client-ips observed (**AC-2**).
2. **Given** owner/operator and ip-settings facts, **When** suite runs, **Then** behaviour unchanged (**AC-3**).
3. **Given** the AC-4 audit table, **When** Stage 3 lands, **Then** only the LATE `:154` site is fixed; no other `tests/GameClub.Server.Tests/**` file changes (**AC-4**).

---

### User Story 3 — Forbidden tactics + proof under `t1566` (Priority: P1)

As the gatekeeper for TEST-ONLY, Stage 3 MUST show scratch RED→GREEN, M-01..M-05 kills, ≥20 local or CI green, and 5/5 exact-SHA CI with this test executed — with **0 `src/**`**.

**Why this priority**: AC-5..AC-8, AC-6, `t1566` close.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD, **When** forbidden tactics are grepped, **Then** none present (**AC-6**).
2. **Given** fixed test, **When** run ≥20× locally (if Playwright runnable) or shown green on CI, **Then** all green; full `GameClub.Server.Tests` unaffected (**AC-7**).
3. **Given** exact Stage 3 SHA, **When** `pull_request` CI runs, **Then** 5/5 green and ubuntu net10 log/TRX shows this test passed (**AC-8**).

---

## Edge Cases

- First GET client-ips may complete before `LoginAsAsync` returns (primary flake).
- Unlock POST is observed by a **second** listener attached before unlock click — must stay OK; do not conflate with the GET collector.
- Owner/operator fact already arms before Goto — do not regress to post-login attach.
- `LoginAsAsync` callers that ignore optional hooks must keep identical control flow.
- Scratch delay must not be committed; no `#pllRefreshBtn` click to manufacture a GET.
- If product never issues GET client-ips after correct arming → escalate (not a silent src patch).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Panel-login-lock request collector MUST be registered on the page before the login click (and before Goto) that triggers the first GET client-ips — e.g. split `LoginAsAsync` (`NewPanelPageAsync` → attach → Goto/login), optional `onPageCreated`/listener hook on `LoginAsAsync`, or `WaitForRequestAsync` / `RunAndWaitForRequestAsync` armed before `#loginBtn` click.
- **FR-002 (AC-2)**: Every existing assertion in this test stays with equal or stronger semantics, including final `Assert.Contains` requiring method **GET** and URL containing **client-ips** (no loosening to any method / any URL; no removal).
- **FR-003 (AC-3)**: Other two tests in the file (owner/operator, ip-settings) and the `:173` unlock listener keep their semantics; `LoginAsAsync` callers that do not need a listener behave identically.
- **FR-004 (AC-4)**: Sibling audit of all Request/Response listener and WaitForRequest/Response sites in `tests/GameClub.Server.Tests/**` at `17b8871e` recorded; exactly 1 LATE site; no other file needs change; implementation must not regress OK sites.
- **FR-005 (AC-5)**: Scratch-only delay (e.g. `Task.Delay(3000)`) between login completion and old listener attachment → RED 3/3 pre-fix; same delay after fixed login returns → GREEN 3/3; injection not committed.
- **FR-006 (AC-6)**: No committed Delay/sleep as fix; no timeout increases; no Skip/Trait exclusion; no retries; no weakened/removed asserts; no manufactured extra GET; no `src/**` edits.
- **FR-007 (AC-7)**: Fixed test ≥20 consecutive local runs (if Playwright runnable) or CI green; full `GameClub.Server.Tests` unaffected.
- **FR-008 (AC-8)**: Exact-SHA 5/5 `pull_request` CI green; ubuntu net10 job shows this test executed and passed.
- **FR-009 (M-01..M-05)**: All five mutant intents killed (test-proof under `t1566`).
- **FR-010 (Fence)**: Stage 3 edits stay in `tests/GameClub.Server.Tests/**` + this specs dir; **0** `src/**` / `installer/**` / `scripts/**` / `.github/**`; **0** Lane 1 overlap.

### Key Entities

- **`PanelLoginLockUiE2eTests`**: Playwright E2E class; `LoginAsAsync` / `NewPanelPageAsync`; flaky manager unlock fact.
- **`panelCalls` collector**: `page.Request` handler filtering `panel-login-lock` URLs; must observe GET client-ips.
- **`pllRefreshForRole` / `pllLoadList`**: Panel JS that issues GET client-ips after manager login (read-only evidence).
- **Unlock path**: POST unlock + local redraw (read-only; explains why late collector cannot be rescued).
- **`t1566`**: Test-only fast gate — exact-SHA CI + scratch RED→GREEN + `0 src/**`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Fact never fails at `:199` because the GET fired before the collector was attached (**AC-1**).
- **SC-002**: GET+client-ips assertion and all prior asserts remain strong (**AC-2**).
- **SC-003**: Sibling tests / OK listeners unchanged in behaviour (**AC-3**, **AC-4**).
- **SC-004**: Scratch RED→GREEN captured; no committed delay (**AC-5**, **AC-6**).
- **SC-005**: ≥20 local or CI green; full suite unaffected; 5/5 CI with test executed (**AC-7**, **AC-8**).
- **SC-006**: M-01..M-05 killed; fence = Server.Tests + specs only (**FR-009**, **FR-010**).

## Assumptions

- Preferred fix shape: smallest change that arms the collector before Goto/login — split login helper for this fact, optional hook on `LoginAsAsync`, or Playwright `WaitForRequestAsync`/`RunAndWaitForRequestAsync` before `#loginBtn`. Stage 3 picks one; all satisfy AC-1.
- Sibling audit at base is complete: exactly 1 LATE site; Stage 3 must not open other files unless a new LATE site appears.
- Product GET client-ips on manager login is already correct; TEST-ONLY holds unless that GET is absent after correct arming.
- Scratch delay / mutants are never committed.

## Out of Scope

- Any committed edit to `src/**`, `installer/**`, `scripts/**`, `.github/**`.
- Lane 1 PR #123 paths / `specs/031-kiosk-postinstall-password/**`.
- Weakening or removing the GET+client-ips assertion; manufacturing a refresh GET.
- Sleeps, timeout increases, Skip, retries in committed code.
- Opening a PR in Stage 1.
- Changing CI workflows.

## Locked acceptance criteria (verbatim mapping)

| ID | Locked criterion (criteria.md) |
| --- | --- |
| AC-1 | Listener armed before trigger (before login click and before Goto) |
| AC-2 | All existing assertions preserved; GET + client-ips filter kept |
| AC-3 | Other two tests + unlock listener + non-listener LoginAsAsync callers unchanged |
| AC-4 | Sibling audit: exactly 1 LATE site; no other file needs change |
| AC-5 | Scratch delay RED→GREEN demo (not committed) |
| AC-6 | Forbidden fixes listed (no Delay/Skip/retry/weaken/extra GET/src) |
| AC-7 | ≥20 local consecutive or CI green; full Server.Tests unaffected |
| AC-8 | Exact-SHA 5/5 PR CI; ubuntu net10 shows test executed and passed |

## Locked mutants (verbatim mapping)

| ID | Mutant | Must fail / be detected |
| --- | --- | --- |
| M-01 | Move listener back after login + scratch delay | RED at GET client-ips Assert.Contains |
| M-02 | Drop method filter on GET client-ips assert (any method) | Reviewer flags as weakened (AC-2) / detected |
| M-03 | Remove/negate final Assert.Contains | Reviewer detection (AC-2 preservation) |
| M-04 | Collector filter no longer records client-ips (wrong substring) | RED |
| M-05 | LoginAsAsync hook invoked after `#loginBtn` click instead of before | Scratch delay → RED |

## RED → GREEN proof plan (Stage 3, scratch-only injection)

1. **RED**: On base / unfixed, insert `await Task.Delay(3000)` between login completion and the old `page.Request +=` attachment; run the flaky fact 3/3 → fail at Assert.Contains GET+client-ips.
2. **GREEN**: Apply AC-1 fix; place the same scratch delay after login returns (before remaining steps); run 3/3 → pass; remove delay (not committed).
3. **Mutants**: Empirically apply M-01..M-05 on scratch; each mapped detection/red → restore → green.
4. **CI**: 5/5 `pull_request` green on exact HEAD SHA; ubuntu net10 TRX/log shows this test passed (**AC-8**).
