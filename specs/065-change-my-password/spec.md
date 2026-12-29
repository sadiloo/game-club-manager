# Feature Specification: Manager change own panel PIN («تغییر رمز من»)

**Feature Branch**: `cursor/panel-change-my-password`
**SpecKit dir**: `specs/065-change-my-password`
**Created**: 2026-12-29
**Status**: Stage 1 — **PLAN ONLY** (`spec` / `clarify` / `plan` / `tasks`). **STOP before implement**. **NO PR**. **NO** `src/` or `tests/` changes this push.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, v0.1.1).

**Binding UI spec** (change-password form, entry placement, validation):
`/cursor/stores/bot/briefs/change-my-password/CHANGE-MY-PASSWORD-SPEC.md`
sha256 `630c776e5a2422067560d71d90aa4bc7e1b7dcf9585b0c2d24efc0e5e5c97bd0`

**Binding nav / sidebar user card** (geometry shared with change-password §۱):
`/cursor/stores/bot/briefs/nav-shell/00-navigation-shell.md`
sha256 `e5db8a64f3595b1920600152e552e8e309f8a5bb3086a172e11ab5d9ced58901`

**Plan brief**: `/cursor/stores/bot/briefs/change-my-password/plan-brief.md`
sha256 `1a2d9781e1957a7e04521026c272f86c941d2ce7f0b934bdf72b6628d0491544`.

**Classification (Stage 3)**: Operator session security + Manager self-PIN change UI. TDD RED→GREEN. DDD (domain services, thin controllers). **One** EF migration **only if** durable revocation of other sessions requires it (see `plan.md`). `PackageRemoval*` untouched.

---

## Clarifications

### Owner decision (صادق, 2026-12-29 04:34) — LOCKED

> «کاربر نباید بتونه رمزش رو عوض کنه مدیر رمز خودش و رمز کاربر رو میتونه تغییر بده»

**Consequences (locked)**:

| Topic | Rule |
| --- | --- |
| Self-change | **Manager / Owner only**. Panel **Operators** must **not** change their own panel PIN via this feature. |
| `POST /api/operator/auth/change-password` | **403** `forbidden` for Operator role. **401** without session. |
| UI entry «تغییر رمز من» | **Manager/Owner only**. Desktop: key button in sidebar user card. Mobile row: **PR-R5** wires sheet (see **Pipeline**). Operator: **no DOM node** (not `hidden`). |
| Manager changing **own** PIN | Must supply **current** PIN; wrong current → **400** `current_pin_invalid` (never **401** for wrong PIN). Other sessions revoked; **current** session kept. |
| Manager changing **another** user's PIN | Unchanged: `PATCH /api/operator/users/{id}/pin` (no current PIN). |
| Manager **self** via PATCH | On base `8817b74f`, Manager **can** PATCH **own** `{id}` without current PIN (`OperatorUserAdminService.ChangePinAsync` `:115–139`, no `context.UserId` guard). Stage 3 **must reject** self PATCH so the new endpoint is the **only** self path. |

### Q1 — Entry placement (Ben → develop, 2026-12-29 04:37, relaying updated `@Ui/Ux` specs) — LOCKED

| Surface | Placement |
| --- | --- |
| **Desktop** (≥1024px) | **44×44** key-icon `button#changeMyPasswordBtn` inside `#navSidebarUser` user card (**216×48**), **Manager only**, accessible name «تغییر رمز من» (`aria-label`). Full geometry/copy per binding specs §۱ / nav-shell §۳.۴.۱. |
| **Mobile** (<1024px) | Row in «بیشتر» sheet **before** theme row, **Manager only**, `button#changeMyPasswordMobileBtn`, visible label «تغییر رمز من». **065 does not ship the sheet** — wiring in **PR-R5** (`specs/061`, see `plan.md`). |
| **Operator** | Neither control exists in DOM; `POST /api/operator/auth/change-password` → **403**. |

**0 open clarify questions** (`clarify-questions.md`).

### Pipeline & file overlap (develop, Ben 04:37)

| Phase | Feature | Notes |
| --- | --- | --- |
| 1 | **064** (overlap fix) | Owns `#navSidebar` header + `#navMenu` layout — **065 does not touch**. |
| 2 | **065** (this) | Builds **self-contained** `#navSidebarUser` card module + change-password API/form; **restyles nothing else** in sidebar. |
| 3 | **PR-R5** / `specs/061` | «بیشتر» sheet; calls `openChangeMyPasswordDialog` + `canShowChangeMyPasswordEntry`. |
| 4 | Nav-shell rebuild | Reuses 065 card module. |

**Known temporary gap**: On mobile widths **before PR-R5**, no «بیشتر» row — desktop card N/A below 1024px; mobile entry **absent** until R5.

---

## Scope fence

