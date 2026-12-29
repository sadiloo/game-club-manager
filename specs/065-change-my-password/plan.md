# Implementation Plan: 065-change-my-password

**Branch**: `cursor/panel-change-my-password` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Stage 2 only this push.** Stage 3 after explicit `APPROVED: implement specs/065-change-my-password`. **NO PR**.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

---

## Summary

1. **`OperatorChangePasswordService`** (new, `src/GameClub.Server/Operator/`): `ChangeOwnPinAsync(currentPin, newPin, remoteIp, ct)` — rate limit → verify current hash → validate new → transaction: update hash, bump session epoch, audit, re-issue cookie. Thin `OperatorAuthController` action.
2. **Session eviction**: Add `OperatorUserEntity.AuthEpoch` (uint, default 0) + include epoch in HMAC payload (`userId.exp.epoch.jti.sig` **or** embed epoch in existing payload with migration note). Middleware rejects tokens where `ticket.Epoch < user.AuthEpoch`. On success increment epoch and **refresh** current session cookie to new epoch (keeps current `jti` or mints new — prefer new token with same session continuity). **Justification**: binding spec AC-14 + spec §۵ require other sessions dead **after server restart**; jti-only memory store is insufficient.
3. **One migration**: `065ChangeMyPassword` adding `AuthEpoch` to `operator_users` only.
4. **Self-PATCH guard**: `ChangePinAsync` start: if `targetUserId == context.UserId` → `403` `self_pin_change_forbidden` (English message in thrown `ApiException` message per operator API convention; UI for manager path unchanged).
5. **Desktop UI**: Self-contained **`renderNavSidebarUserCard(role)`** (or `navSidebarUserCard.js` pattern) building `#navSidebarUser` per binding specs §۱ / nav-shell §۳.۴.۱ — **216×48**, theme row + 8px gap above card in `#navSidebarFooter`. **065 does not** restyle `#appHeader`, `#navMenu`, `.nav-item`, or sidebar width.
6. **Mobile UI**: Export **`canShowChangeMyPasswordEntry(role)`** (Manager/Owner only) and **`openChangeMyPasswordDialog()`** (opens `cpForm`). **Do not** implement «بیشتر» sheet (arrives **PR-R5**, `specs/061`). **Known gap**: `<1024px` has no mobile entry until R5.
7. **KIOSKPW out of scope**: «ساختن رمز» is kiosk local-menu password (`KIOSKPW_COPY`, `#kioskPasswordsSection`) — **no** edits in 065; see `spec.md` finding for follow-up issue.

---

## Pipeline (develop, Ben 04:37)

```
064 (nav overlap fix: #navSidebar header + #navMenu only)
  → 065 (this: user card module + change-password API/form; touch footer hosting only)
    → PR-R5 / specs/061 (BottomNav + «بیشتر» sheet; wire #changeMyPasswordMobileBtn row)
      → Nav-shell rebuild (reuses 065 card render function)
```

| Owner | Must not edit in 065 |
| --- | --- |
| **064** | `#navSidebar` brand/header, `#navMenu` layout/scroll/ResizeObserver fixes |
| **PR-R5** | `navOpenMoreSheet`, cpPick «بیشتر» container, bottom-nav tabs |

---

## Sidebar user card (065 builds)

| Rule | Detail |
| --- | --- |
| Scope | Markup + CSS scoped under `#navSidebarFooter` / `#navSidebarUser` selectors only |
| Geometry | Binding spec table: Manager row text ← `#changeMyPasswordBtn` 44×44 key SVG ← `#logoutBtn` 56×44; Operator: text ← logout only (no gap placeholder) |
| Copy | Only strings from binding specs (e.g. `aria-label="تغییر رمز من"`, `aria-label="حساب کاربری"`, «خروج», role «مدیر»/«اپراتور») |
| Key button | `#changeMyPasswordBtn`, `aria-label="تغییر رمز من"`, hover/focus tooltip per spec |
| Logout | Move/adapt existing `logoutUser` onto card inner span layout per spec; one-click behaviour unchanged |
| Self-contained | Single render/update function exported for nav-shell reuse: `window.renderNavSidebarUserCard` / `navSidebarUserCardRefresh` |

