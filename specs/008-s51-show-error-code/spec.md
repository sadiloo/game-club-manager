# Feature Specification: S51 show-error-code setting

**Feature Branch**: `cursor/s51-show-code` (git); SpecKit dir `specs/008-s51-show-error-code`

**Created**: 2026-12-16

**Status**: Clarify locked (Q1–Q4). **Plan written** — do not tasks/implement until the coordinator writes `APPROVED: implement specs/008-s51-show-error-code`.

**Input**: KERNEL-SK v1 Checkpoint v3 — S51 show-error-code setting: specify + clarify ONLY

**Product / copy**: Artifacts English; operator UI text Persian. Invented UI text = defect. C3 ON display format/label is user-visible copy → BUSINESS clarify (agent must not decide).

**Base commit**: `9fb4b8ea382a5cc881c2f3d978d8752447091d0c` (`origin/main`, verified `git ls-remote`)

**Criteria source**: LOCK-1 file `/workspace/briefs/s51-show-code/criteria.md` (sha256 `130c70f18f0f806572336ccfd6d4732362d38713987e6f3a7c6f7a6e2e7d7af2`) — file absent in this environment; criteria below are **verbatim** from the task brief block 5. Do not add, rewrite, or weaken. Anything new → FOLLOW-UP list only.

**Related (read-only)**: S51-02 PR #88 merge `9fb4b8ea` — operator errors `{code, error, message}` with Persian `message`; panel shows `message` today (`wwwroot/operator/app.js`). صادق approved setting 2026-12-16 11:10 Tehran (t1585s6272): show error code next to message, default OFF. Spec `specs/004-forms-s51-02-errors/`.

---

## Goal

Add one operator setting **"show error code"** (default **OFF**). When **ON**, the operator panel shows the server `code` next to the Persian `message` for operator API errors. When **OFF**, panel error display stays byte-identical to today. Server API response bodies are unchanged in both states. Setting persists via the existing operator settings mechanism; only authorised operators may change it.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA vs `origin/main` | **PASS** — `git ls-remote origin refs/heads/main` = `9fb4b8ea382a5cc881c2f3d978d8752447091d0c`; branch `cursor/s51-show-code` created from that SHA |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Criteria LOCK-1 path | **MISSING FILE** — `/workspace/briefs/s51-show-code/criteria.md` not on disk; LOCK-1 text taken verbatim from brief block 5 (same C1–C7 + out-of-scope line) |
| Goal already met? | **NO** — no show-error-code setting; `api()` paints `j.message` only (`app.js:127`) |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| Operator settings entity / service / controller path chosen in TECHNICAL clarify | One new boolean; DDD service testable without HTTP host; controller delegates only |
| At most one EF Core migration named after this spec ID | Required if persistence adds a DB column/table (see § Evidence — migration) |
| `src/GameClub.Server/wwwroot/operator/app.js` (+ `index.html` if a control is added there) | Settings UI control + error display when ON |
| `tests/GameClub.Server.Tests/**` | Setting default/auth/persist + display-helper behaviour |
| `specs/008-s51-show-error-code/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- Kiosk client
- Server API error response shape / middleware mapping (`ApiMiddleware.cs` response shape must not change — C4)
- Any copy change beyond C3 (and the settings-control label settled in BUSINESS clarify)
- Money / billing / lease code; `PackageRemoval*` must stay 59/59
- S1/S2 follow-ups

### Hard rules for later implement (must remain true in this spec)

- **R2a TDD / R2b DDD**: setting read/write and “format message for display” logic live in a domain/service (or pure helper), **testable without the HTTP host**; controllers only delegate. Red→green per behaviour; never delete/skip/loosen tests to get green.
- **MONEY**: never touch money/billing/lease code; `PackageRemoval*` stays 59/59.
- **Invented UI text = defect.** Final Persian display strings for C3 ON and the settings control are locked in § Clarifications (Q1/Q4).

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-show-code/criteria.md` sha256 `130c70f18f0f806572336ccfd6d4732362d38713987e6f3a7c6f7a6e2e7d7af2` (file missing here; text from brief block 5)