### Stage 1 (this push) — ONLY

- `specs/065-change-my-password/**`

### Stage 3 allow-list (summary — full list in `plan.md`)

- New `OperatorChangePasswordService` (or equivalent) + `POST /api/operator/auth/change-password`
- `OperatorAuthService` / session ticket + optional `AuthEpoch` migration
- `OperatorUserAdminService.ChangePinAsync` self-PATCH guard
- `OperatorAuthController`, middleware exemptions, `openapi.json`
- `wwwroot/operator/index.html`, `app.js`, `cp-layer.js` (Manager-only entry + bound form)
- Tests: `ChangeMyPasswordApiTests.cs`, jsdom/Playwright per `tasks.md`

### Forbidden

- `PackageRemoval*`, **Kiosk password format changes** (`KioskCredentialService`, `KIOSKPW_COPY`, `kioskpwValidateNew`) — separate follow-up issue
- Guard, Shell, installer
- Invented Persian UI copy
- Operator-facing «تغییر رمز من» flow or copy

---

## Finding: «ساختن رمز» on «کاربران و امنیت» (NOT operator self-PIN)

| Question | Answer (base `8817b74f`) |
| --- | --- |
| **What is it?** | **Kiosk** manager/operator **local menu passwords**, not the panel operator login PIN. Section title «رمزهای کیوسک» (`KIOSKPW_COPY.title`, `app.js:6108–6142`). Button «ساختن رمز» is `KIOSKPW_COPY.btnCreate` when credential unset (`app.js:6121`, `6463`). |
| **DOM** | Injected `#kioskPasswordsSection` (`app.js:6314–6357`, `6306–6358`). Mounted into `#managerPanel` via `kioskpwInsertSection` (`6291–6303`). **Above** `#usersAdminSection` because `usersInsertSection` inserts after kiosk (`7129–7136`). Not in `index.html` static markup. |
| **Endpoint** | `GET /api/operator/kiosk-credentials` (`KioskInstallerControllers.cs:75–96`). `PUT /api/operator/kiosk-credentials/{role}` with `{ newPassword }` (`:100–115`). `app.js:6186–6189`, `6886–6890`. |
| **Roles** | **Manager / Owner only**. Operator → **403** (`KioskCredentialsController.cs:78–81`, `103–106`; `kioskpwIsMgrRole` `app.js:6144–6146`). |
| **Server validation** | `KioskCredentialService.ValidatePasswordFormat` (`KioskCredentialService.cs:100–116`): `length < 6` → **400** `invalid_password` «رمز باید دست‌کم ۶ نویسه باشد.»; non-ASCII letter/digit → «رمز فقط حرف لاتین و رقم می‌پذیرد.» **No** `OperatorPinPolicy`, **no** 32-char max, **no** Persian/Arabic digit normalization. |
| **Client validation** | `kioskpwValidateNew` (`app.js:6361–6366`): `length < 6`, charset `^[A-Za-z0-9]+$`. Helper `KIOSKPW_COPY.fieldHint` (`6119`) «دست‌کم ۶ نویسه؛ فقط حرف لاتین و رقم.» |
| **Kiosk client/server** | **Consistent with each other**: helper `KIOSKPW_COPY.fieldHint` (`app.js:6119`) and `kioskpwValidateNew` (`:6361–6363`) both require **min 6**; server `ValidatePasswordFormat` (`KioskCredentialService.cs:100–104`) rejects `length < 6` with matching Persian «رمز باید دست‌کم ۶ نویسه باشد.» |
| **Vs panel login PIN** | Different surface: `#loginPinHelper` (`index.html:597`) and `OperatorPinPolicy` (`OperatorPinPolicy.cs:4–86`) are **4–32** for **panel** login/manager user PIN — **not** kiosk menu passwords. |
| **065 scope** | **Out of scope.** No kiosk format or validation edits in 065. |
| **Follow-up** | If product wants kiosk copy/rules aligned with panel PIN policy, file a **separate issue** (not 065); cite this finding and `specs/016-s51-17-panel-kiosk-passwords/`. |

---

## Goal

1. **Manager-only** «تغییر رمز من»: change **own** panel PIN with current PIN, rate-limited like login, revoke **other** sessions, keep current session.
2. Close **self-PATCH** hole for Manager own PIN.
3. Build desktop **`#navSidebarUser`** card (binding specs) and change-password API/form; export dialog hooks for **PR-R5** mobile row.

---

## Preflight (read-only on `8817b74f`)