**Footnote**: Footer today is `#navSidebarFooter` with full-width «تم» + `#logoutBtn` (`index.html:608–611`). 065 replaces footer innards with theme toggle (216×44 labels «تم تیره»/«تم روشن» per spec) + card — without changing sidebar items above.

---

## PATCH pin today (`8817b74f`)

| Caller | Route | Result |
| --- | --- | --- |
| Operator | `PATCH /api/operator/users/{id}/pin` | **403** `forbidden` (`RequireManager` `:174–179`) |
| Manager | PATCH **other** user | **204**, no current PIN, audit `operator.user_pin` |
| Manager | PATCH **self** | **204** today — **bug**; Stage 3 **403** |

---

## `POST /api/operator/auth/change-password`

| Step | Behaviour |
| --- | --- |
| Auth | `OperatorContext` from session; role ∈ {Manager, Owner} else **403** |
| CSRF | Reject cross-site: validate `Origin` / `Sec-Fetch-Site` (same pattern as Stage 3 adds for state-changing operator auth — no existing helper on `8817b74f`) |
| Lock | `LoginAttemptTracker` username key = session user's `Username`; same thresholds as login (`LoginAttemptTracker.cs`) |
| Verify current | `PasswordHasher.VerifyHashedPassword`; on fail register failure → **400** `current_pin_invalid` with `field: "currentPin"` |
| Validate new | `OperatorPinPolicy.Normalize` + granular codes: `pin_too_short`, `pin_too_long`, `pin_invalid_chars`, `pin_weak`, `pin_same_as_current` |
| Persist | `FOR UPDATE` on user row; compare hash again for **409** `password_change_conflict`; save |
| Audit | e.g. `operator.change_password` `{ userId, username }` — **no** PIN values |
| Response | **204** + optional `Set-Cookie` refresh |

Wrong current PIN: **never 401**.

---

## DDD layering

```
OperatorAuthController.ChangePassword(body)  // thin
  → OperatorChangePasswordService.ChangeOwnPinAsync(...)
       → LoginAttemptTracker, OperatorPinPolicy, OperatorAuthService.HashPin
       → AppDbContext, AuditService, IClock, OperatorSessionRevocationStore (optional jti blacklist for same-epoch tabs)
```

`OperatorUserAdminService.ChangePinAsync`: add self-id guard only.

---

## UI (`cp-layer.js` deltas)

Per binding spec §۷.8 — feature flag / `formKind: "changeMyPassword"`:

1. `current-password` autocomplete for current field.
2. No `trim()` on password values; blur validation.
3. `aria-describedby` keeps help + error ids.
4. Eye buttons: Enter does not submit.
5. Unsaved-close + `onPopState` on all close paths.
6. `suppressError: true` on submit fetch.
7. Clear input values on every close.

**Dialog opener**: `openChangeMyPasswordDialog()` — used by `#changeMyPasswordBtn` click and (later) PR-R5 mobile row.

Focus return: desktop `#changeMyPasswordBtn`; after R5 mobile `#changeMyPasswordMobileBtn` or «بیشتر» trigger per binding spec.

---

## PR-R5 dependency (mobile «بیشتر» row)

065 delivers:

```javascript
// app.js exports (names fixed for R5)
function canShowChangeMyPasswordEntry(role) { return navIsManagerRole(role); }
async function openChangeMyPasswordDialog() { /* cpForm per binding §۲ */ }
```

**PR-R5** (`specs/061`) will:

- Insert `button#changeMyPasswordMobileBtn` before theme row when `canShowChangeMyPasswordEntry(role)`
- Call `openChangeMyPasswordDialog()`; close sheet first

**Test stub list (065 docs only; implement in R5)**:

