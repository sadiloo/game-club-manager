# Feature Specification: Manager change own panel PIN («تغییر رمز من»)

**Feature Branch**: `cursor/panel-change-my-password`
**SpecKit dir**: `specs/065-change-my-password`
**Created**: 2026-12-29
**Status**: Stage 1 — **PLAN ONLY** (**r6**; fixes REPORT-r5 blockers). **STOP before implement**. **NO PR**. **NO** `src/` or `tests/` changes this push.

**Base commit**: `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (`main`, v0.1.1).

**Plan review**: REPORT-r5 `88644b1b42e099df6450e42a8dd1da684d8dc9369ff2cef8a68a475dfb1a0d74` → **PLAN r6**. Prior rounds: r4 (REPORT-r3), r5 (REPORT-r4); 064 overlap REPORT-r2.

**Binding UI spec** (change-password form, entry placement, validation):
`/cursor/stores/bot/briefs/change-my-password/CHANGE-MY-PASSWORD-SPEC.md`
sha256 `630c776e5a2422067560d71d90aa4bc7e1b7dcf9585b0c2d24efc0e5e5c97bd0`

**Binding nav / sidebar user card** (geometry shared with change-password §۱; §۳.۴.۱ unchanged at repin):
`/cursor/stores/bot/briefs/nav-shell/00-navigation-shell.md`
sha256 `277d972e6eea80ba761ce741aa8435e3ece0e282e1282e1b20bad01344ffae0e`

**Plan brief**: `/cursor/stores/bot/briefs/change-my-password/plan-brief.md`
sha256 `1a2d9781e1957a7e04521026c272f86c941d2ce7f0b934bdf72b6628d0491544`.

**Classification (Stage 3)**: Operator session security + Manager self-PIN change UI. TDD RED→GREEN. DDD. **One** migration: `operator_users.AuthEpoch` **`int NOT NULL DEFAULT 0`**; Down drops column (see `plan.md` **BL-R4-2**). Migration queue: rebase on develop vs **ps5-online** / **R3**. `PackageRemoval*` untouched.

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

### Pipeline & file overlap (develop, Ben 04:37; **r4** BL-3)

| Phase | Feature | Notes |
| --- | --- | --- |
| 1 | **064** (overlap fix, **r3**) | Owns desktop **≥1024px** `#app` grid / `#navMenu` overlap + **footer-band reservation from the footer's measured height** (not today's hard-coded band) — **065 does not touch** grid, `#appHeader`, or `#navMenu` layout CSS. |
| 2 | **065** (this) | **`#navSidebarFooter` innards only** (taller fixed footer: theme + card) — must **re-assert** 064+065 geometry after **064 r3** lands (see `plan.md` BL-3). |
| 3 | **PR-R5** / `specs/061` | «بیشتر» sheet; calls `openChangeMyPasswordDialog` + `canShowChangeMyPasswordEntry`. |
| 4 | Nav-shell rebuild | Reuses 065 card module. |

**Order 064 → 065 holds only if** **064 r3** closes overlap scroll (REPORT-r2 **BL-R2-1**) with a **dynamic** footer-band row, and 065 ships BL-3 tests: footer bottom 48±1, card 216×48±1, **last nav items** at **1280×960 / 1280×720 / 1024×768** plus **forced menu overflow**, **064 scroll regression** (main scroll ≥800 px, sidebar chrome fixed), **≤1023** footer hidden / header visible / card not `aria-hidden`, and **re-baselines** 064 **T106**.

**Known temporary gap (F-13)**: On mobile widths **before PR-R5**, no «بیشتر» row — desktop card N/A below 1024px; mobile entry **absent** until R5. Self-PATCH API path closed for Manager/Owner (BQ-1 in REPORT-r3).

---

## Scope fence

### Stage 1 (this push) — ONLY

- `specs/065-change-my-password/**`

### Stage 3 allow-list (summary — full list in `plan.md`)

- New `OperatorChangePasswordService` + `POST /api/operator/auth/change-password`
- `OperatorAuthService` session ticket (**5-part** + legacy **4-part** as epoch 0)
- `AuthEpoch` migration (`int NOT NULL DEFAULT 0`, Down drops column) + snapshot + Designer; **T-MIG-065** (Down verified via `information_schema` + migration history; optional re-Up then login)
- `OperatorUserAdminService.ChangePinAsync` self-PATCH guard
- `OperatorAuthController`, middleware, `openapi.json`
- `wwwroot/operator/index.html`, `app.js`, `cp-layer.js`
- Tests per `tasks.md` / `plan.md`

### Forbidden

- `PackageRemoval*`, **Kiosk password format changes** — separate follow-up
- Guard, Shell, installer
- Invented Persian UI copy
- Operator-facing «تغییر رمز من» flow or copy

---

## Finding: «ساختن رمز» (NOT operator self-PIN)

Kiosk local-menu passwords (`KIOSKPW_*`, min 6) — **out of scope** for 065. See prior r3 text in git history; no kiosk edits.

---

## Goal

1. **Manager-only** «تغییر رمز من»: change **own** panel PIN with current PIN, rate-limited **shared with login**, revoke **other** sessions **across restart**, keep current session.
2. Close **self-PATCH** hole for Manager/Owner own PIN.
3. Build desktop **`#navSidebarUser`** card and change-password API/form; export dialog hooks for **PR-R5**.

---