| Area | File:line |
| --- | --- |
| No change-password route | `OperatorAuthController` only `login` / `logout` (`OperatorControllers.cs:14–45`) |
| PATCH pin | `OperatorWave2Controllers.cs:153–157` → `ChangePinAsync` |
| PATCH authz | `RequireManager()` → Operator **403** (`OperatorUserAdminService.cs:174–179`); tests `VariantCWave2MutantKillersTests.cs:215` |
| Manager self-PATCH allowed | `ChangePinAsync` no `targetUserId == context.UserId` check (`:115–139`) |
| PIN policy | `OperatorPinPolicy.Normalize` / `TryValidateNormalized` (`OperatorPinPolicy.cs:17–85`) |
| Hash PIN | `OperatorAuthService.HashPin` (`OperatorAuthService.cs:233`) |
| Login rate limit | `LoginAttemptTracker` in `LoginAsync` (`OperatorAuthService.cs:43–116`) |
| Session token | 4-part `{userId}.{exp}.{jti}.{sig}` (`OperatorAuthService.cs:256–310`) |
| Revocation store | In-memory `jti` only (`OperatorSessionRevocationStore.cs:5–29`) |
| Wrong login → 401 | `ThrowInvalidLogin` (`OperatorAuthService.cs:214–216`) — change-password **must not** use 401 for wrong **current** PIN |
| UI 401 logout | `api()` (`app.js:445–449`) |
| Audit manager pin | `operator.user_pin` (`OperatorUserAdminService.cs:137`) |
| OpenAPI counts | Live **144**, documented **141** + 3 tombstones (`OpenApiOperatorRoutesDriftTests.cs:91–121`) |
| Nav security page | `navIsManagerRole` gates settings/security (`app.js:9635`) |

---

## Conflicts (resolved)

| Topic | Resolution |
| --- | --- |
| Manager vs Operator entry | Owner 04:34 + binding specs — Manager only |
| Placement | Q1 locked Ben 04:37 — user card + PR-R5 mobile row |
| Kiosk «ساختن رمز» | **Not 065** — KIOSKPW credential; finding only |

---

## Functional requirements (change-password)

- **FR-001**: `POST /api/operator/auth/change-password` JSON `{ currentPin, newPin }`. User from session only. Manager/Owner **only**; Operator → **403**.
- **FR-002**: Success **204** `Cache-Control: no-store`. Wrong current → **400** `current_pin_invalid` + `field: currentPin` (extras pattern `FirstRunSetupService.FieldError` `:191–199`).
- **FR-003**: New PIN: `OperatorPinPolicy.Normalize` + validate; codes `pin_*` per binding UI spec §۳; map to locked Persian client strings.
- **FR-004**: Rate limit: wrong current PIN uses `LoginAttemptTracker` same as login (**بن** to develop per binding spec). **429** `password_change_locked` + `retryAfterSeconds`.
- **FR-005**: On success: update hash, audit (no secrets), revoke **other** sessions, **re-issue** current cookie if epoch/token extended; concurrent change → **409** `password_change_conflict`.
- **FR-006**: Reject Manager `PATCH .../pin` when `targetUserId == context.UserId` (**403** recommended — see `plan.md`).
- **FR-007**: OpenAPI documents new route; drift counts **144→145** live, **141→142** documented.
- **FR-008**: UI: binding spec §۲–§۷ for **Manager**. Desktop card per §۱; mobile row **deferred** to PR-R5. Export `openChangeMyPasswordDialog()` + `canShowChangeMyPasswordEntry(role)`.
- **FR-009**: **065 builds** `#navSidebarUser` only (theme row in footer unchanged except hosting card below it per spec); **no** edits to sidebar header, `#navMenu`, active states, or 240px shell beyond card+footer hosting.

## User scenarios (abbreviated)

### US1 — Manager changes own PIN (P1)

Manager logged in, opens «تغییر رمز من», submits current + new + confirm; **204**; toast per binding spec; other session cookie invalid; current works.

### US2 — Operator forbidden (P1)

Operator never sees entry; `POST` change-password → **403**.

### US3 — Wrong current PIN (P1)

**400** `current_pin_invalid`; panel stays logged in; only current field cleared.

### US4 — Self PATCH closed (P1)

Manager `PATCH` own pin → **403**; PATCH other user still **204**.

## Acceptance criteria

- **AC-01**: Desktop Manager: `#changeMyPasswordBtn` `aria-label="تغییر رمز من"` in card; Operator: no `#changeMyPasswordBtn`, no placeholder. Mobile Manager row: AC-03 via PR-R5 stub until R5 lands.
- **AC-02**–**AC-18**: Binding UI spec §۷ where applicable to **Manager** form/API (Operator AC for absent DOM per binding AC-17/18).

---

## Out of scope

- Operator self-service PIN change
- Merging kiosk UI into «تغییر رمز من» dialog
- **Any** change to kiosk local-menu password rules, copy, or `KIOSKPW_*` validation
- Full nav-shell rebuild (065 delivers card module only); mobile «بیشتر» row in **PR-R5**