C1. New operator setting "show error code" exists in operator settings, default OFF on fresh install and on upgrade of existing data.

C2. OFF: operator panel error display is byte-identical to today's (only the single Persian message from S51-02).

C3. ON: operator panel shows the same Persian message plus the server's `code` for that error. Exact display format/label is user-visible copy -> goes to صادق via clarify (agent must not decide).

C4. Server API responses are unchanged in both states (code+message already returned); setting affects display only.

C5. Operator panel only. Kiosk client unaffected.

C6. Setting persists and is read/written through the existing operator settings mechanism (DDD/TDD), changed only by authorised operator per existing settings auth.

C7. Unknown/missing code with setting ON: shows message only, never "undefined"/empty brackets.

Out of scope: money slices, any copy change beyond C3, S1/S2 follow-ups.

- Mutants: app code only. They are locked after plan and before implement, not in this run.

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 |
| D2 | C2 |
| D3 | C3 + C7 |
| D4 | C4 + C5 |
| D5 | C6 |

---

## Evidence from main (`9fb4b8ea`) — settings mechanism, auth, display sites, migration

### Settings mechanism to reuse (C6)

There is **no** single bag named “operator settings”. Closest **existing** branch-wide operator settings store:

| Piece | Evidence |
| --- | --- |
| Entity (singleton id = 1) | `BranchCafeSettingsEntity` — `src/GameClub.Server/Data/Entities/ShiftEntities.cs:9–19` (`ShiftsEnabled`, `MultiOperatorEnabled`, `KioskFreeUseIdleMinutes`) |
| Table mapping | `AppDbContext.cs:406–410` → table `branch_cafe_settings` |
| Load | `OperatorShiftGate.LoadSettingsAsync` — `OperatorShiftGate.cs:11–15` |
| Write + **auth** | `OperatorShiftCloseService.UpdateSettingsAsync` — `OperatorShiftCloseService.cs:60–90`: **Manager or Owner only** (`62–64`); creates row if missing (`67–72`); audit `cafe.settings` |
| HTTP | `PUT /api/operator/shift/settings` — `OperatorShiftControllers.cs:19–21` (controller delegates to service) |
| Read surface for panel | `GET /api/operator/shift/state` includes settings flags — `OperatorShiftCloseService.GetLiveStateAsync` `28–46`; panel `refreshCafeSettingsUi` — `app.js:2229–2240` |
| Settings UI host | `#cafeSettings` in `index.html:193–206`; save — `app.js:2018–2025` |

**Sibling pattern** (also Manager/Owner, separate singleton): `PanelLoginIpLockSettingsEntity` + `PanelLoginIpLockSettingsService` (`RequireManager` at `PanelLoginIpLockSettingsService.cs:94–99`) + `GET/PUT .../panel-login-lock/ip-settings` (`OperatorControllers.cs:584–596`). Member settings under `/api/operator/members/settings/*` are domain-specific (debt/birthday/ladder) and are a poor fit for a panel display preference.

**Specify-time intent (pending TECHNICAL clarify Q2):** reuse **`BranchCafeSettings` + shift settings service/controller + `#cafeSettings` UI**, extending with one boolean default `false`, same Manager/Owner auth. Alternative (new singleton + endpoints mirroring panel-login-ip-lock) is TECHNICAL option B.

### Who may change the setting (existing auth)

Per the cafe-settings path above: **Manager or Owner** only (`OperatorShiftCloseService.cs:62–64`). Controllers do not re-check role; service owns the gate (DDD). Same role gate for kiosk-free-idle (`93–101`) and panel-login IP settings (`PanelLoginIpLockSettingsService.cs:94–99`).

### Server API response shape (must not change — C4)

`ApiMiddleware.WriteJsonErrorAsync` — `ApiMiddleware.cs:175–198`:

