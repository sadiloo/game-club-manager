# Implementation Plan: 065-change-my-password (r4 + 064-r2 addendum)

**Branch**: `cursor/panel-change-my-password` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Stage 2 only this push (PLAN r4 — REPORT-r3 GO).** Stage 3 after `APPROVED: implement specs/065-change-my-password`. **NO PR**.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

**Review input**: REPORT-r3 (`d600740a…`) — BL-1..BL-4 closed in this revision.

---

## Summary

1. **`OperatorChangePasswordService`**: rate limit (shared tracker) → verify current → validate new → transaction (`FOR UPDATE`) → hash, `AuthEpoch++`, audit, re-issue cookie.
2. **Session eviction (BL-4)**: **`OperatorUserEntity.AuthEpoch`**; token **`userId.exp.epoch.jti.sig`** (5 parts); HMAC over first four. Parser accepts legacy **4-part** as **epoch 0**. Middleware: reject if `ticket.Epoch < user.AuthEpoch`.
3. **One migration** `065ChangeMyPassword`: `AuthEpoch` on `operator_users` only + snapshot/designer.
4. **Self-PATCH guard**: `targetUserId == context.UserId` → **403** (Manager and Owner).
5. **Desktop UI**: `renderNavSidebarUserCard(role)` — **216×48** `#navSidebarUser`, footer bottom **48 px** from viewport bottom.
6. **064 → 065 safety (BL-3)**: Playwright on **064 r3-merged** tree (064 reserves footer band from **measured** footer height after 065's taller `#navSidebarFooter`); re-baseline **064 T106**; inherit 064 scroll-container rules.
7. **Test DB (F-10)**: All integration tests and local mutant runs use `GAMECLUB_TEST_DATABASE` naming **`gameclub_test_<suffix>`** (factory guard); **unique username per rate-limit case**.

### Pending migrations coordination (develop)

**065 `AuthEpoch` is one of three pending migration PRs** (065 change-password, **ps5-online data**, **R3**). **Only one migration PR may be in flight at a time** — implement order is coordinated on **develop** (not parallel merges). Stage 3 must not assume zero-migration baseline (F-8).

---

## Pipeline (064 → 065 conditional)

**064 addendum** (`panel-sidebar-overlap/REPORT-r2.md`): 065's card **inside** the fixed footer **increases footer height**. **064 r3** must reserve the menu footer-band from the footer's **real** height (footer box + 48px bottom gap), not base ~152px hard-coded, and must ship BL-R2-1 scroll containment before 065 merges.

```
064 r3 (#app grid, #navMenu overlap, dynamic footer-band row, scroll test)
  → 065 (#navSidebarFooter innards + change-password)   ← safe ONLY with BL-3 suite + T106 re-baseline
    → PR-R5 (mobile row)
      → nav-shell rebuild
```

| Owner | 065 must not edit |
| --- | --- |
| **064** | `#app` ≥1024px grid, `#appHeader` / `#navMenu` position & scroll, footer-band **reservation** formula (064 adjusts when 065 lands) |
| **PR-R5** | «بیشتر» sheet markup |

---

## Session token (locked)

| Topic | Rule |
| --- | --- |
| Parse | `parts.Length == 5` → epoch = part[2]; `parts.Length == 4` → epoch **0**; else reject |
| Sign | HMAC-SHA256 secret over `userId.exp.epoch.jti` (same secret as today) |
| Legacy after deploy | 4-part cookie **200** while user `AuthEpoch == 0` |
| After `change-password` | User's 4-part and old-epoch 5-part → **401**; new `Set-Cookie` 5-part → **200** |
| Current session | Never revoke current `jti` on success; refresh cookie to new epoch |

**Tests**: T-API-12 (legacy survive upgrade), T-API-7 + T-API-11 (other tab dies), token subtests in T-API-12 post-change.

**Mutant M-LEGACY**: Parser rejects `parts.Length == 4` → killed by T-API-12 legacy leg.

---

## `POST /api/operator/auth/change-password`

| Step | Behaviour |
| --- | --- |
| Auth | Session required; role ∈ {Manager, Owner} else **403** `forbidden` |
| CSRF (F-6) | Reject when `Origin` present and not same-origin **or** `Sec-Fetch-Site: cross-site`. When **both** absent (non-browser clients, some proxies): **allow** (cookie is `SameSite=Lax`, `HttpOnly`). Mutant M-CSRF: skip check → killed by T-API-13 |
| Lock order (M-RL-2) | **`IsAccountLocked` / `IsClientLocked` before** verifying current PIN (same order as `LoginAsync`) |
| Verify current | On fail: register wrong attempt(s); **400** `current_pin_invalid` (not 401) |
| Validate new | `OperatorPinPolicy` granular codes |
| Persist | `FOR UPDATE`; hash race → **409** `password_change_conflict` (T-API-14) |
| Audit | `operator.change_password` — no PIN fields (T-API-15) |
| Response | **204** + `Set-Cookie` when epoch/token refreshed |

### Rate limit — shared with login (BL-2)

Constants from `PanelLoginLockPolicy` / `LoginAttemptTracker`: account **5** wrong / 5 min → **15** min lock; client IP **20** wrong / 5 min.

**T-API-8** (use **distinct usernames** per subcase):

| Step | Action | Expect |
| --- | --- | --- |
| (a) | User **A**: 5× POST change-password wrong `currentPin`, 6th attempt | **429** `password_change_locked`, `retryAfterSeconds`, **`Retry-After`** header |
| (b) | After (a), same user POST `/login` correct PIN | **429** `login_locked` |
| (c) | Fresh user **B**: 5× wrong login, then change-password with **correct** current | **429** `password_change_locked` (proves lock before verify — M-RL-2) |
| (d) | Document reset: successful login clears account lock; **correct** current PIN on change-password clears account lock per existing `RegisterSuccess` semantics |

**Mutants**: **M-RL-1** private tracker or alternate key for change-password → killed by (b) or (c). **M-RL-2** verify current before lock check → killed by (c).

Wrong current PIN also increments **client IP** counter like login (F-4).

---

## Sidebar footer / card (065) — BL-3 (+ 064 r2 addendum)

065 only changes **`#navSidebarFooter` contents** (theme + 8px gap + **216×48** `#navSidebarUser`). Footer stays `position: fixed; bottom: 48px` but **band height grows** → 064 r3 grid must re-reserve; 065 tests prove the pair still works on **064-merged** code.

### T-UI-8 — reachability & boxes

| Assert | Tolerance / rule |
| --- | --- |
| `#navSidebarFooter` bottom edge | viewport height − **48** px **±1** |
| `#navSidebarUser` | **216×48** **±1**, inside footer |
| `#logoutBtn` / key btn | hittable; logout one click |
| **All** nav items | 064 **per-item helper**: scrollIntoView `nearest`, menu clip, intersection with `#appHeader` + `#navSidebarFooter` (incl. `#navSidebarUser`), `elementFromPoint` centre + top/bottom insets |
| **Last** nav items (064 AC-1/AC-4) | Explicitly assert **last** `.nav-item` (and `security` when present) at **1280×960**, **1280×720**, **1024×768** — not only first routes |
| **Forced overflow** (064 AC-5) | Append deterministic test-only items to `#navMenu` (same scheme as 064 **T105**); scroll menu to **last** item; last items still reachable, not under taller footer |

**Matrix**: **Manager** and **Operator**; viewports above + **1024×480** where AC still applies; **every** desktop sidebar route.

### T-UI-10 — scroll regression (064 r3 test, re-run after 065)

**1280×960**, Manager, main content taller than viewport (≥3000px stub or test hook). Scroll the **same desktop scroll container 064 documents** (window or `#appMainScroll` — must match 064 plan, not change silently) by **≥800px**. Assert unchanged (±1px):

- `#appHeader` top
- `#navSidebarFooter` and `#navSidebarUser` bounding boxes
- `#logoutBtn` box (coordinates updated from T106 re-baseline, but **stable under scroll**)
- **First** `.nav-item` still reachable per helper

Kills sidebar scrolling away with page (064 **M-8** class behaviour).

### T-UI-11 — ≤1023 (064 AC-7 / AC-8, card exists only after 065)

At **390×844**, **768×1024**, **1023×768** (Manager logged in):

- `#navSidebarFooter` **`display: none`** (or equivalent — footer band hidden)
- `#appHeader` visible / hittable (mark control)
- `#navSidebarUser` / `#changeMyPasswordBtn` **not** present in DOM **or** not exposed inside an `aria-hidden` subtree (desktop card must not leak into mobile a11y tree)

**064 T106 (F-2)**: Re-baseline footer/logout golden rects for **065 footer height**; scroll test uses **065** boxes.

**Theme row (F-11)**: Unchanged semantics; keep `#logoutBtn` id.

**Mutants (BL-3)**: **M-GEO-1** taller footer/card → killed by last-item / overflow checks. **M-GEO-2** footer `bottom` ≠ 48. **M-GEO-3** (optional) static header scrolls with page → **T-UI-10**.

---

## DDD layering

```
OperatorAuthController.ChangePassword
  → OperatorChangePasswordService.ChangeOwnPinAsync
       → LoginAttemptTracker, OperatorPinPolicy, OperatorAuthService (hash + ticket mint)
       → AppDbContext, AuditService, IClock
OperatorUserAdminService.ChangePinAsync: self-id guard
```

---

## UI exports

`canShowChangeMyPasswordEntry(role)`, `openChangeMyPasswordDialog()`, `renderNavSidebarUserCard(role)`.

**T-UI-9 (F-12)**: Assert dialog title, labels, helper, success toast **Unicode code points** match binding CHANGE-MY-PASSWORD-SPEC §۲–§۵ (not paraphrase).

**Mobile**: T-UI-6 unchanged (390px, no row until R5).

---

## TDD plan (RED first)

### API — `ChangeMyPasswordApiTests.cs`

| ID | Test |
| --- | --- |
| T-API-1 | Manager **204**; login with new PIN |
| T-API-2 | Wrong current → **400** `current_pin_invalid`, session valid |
| T-API-3 | Operator → **403** `code == "forbidden"`; **PIN hash unchanged**; Operator cookie still **200** on GET (AC-18) |
| T-API-4 | No cookie → **401** |
| T-API-5 | Weak / invalid new → **400** + `field: newPin` |
| T-API-6 | Persian digit current verifies |
| T-API-7 | Sessions **A** and **B**; **A** changes PIN → **B** **401**, **A** **200** (in-process) |
| T-API-8 | Rate limit BL-2 (a)–(d); unique usernames |
| T-API-9 | Manager PATCH self → **403**; PATCH other → **204** |
| T-API-9b | Owner POST change-password → **204**; Owner PATCH self → **403** |
| T-API-10 | Extra JSON `userId` ignored |
| T-API-11 | **BL-1**: After T-API-7 setup, **dispose host**, new `WebApplicationFactory` **same `gameclub_test_*` DB** → **B** cookie **401**, **A** **200** |
| T-API-12 | **BL-4**: Mint legacy **4-part** cookie pre-migration path/simulate epoch 0 → **200** after upgrade; after change, legacy + old epoch **401**, new cookie **200** |
| T-API-13 | CSRF: cross-site `Origin` or `Sec-Fetch-Site: cross-site` → **403**/**400** (project convention); PIN unchanged |
| T-API-14 | Two parallel POST same current PIN → exactly one **204**, one **409** `password_change_conflict` |
| T-API-15 | Audit row `operator.change_password`; response/audit contain **no** PIN substring; log capture optional grep |
| T-API-16 | Client IP lock: 20 wrong currents from same IP across users → locked (F-4), or document shared IP dimension in same class |

### UI — jsdom / Playwright

| ID | Test |
| --- | --- |
| T-UI-1 | Manager ≥1024: card + `#changeMyPasswordBtn` `aria-label` |
| T-UI-2 | Operator: no `#changeMyPasswordBtn` |
| T-UI-3 | Operator: no role name «تغییر رمز من» |
| T-UI-5 | Form wrong-current + toast |
| T-UI-6 | Mobile 390px: no entry (R5 gap) |
| T-UI-7 | Operator card: logout only |
| T-UI-8 | **BL-3** reachability, last items, forced overflow (064 merged) |
| T-UI-9 | Dialog/toast code points (F-12) |
| T-UI-10 | Main scroll ≥800px; header/footer/card/first nav fixed (064 scroll test) |
| T-UI-11 | ≤1023 footer hidden, header visible, no card in `aria-hidden` |

### Mutants — behavioural killers

| ID | Intent | Killer |
| --- | --- | --- |
| M-01 | Omit Manager/Owner check | T-API-3 |
| M-02 | Wrong current → 401 | T-API-2 |
| M-03 | Skip other-session revoke (epoch) | T-API-7 |
| M-04 | Allow self PATCH | T-API-9 |
| M-05 | Operator key button in DOM | T-UI-2 / T-UI-3 |
| M-06 | Revoke **current** session too | T-API-7 (**A** stays **200**) |
| M-07 | Re-issue cookie keeps **old** epoch | T-API-12 post-change |
| M-08 | Private rate limit | T-API-8 (b)/(c) |
| M-09 | Skip `AuthEpoch` check | **T-API-11** |
| M-10 | Operator key in card render | T-UI-2 |
| M-RL-1 | Separate tracker/key | T-API-8 (b) or (c) |
| M-RL-2 | Verify before lock | T-API-8 (c) |
| M-CSRF | Accept cross-site | T-API-13 |
| M-409 | No concurrency 409 | T-API-14 |
| M-AUDIT | PIN in audit | T-API-15 |
| M-LEGACY | Reject 4-part tokens | T-API-12 legacy leg |
| M-GEO-1 | Taller footer/card | T-UI-8 |
| M-GEO-2 | Wrong footer bottom | T-UI-8 |
| M-GEO-3 | Sidebar scrolls with page | T-UI-10 |

*(Former plan row "T-UI-4" was a mutant description — use **M-10** only; F-12.)*

---

## Stage 3 file fence

**Allow**:
`OperatorChangePasswordService.cs`, `OperatorAuthService.cs`, `OperatorUserAdminService.cs`, `OperatorControllers.cs`, `OperatorMiddleware.cs`, CSRF helper if new, `Entities.cs`, **`Data/Migrations/*065*`**, **`Data/Migrations/AppDbContextModelSnapshot.cs`**, `**/Migrations/*065*Designer.cs`, `openapi.json`, `wwwroot/operator/{index.html,app.js,cp-layer.js}`, tests listed above, `specs/065-*/**`, **064 test golden update** for T106 only.

**Forbid**: Kiosk*, `#app` grid / `#navMenu` layout / `#appHeader` positioning (064), «بیشتر» (061), `PackageRemoval*`, invented Persian.

---

## Local / CI test database

Set **`GAMECLUB_TEST_DATABASE=gameclub_test_<unique>`** (must match `gameclub_test_` prefix enforced by `GameClubWebApplicationFactory`). T-API-11 **reuses** the same database name across host recycle within one test.

---

## Complexity

`AuthEpoch` + 5-part token with 4-part legacy is the smallest durable AC-14 story. jti-only memory store insufficient (BL-1).