| Stub ID | Assertion (when R5 lands) |
| --- | --- |
| R5-T-1 | Manager `<1024`: `#changeMyPasswordMobileBtn` visible text «تغییر رمز من» before theme row |
| R5-T-2 | Operator: `#changeMyPasswordMobileBtn` **null** |
| R5-T-3 | Tap row closes «بیشتر» then opens dialog |

Until R5: jsdom at 390px width asserts **no** `#changeMyPasswordMobileBtn` and **no** `getByRole('button', { name: 'تغییر رمز من' })` on mobile viewport (expected gap).

---

## OpenAPI

Add `POST /api/operator/auth/change-password` with `OperatorSession` security, 204, error schemas with optional `field`, 429 extras. Update drift: **145** live, **142** documented.

---

## TDD plan (RED first)

### API — `ChangeMyPasswordApiTests.cs`

| ID | Test |
| --- | --- |
| T-API-1 | Manager 204; login with new PIN works |
| T-API-2 | Wrong current → 400 `current_pin_invalid`, session still valid |
| T-API-3 | Operator → 403 |
| T-API-4 | No cookie → 401 |
| T-API-5 | Weak / invalid new → 400 + `field: newPin` |
| T-API-6 | Persian digit current PIN verifies after normalize |
| T-API-7 | Second browser session → 401 after change; first stays 200 |
| T-API-8 | Lock after repeated wrong current → 429 `password_change_locked` shares login tracker |
| T-API-9 | Manager PATCH self → 403; PATCH other → 204 |
| T-API-10 | Extra JSON `userId` ignored |

### UI — jsdom / Playwright

| ID | Test |
| --- | --- |
| T-UI-1 | Manager ≥1024: `#navSidebarUser` present; `#changeMyPasswordBtn` `aria-label` «تغییر رمز من» |
| T-UI-2 | Operator ≥1024: `#navSidebarUser` present; `document.getElementById('changeMyPasswordBtn') === null` |
| T-UI-3 | Operator: no `getByRole('button', { name: 'تغییر رمز من' })` |
| T-UI-4 | Mutant: render key button for Operator → T-UI-2 / T-UI-3 fail |
| T-UI-5 | Form toast + wrong-current field behaviour (binding spec) |
| T-UI-6 | Mobile 390px before R5: no mobile entry (known gap) |
| T-UI-7 | Card renders for Manager only with key control; Operator card has logout only |

Desktop tests may use viewport ≥1024. Do not assert `#navMenu` or header styles changed.

---

## Mutants (application code — behavioural killers)

| ID | Intent | Killer |
| --- | --- | --- |
| M-01 | Omit Manager role check on POST | T-API-3 |
| M-02 | Wrong current → 401 | T-API-2 |
| M-03 | Skip other-session revoke | T-API-7 |
| M-04 | Allow self PATCH | T-API-9 |
| M-05 | Operator `#changeMyPasswordBtn` or mobile row in DOM | T-UI-2 / T-UI-3 |
| M-10 | Card shows key button for Operator | T-UI-4 |
| M-08 | Rate limit not wired | T-API-8 |
| M-09 | Remove `AuthEpoch` check | T-API-7 after restart test |

---

## Stage 3 file fence

**Allow**:
`OperatorChangePasswordService.cs`, `OperatorAuthService.cs`, `OperatorUserAdminService.cs`, `OperatorControllers.cs`, `OperatorMiddleware.cs`, `ApiMiddleware.cs` (CSRF helper only if needed), `Entities.cs`, `Data/Migrations/*065*`, `openapi.json`, `wwwroot/operator/{index.html,app.js,cp-layer.js}`, change-password + card tests only, `specs/065-*/**` (if updated).

**Forbid**: `KioskCredentialService.cs`, `KIOSKPW_COPY` / `kioskpw*` edits, `#navMenu` / `#navSidebar` header (064), «بیشتر» sheet (061), `DomainServices.cs` session stop paths, `PackageRemoval*`, invented Persian.

---

## Complexity

`AuthEpoch` + token format extension is the smallest durable multi-session story compatible with AC-14. Alternatives (DB jti table) rejected as wider scope.
