# Implementation Plan: 065-change-my-password (r6)

**Branch**: `cursor/panel-change-my-password` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Stage 2 only this push (PLAN r6 — addresses REPORT-r5 blockers).** Stage 3 after `APPROVED: implement specs/065-change-my-password`. **NO PR**.

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

**Review input**: REPORT-r5 `/cursor/stores/bot/briefs/change-my-password/REPORT-r5.md` sha256 `88644b1b42e099df6450e42a8dd1da684d8dc9369ff2cef8a68a475dfb1a0d74` — fixes **BL-R5-1..BL-R5-3**. Prior r5 closed REPORT-r4 (**BL-R4-1**..**3**). r4/r3 items remain unless superseded here.

---

## Summary

1. **`OperatorChangePasswordService`**: ordered pipeline (**BL-R5-3**): per-username gate → lock check → verify current → **release gate** → DB transaction (`FOR UPDATE`, re-compare hash/epoch) → write → commit. CSRF check scoped to this endpoint only (**BL-R5-1**).
2. **Session eviction (BL-4)**: **`OperatorUserEntity.AuthEpoch`**; token **`userId.exp.epoch.jti.sig`** (5 parts); HMAC over first four. Parser accepts legacy **4-part** as **epoch 0**. Middleware: reject if `ticket.Epoch < user.AuthEpoch`.
3. **One migration** `065ChangeMyPassword` — locked schema (**BL-R4-2**, see §Migration).
4. **Self-PATCH guard**: `targetUserId == context.UserId` → **403** (Manager and Owner).
5. **Desktop UI**: `renderNavSidebarUserCard(role)` — **216×48** `#navSidebarUser`, footer bottom **48 px** from viewport bottom.
6. **064 → 065 safety (BL-3)**: Playwright on **064 r3-merged** tree (064 reserves footer band from **measured** footer height after 065's taller `#navSidebarFooter`); re-baseline **064 T106**; inherit 064 scroll-container rules.
7. **Test DB (F-10)**: All integration tests and local mutant runs use `GAMECLUB_TEST_DATABASE` naming **`gameclub_test_<suffix>`** (factory guard); **unique username per rate-limit case**.

### Pending migrations coordination (develop, F-R4-7)

**065 `AuthEpoch` is one of three pending migration PRs** (065 change-password, **ps5-online data**, **R3**). **Only one migration PR may be in flight at a time** — coordinate on **develop**. Before implement, **rebase** the `065ChangeMyPassword` migration + **`AppDbContextModelSnapshot.cs`** onto whichever peer migration lands first (parent migration id follows develop HEAD, not a fixed snapshot from plan-only work).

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

## Migration `065ChangeMyPassword` (locked — BL-R4-2)

| Rule | Value |
| --- | --- |
| Column | `operator_users.AuthEpoch` **`integer` `NOT NULL` `DEFAULT 0`** (PostgreSQL: `int NOT NULL DEFAULT 0`) |
| Existing rows | Default **0** at apply time (no mass logout; legacy 4-part cookies stay valid) |
| **Up** | Add column with default |
| **Down** | Drop column |
| Artifacts | Migration `.cs`, **`.Designer.cs`**, and **`AppDbContextModelSnapshot.cs`** must match |
| DB name | Tests use **`gameclub_test_<suffix>`** via `GAMECLUB_TEST_DATABASE` |

**T-MIG-065** (F-R5-3; separate from runtime factory login):

- Database: fresh **`gameclub_test_<unique>`** on this test only.
- Baseline: **`Migrator.Migrate(previousMigrationId)`** where **`previousMigrationId`** is the EF migration **immediately before** `065ChangeMyPassword` on **develop after queue rebase** (regenerate migration name/id in implement; do not hard-code r5 plan SHA).
- Steps:
  1. Migrate to **`previousMigrationId`**; seed one `operator_users` row; mint legacy 4-part cookie.
  2. Apply **065 Up** → SQL/query **`AuthEpoch == 0`**; legacy cookie **200** on 065 build.
  3. Apply **065 Down** → **schema assertions only** (**BL-R5-2**): `information_schema.columns` has **no** `AuthEpoch` on `operator_users`; EF **`__EFMigrationsHistory`** has **no** row for `065ChangeMyPassword`. **Do not** call login or any 065 app path against the downgraded schema (065 model still maps `AuthEpoch`).
  4. **Optional runtime leg:** re-apply **Up**, then assert login **200** with PIN (065 build).

---

## `POST /api/operator/auth/change-password`

| Step | Behaviour |
| --- | --- |
| Auth | Session required; role ∈ {Manager, Owner} else **403** `forbidden` |
| CSRF (**BL-R5-1**, ruling **B**) | **Endpoint only** — in `OperatorAuthController.ChangePassword` and/or `OperatorChangePasswordService` (first step). **No** new middleware; **`ServerApplication.cs` unchanged**. Reject → **`ApiException(403, "forbidden", …)`** (`ApiMiddleware.cs:69–73`, `178–201`). **T-API-13** + **M-CSRF**. See §CSRF rule (F-R5-4). **Follow-up:** product-wide operator CSRF (**BQ-065-2**) — out of 065 scope |
| Gate + rate (BL-R5-3, M-RL-2) | `EnterLoginDecisionAsync` / username gate (`LoginAttemptTracker.cs:49`) → **`IsAccountLocked` / `IsClientLocked`** → verify current PIN → **dispose gate** (release semaphore) **before** opening EF transaction |
| Verify current | On fail: register wrong attempt(s); **400** `current_pin_invalid` (not 401) |
| Validate new | `OperatorPinPolicy` granular codes (may occur before or after gate release; must not hold gate through `FOR UPDATE`) |
| Persist | **`BEGIN`** → `SELECT … FOR UPDATE` → re-compare stored hash **and** `AuthEpoch` → write or **409** `password_change_conflict` → **`COMMIT`** (T-API-14) |
| Audit | `operator.change_password` — no PIN fields (T-API-15) |
| Response | **204** + `Set-Cookie` when epoch/token refreshed |

### CSRF rule (locked — F-R5-4)

Evaluate request headers for **this POST only**:

| Condition | Action |
| --- | --- |
| `Origin` present and **not** same-origin with request URL | **Reject** 403 `forbidden` |
| `Sec-Fetch-Site: cross-site` | **Reject** 403 `forbidden` |
| `Sec-Fetch-Site: same-origin` or `none` | **Allow** (subject to session auth) |
| `Sec-Fetch-Site: same-site` | **Allow** only if `Origin` is present **and** matches request host (scheme + host + port); else **reject** |
| Both `Origin` and `Sec-Fetch-Site` absent | **Allow** (JSON + `SameSite=Lax` cookie is primary defence) |

### Rate limit — shared with login (BL-2)

Constants from `PanelLoginLockPolicy` / `LoginAttemptTracker`: account **5** wrong / 5 min → **15** min lock; client IP **20** wrong / 5 min.

**T-API-8** (use **distinct usernames** per subcase):

| Step | Action | Expect |
| --- | --- | --- |
| (a) | User **A**: 5× POST change-password wrong `currentPin`, 6th attempt | **429** `password_change_locked`, `retryAfterSeconds`, **`Retry-After`** header |
| (b) | After (a), same user POST `/login` correct PIN | **429** `login_locked` |
| (c) | Fresh user **B**: 5× wrong login, then change-password with **correct** current | **429** `password_change_locked` (proves lock before verify — M-RL-2) |
| (d) | **Documented + asserted where noted:** `RegisterSuccess` clears failure count **only while not actively locked** (`LoginAttemptTracker.cs:284–288` — if `IsActivelyLocked`, return without clearing). **While locked**, correct login → **429** `login_locked` (already (b)); correct current on change-password → **429** `password_change_locked`. After lock **expires** (`ExpireLockIfNeeded`), counts reset. Success paths clear counter when unlocked |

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

**1280×960**, Manager, main content taller than viewport (≥3000px stub or test hook). Scroll the **desktop scroll container named in `specs/panel-sidebar-overlap` plan r3** (**placeholder** until 064 r3 lands: assert the element 064 names, e.g. `#appMainScroll` or `window` — **T-UI-10 must reference that spec section by id**, not an open choice) by **≥800px**. Assert unchanged (±1px):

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

**Mutants (BL-3)**: **M-GEO-1** taller footer/card → **T-UI-8**. **M-GEO-2** footer `bottom` ≠ 48 → **T-UI-8**. **M-GEO-3** (required) static header scrolls with page → **T-UI-10**.

---

## DDD layering

```
OperatorAuthController.ChangePassword  // CSRF headers (endpoint scope)
  → OperatorChangePasswordService.ChangeOwnPinAsync
       using (EnterLoginDecisionAsync) { lock check; verify current; validate new }
       // gate disposed here — must not span FOR UPDATE
       → transaction: FOR UPDATE, re-compare hash/epoch, bump AuthEpoch, audit, cookie
OperatorUserAdminService.ChangePinAsync: self-id guard
```

---

## UI exports

`canShowChangeMyPasswordEntry(role)`, `openChangeMyPasswordDialog()`, `renderNavSidebarUserCard(role)` in `app.js` / `cp-layer.js` for Stage 3.

### P-split follow-up (F-R4-6 — not Stage 3 scope)

Per `briefs/release-freeze/FRONTEND-COMPONENT-CONVENTIONS.md` (sha256 `cefdd431…`): at component split, **`#navSidebarUser`** becomes `components/<FigmaComponentName>.js` with **props-only** data (`role`, username, callbacks); change-password **POST** moves to **`api/`**; styles use **scoped classes** + `--cp-*` tokens, **no inline styles**. Stage 3 monolith in `wwwroot/operator` is allowed until P-split.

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
| T-API-11 | **BL-R4-1** host restart (**same DB**, not dispose-drop): see §T-API-11 recipe |
| T-API-12 | **BL-4** + migration leg: legacy 4-part **200** after Up; post-change epoch; **T-MIG-065** Down path |
| T-API-13 | CSRF cross-site → **403** + `code` **`forbidden`**; PIN unchanged |
| T-API-14 | **BL-R5-3** deterministic **409**; see §Concurrency |
| T-API-15 | **Mandatory:** audit `operator.change_password`; response + audit JSON **no** PIN; **log capture** (test logger / `ILogger` sink) **must not** contain submitted PIN substrings |
| T-API-16 | **Mandatory:** from one client IP, **20** wrong current PIN attempts (across trackable usernames) → next change-password **429** (client lock), same as login IP policy |

### T-API-11 recipe (locked — BL-R4-1)

`GameClubWebApplicationFactory` **drops** the DB on dispose (`GameClubWebApplicationFactory.cs:223–244`) and **`EnsureDeleted()`** on bootstrap unless `PreserveDatabaseOnBootstrap` (`:202–208`). **Do not** dispose factory1 before factory2 is done.

1. **factory1** on fresh `gameclub_test_<unique>`; record **`factory1.ConnectionString`**.
2. Login sessions **A** and **B**; **A** changes PIN → **B** **401**, **A** **200** (same as T-API-7).
3. **Keep database alive:** nest factory2 **inside factory1's lifetime** (pattern `ServerRestartBillingParityTests.cs:75–78`) — stop/replace only the **host** as needed, **do not** dispose factory1 until step 5 completes.
4. **factory2**: `PreserveDatabaseOnBootstrap = true`, `ConnectionStringOverride =` recorded string.
5. **factory2** requests: **B** old cookie → **401**; **A** cookie → **200**. Query DB: user row **exists**, **`AuthEpoch == 1`** (wipe cannot pass).
6. Dispose factory2, then factory1 (DB drop only at end).

**M-09** (skip AuthEpoch check) killed by step 5.

### Concurrency T-API-14 (locked — BL-R5-3, F-R5-1, F-R5-2)

Plain `Task.WhenAll` two POSTs is **forbidden** (flakes as **400** `current_pin_invalid`). **No** product test seam — external **`FOR UPDATE`** gate only (F-R5-2).

**Precondition:** implementation follows gate → lock → verify → **release gate** → transaction (§POST).

1. **Holder connection** (second Npgsql to same `gameclub_test_*` DB): `BEGIN`; `SELECT … FROM operator_users WHERE id = @id FOR UPDATE`.
2. Start **request 1** and **request 2** (same user, valid pins) on the app host (do not await yet).
3. **Bounded poll** (max **10 s**, fail with explicit timeout message): count **ungranted** row locks on **`operator_users`** for this database only (F-R5-1):

   `pg_locks` where `granted = false`, joined to `pg_stat_activity` filtered to **this connection's database**, lock on `operator_users` relation (or blocking `transactionid` tied to those backends).

   Assert count **≥ 2** — proves both app requests reached the **row** lock, not serialized on `EnterLoginDecisionAsync` alone.
4. **Commit** holder transaction (release).
5. Await both responses: exactly **one** **204**, **one** **409** `password_change_conflict`; **`AuthEpoch`** **+1** exactly.

**M-409** killed by this test.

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
`OperatorChangePasswordService.cs`, `OperatorAuthService.cs`, `OperatorUserAdminService.cs`, `OperatorControllers.cs`, `Entities.cs`, **`Data/Migrations/*065*`**, **`AppDbContextModelSnapshot.cs`**, `*065*Designer.cs`, `openapi.json`, `wwwroot/operator/{index.html,app.js,cp-layer.js}`, migration + API tests above, `specs/065-*/**`, **064 test golden update** for T106 only. **Not allowed:** `ServerApplication.cs`, global CSRF middleware.

**Forbid**: Kiosk*, `#app` grid / `#navMenu` layout / `#appHeader` positioning (064), «بیشتر» (061), `PackageRemoval*`, invented Persian.

---

## Local / CI test database

Set **`GAMECLUB_TEST_DATABASE=gameclub_test_<unique>`** (prefix enforced by factory). T-API-11 **reuses** the **same connection string** via `ConnectionStringOverride` + `PreserveDatabaseOnBootstrap`, not a second minted DB.

---

## Complexity

`AuthEpoch` + 5-part token with 4-part legacy is the smallest durable AC-14 story. jti-only memory store insufficient (BL-1).
