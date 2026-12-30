# Feature Specification: Hide void invoice button from Operator (Issue #27)

**Feature Branch**: `cursor/operator-hide-void-button` (git); SpecKit dir `specs/046-operator-hide-void-button`

**Created**: 2026-12-22

**Status**: Stage 3 — implement under Stage 2 **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-5`)**. Single push; **no PR** (`develop` opens PR).

**Input**: Locked Stage 1 Criteria (`/cursor/stores/bot/briefs/operator-hide-void-button/criteria.md`, sha256 `ec077e10e5e5da4c4108735f3775c90b933c3268167f78f13c6bc5f2a8bd98ef`) — Issue **#27** Lane 1; **FULL gate** (touches `src/GameClub.Server/wwwroot/operator/**`). Criteria **AC-1..AC-17** and pre-plan mutant intents **MI-1..MI-13** are binding. Closes PR #5 re-review I3: void control visible to Operators while the API already 403s.

**Base commit (Stage 2 branch root)**: `5cd9cb1d5acc8611261c8ee66cab853b920e9a80` (`main`, Merge PR #135).

**Classification (Stage 3)**: **FULL gate**. Behavioural `AC-*` + reachable `MI-*` killed with zero survivors. TDD (AC-2 red on base first). Release `-warnaserror` 0W/0E. Exact-SHA `ci.yml` green. Zero source-regex / source-text proofs. Zero invented Persian copy.

**Parallel Lane 2**: Issue #80 (`cursor/guard-restart-tamper-seam` / `specs/045-guard-restart-tamper-seam/**` + `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/**`). **Zero** file overlap.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/046-operator-hide-void-button/**`

### Stage 3 allow-list (planned; document here / plan / tasks)

- `src/GameClub.Server/wwwroot/operator/index.html` — add default `hidden` on `#voidInvoiceBtn`
- `src/GameClub.Server/wwwroot/operator/app.js` — role-based visibility helper + call sites
- New jsdom selftest under `tests/GameClub.Server.Tests/Scripts/` + new xUnit wrapper + new Playwright E2E under `tests/GameClub.Server.Tests/` (OC-4 = A)
- `specs/046-operator-hide-void-button/**`

### Strictly forbidden

- `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/**`, `specs/045-guard-restart-tamper-seam/**` (Lane 2 Issue #80)
- `installer/**`, `src/GameClub.Kiosk*/**`, `src/GameClub.Shell/**`, `.github/workflows/**`, `PackageRemoval*`
- `src/GameClub.Server/Operator/**`, `src/GameClub.Server/Controllers/**`, any other `src/**` outside the two operator wwwroot files
- `cp-layer.js` edits; server void check edits; inventing Persian UI copy; new `Skip=`; sleeps/retries; weakened asserts; source-regex proofs

---

## Goal

Hide `#voidInvoiceBtn` from non-Manager/Owner roles in the operator panel UI, matching the existing server void authorization and the `#managerPanel` / `refreshCafeSettingsUi()` gating pattern. Default the button to `hidden` in markup (no pre-auth flash). Keep label `باطل (مدیر)` and the void click handler unchanged. Keep `OperatorBillService.VoidAsync` 403 check unchanged as defense in depth. Prove **AC-1..AC-17** and kill reachable **MI-1..MI-13** with behavioural jsdom + Playwright tests.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `5cd9cb1d5acc8611261c8ee66cab853b920e9a80` |
| Criteria hash | **PASS** — sha256 `ec077e10e5e5da4c4108735f3775c90b933c3268167f78f13c6bc5f2a8bd98ef` |
| Feature dir | **PASS** — `specs/046-operator-hide-void-button` (OC-5) |
| Git branch | **PASS** — `cursor/operator-hide-void-button` |
| Goal already met on base? | **NO** — `#voidInvoiceBtn` has no `hidden`; never toggled by role |
| Lane 2 Issue #80 overlap | **PASS** — Stage 3 allow-list has **0** Lane 2 paths |
| Business / UI clarify | **PASS** — **0** open (`@Ui/Ux` ruling + `OC-1..OC-5` locked) |
| Spec Kit installed | **PASS** — `.specify/` present; bash scripts |
| Feature pointer | **PASS** — `.specify/feature.json` → `specs/046-operator-hide-void-button` |

### Observed `main` (`5cd9cb1d`) ground truth (read-only)

| Claim | Confirmed on `5cd9cb1d` |
| --- | --- |
| Button markup | `index.html:436` — `<button id="voidInvoiceBtn" type="button">باطل (مدیر)</button>` — **no `hidden` class** |
| CSS | `index.html:21` — `.hidden { display: none; }` |
| Pattern peers | `#managerPanel` (`:315`), `#cafeSettings` (`:378`), `#reportsPanel` (`:406`) — all default-`hidden` |
| App shell | `#app` is `hidden` until login (`:237`); Void still ungated after login |
| `currentRole` | `app.js:3` — `let currentRole = "Operator";` (default before login) |
| Login gating | `app.js:990–1019` — sets `currentRole = user.role`; toggles `#managerPanel` at `:1008`; calls `refreshCafeSettingsUi()` at `:1016` |
| `refreshCafeSettingsUi` | `app.js:3852–3883` — `isMgr = currentRole === "Manager" \|\| currentRole === "Owner"`; toggles `#cafeSettings` / `#reportsPanel` |
| Void handler | `app.js:1981–2009` — no role check; opens `cpForm`; POSTs `/api/operator/invoices/${n}/void` |
| Panel logout / restore | **None** — no panel logout control, no `/me` restore; re-login requires reload |
| Server void | `OperatorBillService.VoidAsync` `:1589`; Manager/Owner check **`:1591–1594`** throws `ApiException(403, "forbidden", "Only a manager may void an invoice.")` |
| Route | `OperatorControllers.cs:392–396` → `invoices.VoidAsync` |
| Existing server test | `S3OperatorPanelAcceptanceTests.s3_scenario_14_invoice_permissions_and_void` — Operator void → 403; Manager empty reason → 400; Manager success |
| Existing UI F6 | `Scripts/s51-06-bill-flows-selftest.mjs` F6 (`:399–446`) drives `#voidInvoiceBtn` via `.onclick()` with default `currentRole = "Operator"`; checks behaviour, not visibility |
| xUnit wrapper | `S51_06_BillFlowsJsTests.cs` → `NodeScriptRunner` |
| Playwright | Existing `*E2eTests.cs` log in via `#username`/`#pin`/`#loginBtn` |

---

## Clarifications

### Locked `@Ui/Ux` ruling — verbatim

Locked by بن + `@Ui/Ux` (`2026-12-22 10:44 Tehran`, `ask-cpl6xc`):

- `#voidInvoiceBtn` defaults to `hidden` in `src/GameClub.Server/wwwroot/operator/index.html` (no pre-auth flash).
- Shown ONLY when `currentRole === "Manager" || currentRole === "Owner"` (completely hidden via `hidden` class otherwise, matching `#managerPanel` and `refreshCafeSettingsUi()`).
- Button label `باطل (مدیر)` stays unchanged (zero invented Persian copy anywhere).
- Server-side `403` check (`OperatorBillService.cs:1591-1594`) stays unchanged for defense in depth.

### Locked open choices (`OC-1..OC-5`) — verbatim

Locked by بن + `@Ui/Ux` (`2026-12-22 10:44 Tehran`, `ask-cpl6xc`):

- **OC-1 = A:** Test reload + login as new role without adding a panel-logout feature.
- **OC-2 = A:** Gate visibility only; keep click handler unchanged so `s51-06` F6 stays intact and server `403` enforces defense in depth.
- **OC-3 = A:** Shared helper called from login handler + `refreshCafeSettingsUi()`.
- **OC-4 = A:** New jsdom selftest + xUnit wrapper + small Playwright test checking computed visibility & network request count.
- **OC-5:** `specs/046-operator-hide-void-button/**`.

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: The `@Ui/Ux` ruling and `OC-1..OC-5` are pre-locked (`2026-12-22 10:44 Tehran`, `ask-cpl6xc`) and recorded verbatim above. Criteria **AC-1..AC-17**, mutant intents **MI-1..MI-13**, file fence, behavioural-proof bar, and zero invented Persian copy are fully specified. No new business / product / Persian UI / pricing ambiguity surfaced during specify. No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.** Do **not** write `APPROVED: implement 046-operator-hide-void-button`.

### Stage 2 binding adjustments (`ADJ-1..ADJ-5`) — 2026-12-22

From `/cursor/stores/bot/briefs/operator-hide-void-button/stage2/REPORT.md` (sha256 `a5e9aabdb546149c8aab1996ba1ac992fe0d822bd55036705d39f129ef6dcc84`). Locked by بن with `APPROVED: implement 046-operator-hide-void-button`.

- **ADJ-1 (AC-1 / M1):** Before login, prove default-hidden via `#voidInvoiceBtn`'s **own** computed style in jsdom (`getComputedStyle(btn).display === "none"` + `classList.contains("hidden")`). Do NOT rely on Playwright `isVisible()`/`checkVisibility()` pre-login (already false on base because `#app` is hidden).
- **ADJ-2 (AC-3):** Do NOT prove AC-3 via jsdom `.click()`/`.onclick()` (fires even on `display:none`). Prove via own computed `display === "none"` + Playwright non-visible/non-actionable check for Operator (never `force: true`) with `0` `POST …/void`.
- **ADJ-3 (AC-10 / M5):** Drive unknown roles (`"Admin"`, `""`) through the real `#loginBtn` flow with mocked login response, not by calling the helper by name.
- **ADJ-4 (AC-14):** Capture `console.error`, jsdom `jsdomError`, and Playwright `pageerror`/`console`, and count **all** network requests for parity vs base (not only void POSTs).
- **ADJ-5 (M7b poll):** Actually execute the 10 s poll callback (capture & invoke `setInterval` callback in jsdom, or use Playwright with `window.__operatorPollIntervalMs` + condition wait; no fixed sleeps).

Locked concrete mutants **M1, M2, M3, M4, M5, M6a, M7a, M7b, M8a, M8b, M9** (11/11). MI-7 / MI-8 / MI-12 dropped per REPORT §4.

---

## Gaps addressed

| ID | Defect (criteria / Issue #27) | Spec response |
| --- | --- | --- |
| **I3** | `#voidInvoiceBtn` visible to Operators after login; server already 403s | **AC-1..AC-10**, **AC-12** — default `hidden` + role allow-list toggle |
| **Flash** | Markup has no default `hidden` (would flash if `#app` were shown early) | **AC-1**, **L-3** |
| **Owner parity** | Must not treat Owner like Operator | **AC-5**, **MI-3** |
| **Role flip** | No panel logout; re-login only via reload | **AC-6**, **AC-7**, **OC-1 = A** |
| **Defense in depth** | Must not weaken server check | **AC-11**, **MI-13** |
| **F6 intact** | Existing void sheet behaviour must stay | **AC-4**, **AC-13**, **OC-2 = A** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Operator never sees or reaches Void (Priority: P1)

As an Operator (or any non-Manager/Owner role), after a real `#loginBtn` login, `#voidInvoiceBtn` MUST be completely hidden (`hidden` class + computed `display: none` / not `checkVisibility()`). A real user click MUST open no void `cpForm` and MUST send **0** `POST …/void` requests. Loading an invoice or poll/grid re-renders MUST NOT re-show Void.

**Why this priority**: Closes Issue #27 / PR #5 I3 — the control must not invite Operators to a guaranteed 403.

**Independent Test**: New jsdom selftest (OC-4) logs in via `#loginBtn` with mocked `role: "Operator"`; asserts rendered visibility + click/request count. Playwright E2E logs in as seeded `operator`/`1111` against the real server.

**Acceptance Scenarios**:

1. **Given** fresh `/operator/` load before login, **When** inspecting `#voidInvoiceBtn`, **Then** it carries `hidden` in shipped markup and is not visible (**AC-1**, **MI-1**).
2. **Given** login as Operator, **When** the app is shown, **Then** `#voidInvoiceBtn` stays hidden after login, after `#loadInvoiceBtn`, and after poll/grid refresh (**AC-2**, **MI-2**, **MI-4**, **MI-9**).
3. **Given** Operator session with Void hidden, **When** a real click is attempted on `#voidInvoiceBtn`, **Then** no void sheet opens and **0** `POST …/void` (**AC-3**, **MI-10**).

---

### User Story 2 — Manager and Owner see and use Void (Priority: P1)

As a Manager or Owner, after login, `#voidInvoiceBtn` MUST be visible. Clicking it opens the existing void `cpForm`. Submitting a trimmed reason sends exactly one `POST /api/operator/invoices/{n}/void`. Success sets `#invoiceDetail` to `باطل شد.`. Existing F6 empty/cancel/success behaviour stays intact (OC-2 = A — handler unchanged).

**Why this priority**: Manager/Owner must keep the working void path; Owner must not be dropped from the allow-list.

**Independent Test**: jsdom login with `role: "Manager"` / `"Owner"`; Playwright with `manager`/`1234` and `owner`/`5678`. Existing `s51-06` F6 stays green unmodified.

**Acceptance Scenarios**:

1. **Given** Manager login, **When** viewing `#invoicePanel`, **Then** Void is visible; click → sheet; submit → one POST + `باطل شد.` (**AC-4**, **MI-6**).
2. **Given** Owner login, **When** same flow, **Then** Void is visible and works identically (**AC-5**, **MI-3**).
3. **Given** existing F6 selftest, **When** run after the change, **Then** M-27…M-31 / FU-1 stay green unmodified (**AC-13**, **OC-2 = A**).

---

### User Story 3 — Role transitions, unknown roles, label, server, fence (Priority: P1)

As a maintainer, Void visibility MUST follow role on every existing auth transition (login, reload → unauthenticated, reload → new role). Unknown/unexpected roles stay hidden (allow-list). Label stays exactly `باطل (مدیر)`. Server void check and scenario 14 stay byte-identical / green. Shared helper (`refreshVoidForRole` or equivalent) is called from login + `refreshCafeSettingsUi()` (OC-3 = A). No new console errors or extra network from the visibility update. Other Manager-only panels unchanged. File fence holds. Exact-SHA CI green.

**Why this priority**: Locks the full AC surface and prevents one-way / deny-list / copy / server regressions.

**Independent Test**: jsdom role flip via reload+login (OC-1 = A); unknown-role injection via `vm.runInContext`; Playwright request-count parity; existing Manager-panel E2Es; `s3_scenario_14` unmodified; diff fence.

**Acceptance Scenarios**:

1. **Given** Manager/Owner then reload + Operator login (and the reverse), **When** inspecting Void, **Then** visibility matches the new role (**AC-6**, **MI-7**).
2. **Given** reload to unauthenticated `#login`, **When** inspecting Void, **Then** it is hidden (**AC-7**; **MI-8** unreachable under OC-1 = A — recorded).
3. **Given** no session-restore path on base, **When** page loads, **Then** Void stays hidden until role is known (**AC-8** → reduces to AC-1).
4. **Given** any role, **When** reading `#voidInvoiceBtn` text and void sheet copy, **Then** label is exactly `باطل (مدیر)` and sheet copy is unchanged (**AC-9**, **MI-11**).
5. **Given** `currentRole` of `""` / `undefined` / `"manager"` / future role, **When** helper runs, **Then** Void is hidden (**AC-10**, **MI-5**).
6. **Given** Stage 3 head, **When** comparing server void sites + scenario 14, **Then** they are unchanged and green (**AC-11**, **MI-13**).
7. **Given** AC flows, **When** counting requests / console, **Then** no new errors and no extra network from visibility (**AC-14**); `#managerPanel` / `#cafeSettings` / `#reportsPanel` / users/kioskpw/pll unchanged (**AC-15**); fence (**AC-17**); exact-SHA CI (**AC-16**).

---

### Edge Cases

- Visibility proof = rendered state (`getComputedStyle(btn).display === "none"` or `!btn.checkVisibility()` **and** `classList.contains("hidden")`). Class alone is not enough (**AC-12**, **MI-10**).
- Allow-list only (`=== "Manager" || === "Owner"`); never a deny-list (**AC-10**, **MI-5**).
- `disabled` / opacity / visibility CSS instead of `hidden` is a fail (**MI-10**).
- One-way show (never re-hide for Operator) fails AC-6 (**MI-7**).
- Re-showing Void on invoice load / poll fails AC-2 (**MI-9**).
- **MI-8** unreachable: OC-1 = A adds no logout path — record as unreachable; AC-7 covered by reload → login screen.
- **MI-12** unreachable: OC-2 = A adds no JS handler guard — record as unreachable; AC-3 via real click on hidden control; server 403 remains.
- Invented Persian copy anywhere is a fail (**AC-9** / ruling).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Shipped `#voidInvoiceBtn` markup MUST include `hidden` by default; not visible before successful Manager/Owner login.
- **FR-002 (AC-2)**: After Operator login (real `#loginBtn` flow), Void MUST stay hidden through invoice load and poll/grid re-renders.
- **FR-003 (AC-3)**: While Operator, real click on Void MUST open no void sheet and send **0** `POST …/void`.
- **FR-004 (AC-4)**: After Manager login, Void MUST be visible; existing void sheet + POST + `باطل شد.` behaviour preserved; F6 behaviours intact.
- **FR-005 (AC-5)**: Same as FR-004 for Owner.
- **FR-006 (AC-6)**: Reload + login as a different role MUST update Void visibility to match the new role (OC-1 = A).
- **FR-007 (AC-7)**: Return to unauthenticated (reload → `#login`) MUST leave Void hidden.
- **FR-008 (AC-8)**: No restore path may show Void before role is known; on base this equals AC-1.
- **FR-009 (AC-9)**: `#voidInvoiceBtn` text MUST remain exactly `باطل (مدیر)`; void sheet copy unchanged; zero invented Persian.
- **FR-010 (AC-10)**: Any `currentRole` other than exactly `"Manager"` or `"Owner"` MUST hide Void (allow-list).
- **FR-011 (AC-11)**: `OperatorBillService.cs:1591–1594` and `OperatorControllers.cs:392–396` MUST stay byte-identical to base; `s3_scenario_14_invoice_permissions_and_void` green and unmodified.
- **FR-012 (AC-12)**: New tests MUST execute real shipped `index.html` / `app.js` / `cp-layer.js` via jsdom selftest + Playwright; assert rendered visibility; **zero** regex/source-text proofs of `app.js`/`index.html`.
- **FR-013 (AC-13)**: Existing operator selftests/E2Es including `s51-06` F6 stay green; F6 unmodified under OC-2 = A.
- **FR-014 (AC-14)**: No new `console.error` / uncaught exceptions across AC-1…AC-7; visibility update adds **0** network requests beyond login's own needs.
- **FR-015 (AC-15)**: `#managerPanel`, `#cafeSettings`, `#reportsPanel`, users/kioskpw/pll sections behave as on base per role.
- **FR-016 (AC-16)**: Every `ci.yml` job green on the exact PR HEAD SHA (Stage 3 merge gate).
- **FR-017 (AC-17)**: Stage 3 diff ONLY allow-list paths; forbidden Lane 2 / installer / Kiosk / Shell / workflows / PackageRemoval / server Operator+Controllers; CRLF=0; no new `Skip=`.
- **FR-018 (OC-3)**: One shared helper (e.g. `refreshVoidForRole`) toggles `hidden` with `!(currentRole === "Manager" || currentRole === "Owner")`; called from login handler (near `#managerPanel` toggle) and from `refreshCafeSettingsUi()`.
- **FR-019 (OC-2)**: `#voidInvoiceBtn` click handler body stays unchanged (visibility gating only).
- **FR-020 (MI)**: Reachable **MI-1..MI-7**, **MI-9..MI-11**, **MI-13** killed behaviourally; **MI-8** and **MI-12** recorded unreachable under OC-1 = A / OC-2 = A.

### Key Entities

- **`#voidInvoiceBtn`**: void control in `#invoicePanel`; Stage 3 visibility target.
- **`currentRole`**: panel role string (`"Operator"` | `"Manager"` | `"Owner"` | unexpected).
- **`refreshVoidForRole()`** (name may vary): shared visibility helper (OC-3 = A).
- **`refreshCafeSettingsUi()`**: existing Manager-panel refresh; must call the helper.
- **Login `#loginBtn` handler**: sets `currentRole` and must call the helper.
- **`OperatorBillService.VoidAsync`**: unchanged server 403 defense in depth.
- **jsdom selftest + Playwright E2E**: primary behavioural proof (OC-4 = A).

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1..AC-17 proven by behavioural jsdom + Playwright (+ existing server scenario 14 for AC-11); zero regex/source-text proofs.
- **SC-002**: Reachable MI-1..MI-7, MI-9..MI-11, MI-13 each applied → named RED behavioural test → restored. MI-8 / MI-12 documented unreachable. Zero survivors.
- **SC-003**: TDD — AC-2 (Operator hidden) RED on base before GREEN product edit.
- **SC-004**: Release `-warnaserror` 0W/0E; full `scripts/agent/test.sh all` (net10.0) green once at end of Stage 3; exact-SHA CI green (**AC-16**).
- **SC-005**: Diff fence = Stage 3 allow-list + specs only; CRLF=0; no new `Skip=`; label exactly `باطل (مدیر)`.

---

## Assumptions

- Seeded logins remain `operator/1111`, `manager/1234`, `owner/5678`.
- `.hidden { display: none; }` remains the gating mechanism (matches `#managerPanel`).
- Re-login as a different role is always via full page reload (OC-1 = A); no panel logout is added.
- F6 continues to activate the handler via `.onclick()` without needing a Manager login (OC-2 = A).
- Spec number `046` is correct; Lane 2 owns `045`.

---

## Out of scope

- Panel logout feature / `/api/operator/auth/logout` / session restore (OC-1 = A)
- JS role guard inside the void click handler (OC-2 = A)
- Changing server void authorization or scenario 14
- Changing void sheet Persian copy or button label
- Full audit of other potentially ungated Manager-only controls → `follow-ups.md`
- Lane 2 Issue #80 paths
- `/speckit.implement` in Stage 2
- Opening a PR in Stage 2
- Writing `APPROVED: implement 046-operator-hide-void-button`