## Session token (locked — BL-4)

| Rule | Detail |
| --- | --- |
| New format | **5 parts**: `{userId:N}.{exp}.{epoch}.{jti:N}.{sig}`; HMAC over the first four segments |
| Legacy | **4-part** cookies (`userId.exp.jti.sig`) authenticate as **epoch 0** while `OperatorUser.AuthEpoch == 0` |
| After change | Bump `AuthEpoch`; re-issue **current** cookie at new epoch; that user's legacy and stale-epoch cookies → **401** |
| Upgrade | Deploy with migration must **not** mass-logout: legacy 4-part still works until that user changes PIN |

---

## Functional requirements (change-password)

- **FR-001**: `POST /api/operator/auth/change-password` JSON `{ currentPin, newPin }`. Session user only. **Manager/Owner** success; **Operator** → **403** `forbidden` with **unchanged** PIN hash and **valid** existing sessions (AC-18 / T-API-3).
- **FR-002**: Success **204** `Cache-Control: no-store`. Wrong current → **400** `current_pin_invalid` + `field: currentPin`.
- **FR-003**: New PIN: `OperatorPinPolicy.Normalize` + validate; codes `pin_*` per binding UI spec §۳.
- **FR-004**: Rate limit: shared `LoginAttemptTracker` / normalized **Username** key; IP limit **20** like login. **429** + **`Retry-After`**. **While actively locked**, `RegisterSuccess` does **not** clear the lock (`LoginAttemptTracker.cs:284–288`); correct login or correct current PIN → **429** until expiry. T-API-8 (a)–(d); T-API-16 proves IP dimension.
- **FR-005**: On success: update hash, bump `AuthEpoch`, audit (no secrets), revoke other sessions via epoch; **re-issue** current cookie. **Concurrency:** release `EnterLoginDecisionAsync` gate (`LoginAttemptTracker.cs:49`) **before** `FOR UPDATE`; concurrent change → **409** `password_change_conflict` (T-API-14).
- **FR-006**: Reject `PATCH .../pin` when `targetUserId == context.UserId` → **403** `self_pin_change_forbidden` (Manager **and** Owner self).
- **FR-007**: OpenAPI **144→145** live, **141→142** documented.
- **FR-008**: UI binding §۲–§۷ **Manager**; exports `openChangeMyPasswordDialog()`, `canShowChangeMyPasswordEntry(role)`.
- **FR-009**: **065 builds** `#navSidebarUser` + footer innards below theme control (footer **grows upward** from `bottom: 48px`; 064 r3 must reserve band from **post-065 footer height**). Theme toggle **behaviour/copy** per binding; **no** edits to `#appHeader`, `#navMenu`, `#app` grid, or sidebar column beyond **`#navSidebarFooter` contents**. Keep **`#logoutBtn` id**; rewire click after DOM move.
- **FR-010**: CSRF **endpoint-scoped only** (ruling B): check `Origin` / `Sec-Fetch-Site` in controller or `OperatorChangePasswordService` → **403** `forbidden`; exact matrix in `plan.md` §CSRF (F-R5-4). No pipeline middleware. T-API-13. Global operator CSRF → follow-up **BQ-065-2** (not 065).
- **FR-011**: Audit without PIN; T-API-15 **mandatory** audit + **log capture** (no PIN in logs).
- **FR-012**: T-API-14: external `FOR UPDATE` gate, 10s bounded `pg_locks` poll, both waiters on `operator_users`; one **204**, one **409** (BL-R5-3).
- **FR-013**: Session restart: **T-API-11** recipe preserves `gameclub_test_*` DB (`PreserveDatabaseOnBootstrap`, nested factory); asserts **`AuthEpoch == 1`** after recycle (BL-R4-1).

## User scenarios (abbreviated)

### US1 — Manager changes own PIN (P1)

**204**; toast per binding; other session **401** even **after server restart** (AC-14 / T-API-11); current session **200**.

### US2 — Operator forbidden (P1)

No entry; `POST` → **403** `forbidden`; PIN and sessions **unchanged**.

### US3 — Wrong current PIN (P1)

**400** `current_pin_invalid`; panel stays logged in.

### US4 — Self PATCH closed (P1)

Manager/Owner `PATCH` own pin → **403**; PATCH other → **204**.

### US5 — Owner self-change via POST (P1)

Owner role may **POST** change-password with current PIN (**204**); Owner self-PATCH → **403**.

## Acceptance criteria

- **AC-01**: Desktop Manager: `#changeMyPasswordBtn` `aria-label="تغییر رمز من"`; Operator: no key control.
- **AC-02** (binding §۷): **065** on **064-merged** tree: per-item reachability (T-UI-8), **last items** at 1280×960 / 1280×720 / 1024×768 + forced overflow (064 AC-5), sidebar fixed while main scrolls (T-UI-10), ≤1023 header/footer/card a11y (T-UI-11).
- **AC-14**: Other sessions revoked **after restart** (T-API-11).
- **AC-05**: Dialog copy and success toast match binding spec **verbatim code points** (T-UI-9).
- Remaining **AC-03**–**AC-18** per binding UI spec §۷ for **Manager** form/API; Operator absent DOM per binding.

---

## Out of scope

- Operator self-service PIN change
- Kiosk «ساختن رمز» / `KIOSKPW_*`
- Full nav-shell rebuild; mobile «بیشتر» row in **PR-R5**