```json
{"error":"<code>","code":"<code>","message":"<text>", ...extras}
```

Setting affects **panel display only**; middleware and JSON body stay as today in both ON and OFF.

### Panel error display sites that would show the code (C2/C3/C7)

**Primary paint path (S51-02 message today):**

| Site | Lines | Behaviour today |
| --- | --- | --- |
| `showError` → `#error` | `app.js:89–92`; `index.html:60` | Sets `textContent` |
| `api()` non-OK | `app.js:121–138` | Parses `j.code` / `j.message`; `msg = j.message \|\| j.code \|\| text`; special-case `409 not_pending` overwrites msg (`129–131`); `showError(msg)`; `Error.message = msg`, `err.code = code` |

**Secondary surfaces that re-show `e.message` after `api()` throws** (inherit whatever `api()` put on `Error.message`):

| Site | Lines |
| --- | --- |
| Pending-row catch | `app.js:927` → `showError(String(e.message \|\| e) …)` |
| Close-settle preview catch | `app.js:1949` → `showError(String(e.message \|\| e))` |
| Monthly income catch | `app.js:2073` → `onError(String(e.message \|\| e))` (defaults to `showError`) |
| SS14 manager games catch | `app.js:2763` → `ss14ShowManagerError(String(e.message \|\| e))` |
| PC rates load/save catch | `app.js:3125`, `3182` → dedicated `err` / `errEl` |

**Independent fetch (does not use `api()`):**

| Site | Lines |
| --- | --- |
| Kiosk free-idle save | `app.js:2829–2844` — own `fetch` + `kioskOpFreeIdleErrorMessage(code, message)` → `#mgrFreeIdleErr` |

**Login (uses `api()` but paints `#loginError`, not `#error`):**

| Site | Lines |
| --- | --- |
| Login catch | `app.js:705–750` — `loginError.textContent = String(e.message)` |

Whether login and/or independent/secondary surfaces participate when ON is **TECHNICAL clarify Q3**. C2 OFF requires byte-identical display on every site that remains in scope.

### DB migration for default OFF on upgrade (C1)

**Yes — a migration is required** if the boolean is stored on an existing EF-mapped table (or a new table):

- Current `BranchCafeSettingsEntity` / snapshot has **no** show-error-code property (`ShiftEntities.cs:9–19`; `AppDbContextModelSnapshot.cs:52–72` — only `Id`, `KioskFreeUseIdleMinutes`, `MultiOperatorEnabled`, `ShiftsEnabled`).
- Fresh install: entity CLR default `false` + Ensure/seed row.
- Upgrade of existing data: EF migration must add the column (or new table) with **database default `false` / OFF** so existing rows become OFF without manual backfill (C1).
- At most **one** migration per PR, named after this spec ID (`AGENTS.md` / Server AGENTS).

Client-only storage would avoid a migration but **fails C6** (must use existing operator settings mechanism).

---

## Behaviour notes (non-criteria; must not weaken C1–C7)

### OFF (C2)

Panel error text for in-scope sites equals today’s string construction: the single Persian `message` from the JSON (S51-02), including today’s `not_pending` client overwrite at `app.js:129–131`. No code suffix/prefix/brackets.

### ON (C3 + C7)

Same Persian message **plus** server `code` when `code` is a non-empty string, formatted as `message + " (کد: " + code + ")"` (Q1). If `code` is missing, null, empty, or would render as `"undefined"`: show **message only** (C7) — never empty brackets or the literal `undefined`.

### Persistence / DDD (C6)

- Domain/service owns get/update + default-OFF semantics; unit-testable without HTTP host.
- Controller(s) only delegate.
- Auth unchanged from the chosen existing settings path (Manager/Owner on cafe settings unless TECHNICAL clarify selects another existing auth pattern).

### Panel control

A settings UI control appears in `#cafeSettings` with label «نمایش کد خطا» and no helper text (Q4). Visible/editable under Manager/Owner rules.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Default OFF after install or upgrade (Priority: P1)

