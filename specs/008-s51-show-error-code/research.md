# Research — S51 show-error-code setting

## Current behaviour (`main` / base `9fb4b8ea` → branch tip `3c83122`+)

- Operator API errors already return `{error, code, message}` with Persian `message` (S51-02 / `ApiMiddleware.WriteJsonErrorAsync` at `ApiMiddleware.cs:175–198`).
- Panel central helper `api()` (`app.js:108–142`) parses `j.code` / `j.message`, paints **message only** via `showError` (`app.js:89–92` → `#error`), and attaches `err.code` without displaying it.
- Branch-wide cafe settings live on singleton `BranchCafeSettingsEntity` (`ShiftEntities.cs:9–19`): `ShiftsEnabled`, `MultiOperatorEnabled`, `KioskFreeUseIdleMinutes`. No show-error-code column today (`AppDbContextModelSnapshot.cs:52–72`).
- Write path: `OperatorShiftCloseService.UpdateSettingsAsync` — Manager/Owner only (`62–64`); HTTP `PUT /api/operator/shift/settings` (`OperatorShiftControllers.cs:19–21`).
- Read path for panel: `GET /api/operator/shift/state` includes settings flags (`GetLiveStateAsync` `28–46`); UI `#cafeSettings` (`index.html:193–206`, `refreshCafeSettingsUi` `app.js:2229–2240`).
- Independent free-idle `fetch` (`app.js:2829–2844`) formats errors via `kioskOpFreeIdleErrorMessage` — **out of format scope** (Q3 A).

## Clarify decisions (locked)

| Topic | Decision |
| --- | --- |
| Store / API / UI / auth (Q2 A) | Bool default false on `BranchCafeSettings`; GET state + PUT settings; `#cafeSettings` checkbox; one migration; existing Manager/Owner auth |
| Paint sites (Q3 A) | Central `api()` only; free-idle unchanged; kiosk client excluded |
| ON format (Q1) | `message + " (کد: " + code + ")"`; approved example byte-exact; C7 no-code → message only |
| Label (Q4) | `نمایش کد خطا`; no helper text |

## Why not alternatives

| Rejected | Why |
| --- | --- |
| New singleton entity (Q2 B) | Extra types/endpoints; Q2 A reuses cafe settings |
| Format in `ApiMiddleware` | Would change operator-visible coupling to setting server-side and risks C4; display-only setting |
| Client localStorage | Fails C6 persistence through operator settings mechanism |
| Format all secondary surfaces (Q3 B) | Wider than locked Q3 A |

## TDD / DDD placement

- **Domain/service:** persist/read `ShowErrorCode` with default OFF + Manager/Owner gate (extend `OperatorShiftCloseService` / optional focused helper). Unit-testable without HTTP host.
- **Controller:** `OperatorShiftController` only widens `SettingsRequest` and delegates.
- **Panel:** `formatOperatorErrorDisplay` + `api()`; checkbox uses `SHOW_CODE_LABEL`.
- **Middleware / money / kiosk:** untouched.

## Existing test anchors

- `ShiftCafeSettingsForbiddenTests` — Operator PUT settings → 403 `forbidden` (extend pattern for show-error-code field).
- `S51_02_OperatorErrorsJsTests` + `NodeScriptRunner` — jsdom behavioural panel tests (reuse for BT-C2 / BT-C3 / BT-C7).

## Out of scope confirmation

No money/billing/lease edits; `PackageRemoval*` 59/59; no kiosk client; no `ApiMiddleware` shape change; free-idle fetch not reformatted.