A club upgrades or installs fresh. The show-error-code setting is OFF. Operators see only the Persian message on errors, same as today.

**Why this priority**: C1 + C2 are the safe default صادق approved.

**Independent Test**: Assert persisted default is false on empty DB and on migrated existing row; panel OFF path string equals pre-change `api()` message-only paint.

**Acceptance Scenarios**:

1. **Given** a fresh database, **When** settings are loaded, **Then** show-error-code is OFF.
2. **Given** an upgraded database that had cafe settings before this feature, **When** settings are loaded, **Then** show-error-code is OFF without manual backfill.
3. **Given** the setting is OFF, **When** an operator API error returns `{code, message}`, **Then** the panel shows only `message` (byte-identical to today’s in-scope paint).

---

### User Story 2 — Manager turns ON; panel shows code (Priority: P1)

A Manager/Owner enables the setting. Subsequent operator panel errors show the Persian message plus the server `code` in the format صادق chooses.

**Why this priority**: Core product ask (t1585s6272).

**Independent Test**: Update setting as Manager; assert persistence; with ON, display helper/panel shows message+code; missing code → message only.

**Acceptance Scenarios**:

1. **Given** Manager/Owner auth, **When** they turn the setting ON and save, **Then** the value persists and reloads as ON.
2. **Given** the setting is ON and the response has a non-empty `code`, **When** the panel paints the error, **Then** it shows the same Persian message plus that `code` in the locked C3 format.
3. **Given** the setting is ON and `code` is missing/empty, **When** the panel paints the error, **Then** it shows message only (no `undefined`, no empty brackets).

---

### User Story 3 — Unauthorised operator cannot change setting (Priority: P2)

An Operator (non-manager) cannot change the setting; API auth matches existing cafe-settings (or chosen) gate.

**Why this priority**: C6 auth.

**Independent Test**: Call update as Operator → forbidden; as Manager → success. No HTTP host required for service-level auth test.

**Acceptance Scenarios**:

1. **Given** role Operator, **When** update show-error-code is attempted, **Then** the service rejects with the same auth failure pattern as existing settings (`forbidden` / existing code).
2. **Given** role Manager or Owner, **When** update is attempted with a valid body, **Then** the setting is stored.

---

### User Story 4 — API and kiosk unchanged (Priority: P1)

Turning the setting ON or OFF does not change JSON error bodies; kiosk clients are untouched.

**Why this priority**: C4 + C5.

**Independent Test**: Compare error JSON with setting ON vs OFF (identical); no kiosk project files in diff.

**Acceptance Scenarios**:

1. **Given** either setting state, **When** an operator API throws a mapped error, **Then** the HTTP JSON still has `error`, `code`, and `message` as today.
2. **Given** this feature’s implement diff, **When** reviewed, **Then** no kiosk client sources change.

---

### Edge Cases

- Setting ON + `message` present + `code` absent/null/empty/`undefined` string from a buggy client parse → message only (C7).
- Setting OFF + code present in JSON → still message-only paint (C2).
- `409 not_pending` client overwrite (`app.js:129–131`): OFF stays as today; ON behaviour for that path → covered by TECHNICAL display-scope clarify (must not invent copy beyond C3 format).
- Network/`TypeError` / abort client strings (no server `code`) → unchanged client strings; not a C3 case.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST expose a persisted boolean operator setting “show error code”, default OFF on fresh install and on upgrade (C1).
- **FR-002**: When OFF, in-scope operator panel error display MUST be byte-identical to today’s message-only behaviour (C2).
- **FR-003**: When ON, in-scope operator panel MUST show the same Persian message plus the server `code` using the BUSINESS-locked format (C3); missing/empty code → message only (C7).
- **FR-004**: Server error JSON MUST be unchanged by the setting (C4).
- **FR-005**: Kiosk client MUST be unaffected (C5).
- **FR-006**: Read/write MUST go through the existing operator settings mechanism with existing authorised-role checks; domain/service testable without HTTP host; controllers delegate only (C6 + hard rules).
- **FR-007**: Operator panel MUST provide a UI control to view/change the setting under the same visibility/auth rules as the chosen settings surface.
- **FR-008**: C3 ON format is «<message> (کد: <code>)» (Q1); settings-control label is «نمایش کد خطا» with no helper text (Q4).
- **FR-009**: Persistence is `BranchCafeSettings` via GET `shift/state` + PUT `shift/settings` (Q2 A); paint site is central `api()` only (Q3 A).

### Key Entities

- **BranchCafeSettings** (candidate): branch-wide singleton; would gain one boolean default false if TECHNICAL Q2-A.
- **Show-error-code setting** (logical): boolean preference; OFF default; authorised Manager/Owner write on the cafe-settings path.
- **Operator error display string**: derived from `{message, code?, settingOn}` by a testable helper; never invents Persian copy beyond the locked C3 pattern.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Fresh DB and migrated existing DB both load show-error-code = OFF without manual SQL.
- **SC-002**: With setting OFF, golden string(s) for in-scope panel paint match today’s message-only output for the same JSON body.
- **SC-003**: With setting ON and a known `code`, panel string matches the locked C3 format exactly (Persian message + code).
- **SC-004**: With setting ON and missing code, panel string equals message only (no `undefined`, no `()` / `[]` empties).
- **SC-005**: Error HTTP bodies byte-compare equal for ON vs OFF; no kiosk files in the implement diff.
- **SC-006**: Domain/service unit tests cover default, auth gate, and display helper without starting the HTTP host.

---

## FOLLOW-UPS (anything beyond LOCK-1)

- Money-slice Persian codes still deferred from S51-02 (`payment_invalid`, `wallet_requires_member`, `invalid_amount`, `prepaid_exists`, `below_minimum`, `invalid_minutes`) — out of this slice.
- Context-specific `forbidden` variants (Extras.scope) — out.
- Any copy change beyond C3 / settings-control label settled here.
- S1/S2 follow-ups — out.
- Whether to surface the code on **login** errors specifically as a product preference beyond TECHNICAL Q3 (if Q3 excludes login, a later product ask could reopen).
- Mutants: lock after plan, before implement (not this run).

---

## Clarifications

### TECHNICAL (بن)

- Q2 (TECHNICAL), answered by بن (agent message, 2026-12-16 23:35 Tehran): "Q2 = A (bool default false on BranchCafeSettings, exposed on GET shift/state and PUT shift/settings, checkbox in #cafeSettings, one migration, existing settings auth)."
- Q3 (TECHNICAL), answered by بن (agent message, 2026-12-16 23:35 Tehran): "Q3 = A (only the central api() helper; free-idle fetch unchanged; kiosk excluded)."

### BUSINESS (صادق)

- Q1 (BUSINESS), صادق via بن, 2026-12-16 23:36 Tehran: format when ON = «<message> (کد: <code>)». Approved example: «این ایستگاه الان نمی‌تواند جلسه بگیرد. (کد: station_busy)». C7 still holds: with no code (missing or empty), show the message only.
- Q4 (BUSINESS), صادق via بن, 2026-12-16 23:36 Tehran: control label = «نمایش کد خطا», with no helper text.

---

## Assumptions (specify-time; clarify locked)

1. Reuse target for C6 is **`BranchCafeSettings` / shift settings** (Manager/Owner) — **locked Q2 A**.
2. Formatting for ON happens in the **operator panel** central `api()` helper only — **locked Q3 A**; **not** in `ApiMiddleware` (C4).
3. Flag is loaded via `GET /api/operator/shift/state` and written via `PUT /api/operator/shift/settings`.
4. `PackageRemoval*` remains 59/59; no money-service edits.
5. Criteria LOCK-1 text in this file matches brief block 5 even though `/workspace/briefs/s51-show-code/criteria.md` was missing on disk at specify time.
