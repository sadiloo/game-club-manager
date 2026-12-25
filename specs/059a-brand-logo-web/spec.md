# Feature Specification: Operator web panel official brand logo (`059a-brand-logo-web`)

**Feature Branch**: `cursor/brand-logo-web` (git); SpecKit dir `specs/059a-brand-logo-web`

**Created**: 2026-12-25

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Locked **BQ-1..BQ-8**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / installer / script code this push**.

**Input**: Stage 1 brief for Lane W (`059a-brand-logo-web`) — place the official Checkpoint brand logo on the operator web panel only.

**Base commit (branch root)**: `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956` (`main`, Merge PR #150).

**Stage 0 criteria**: `/cursor/stores/bot/059-official-brand-logo/stage0/REPORT.md` sha256 `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`.

**UI/UX spec**: `/cursor/stores/bot/059-official-brand-logo/spec-brand-official-logo.md` sha256 `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`.

**Classification (planned Stage 3, after implement approval)**: operator panel static assets + `index.html` + `app.js` first-run insertion + Server Playwright/HTTP tests. TDD RED→GREEN. Zero invented Persian copy. Zero `ApiKeyMiddleware` change. Lane N (`059b-brand-logo-windows`) is out of scope.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/059a-brand-logo-web/**`

### Strictly forbidden in Stage 1

- Any edit under `src/**`, `tests/**`, `installer/**`, `docs/**`, or `scripts/**`
- Copying brand assets into `src/`
- Opening / closing / merging a PR
- Implementation

### Planned Stage 3 allow-list (after `APPROVED: implement specs/059a-brand-logo-web`)

- `specs/059a-brand-logo-web/**`
- `src/GameClub.Server/wwwroot/operator/**`
- `tests/GameClub.Server.Tests/**`

### Planned Stage 3 forbidden (zero touches)

- `src/GameClub.Kiosk/**`
- `src/GameClub.Shell/**`
- `installer/**`
- `scripts/**`
- `src/GameClub.Server/Middleware/ApiMiddleware.cs` (`ApiKeyMiddleware`)
- `tests/GameClub.Server.Tests/PackageRemoval*.cs`

---

## Goal

On live `main` (`e2e7f3da`), the operator panel at `/operator/` has no brand image, no favicon `<link>`, and no image or SVG anywhere under `src/GameClub.Server/wwwroot/`. Login is `<section id="login">` with `<h1>ورود اپراتور</h1>` (`index.html:265–266`). First-run setup is an empty `<section id="firstRunSetup">` (`index.html:276`) filled by `setupRenderForm()` (`app.js:7386–7399`), which calls `root.replaceChildren()` and then appends `#firstRunSetupTitle`. After login, chrome is `<div id="appHeader">` with `<h1>سالن</h1>` and `#logoutBtn` (`index.html:279–281`). `ApiKeyMiddleware` allowlists `/operator` (`ApiMiddleware.cs:22`); any brand file outside `/operator/` returns **401** without `X-Api-Key`.

After this feature (Stage 3, after implement approval):

1. `#login` and `#firstRunSetup` show the stacked full lockup `checkpoint-lockup-stacked-light.svg` above the existing heading, rendered as `<img src="/operator/brand/checkpoint-lockup-stacked-light.svg">`.
2. `#appHeader`, next to «سالن», shows the icon-only light mark `checkpoint-mark-light.svg` at **36×36 CSS px**. No new topbar or sidebar.
3. The document declares favicon links under `/operator/brand/` for `favicon.ico` and `checkpoint-mark-small.svg`.
4. Every brand `<img>` / icon request used by the panel returns **200** with an image content type, `naturalWidth > 0`, and no broken-image icon. Existing login, first-run, and hall controls stay unchanged and functional.
5. `ApiKeyMiddleware` is unchanged. Root `/favicon.ico` stays **401**. Lane N surfaces (Kiosk, Shell, installers) and receipts stay untouched.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956` (`origin/main` after fetch) |
| Stage 0 sha256 | **PASS** — `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e` |
| UI/UX sha256 | **PASS** — `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce` |
| Asset sha256 (4 Lane W files) | **PASS** — see inventory below |
| Feature dir | **PASS** — `specs/059a-brand-logo-web` |
| Git branch | **PASS** — `cursor/brand-logo-web` |
| Spec Kit | **PASS** — `.specify/` present; constitution is an unfilled template |
| Feature pointer | `.specify/feature.json` absent. Specify CLI (`create-new-feature.sh`) would persist `.specify/feature.json` and would name `059-…`, both outside this Stage 1 fence and the named dir. Artifacts are written only under `specs/059a-brand-logo-web/**`. |
| `docs/CONTEXT.md` | Unfilled. README Domain through Still open has no brand-logo rule |
| Goal already met on base? | **NO** — no `<img>`, no `<svg>`, no favicon link, no `wwwroot/operator/brand/` |
| Clarify | **PASS** — **0 open**; BQ-1..BQ-8 locked |
| Stage 1 fence | **PASS** — specs only |

### Observed `main` (`e2e7f3da`) ground truth (read-only)

| Claim | Confirmed on `e2e7f3da` |
| --- | --- |
| Panel files | `src/GameClub.Server/wwwroot/operator/` holds only `index.html` (493 lines), `app.js` (8005 lines), `cp-layer.js`, `lib/signalr.min.js` |
| No brand markup | No `<img>`, no `<svg>`, no `<link rel="icon">` under `wwwroot/operator/` |
| Login surface | `index.html:265–274` `#login`; heading `ورود اپراتور` at `:266`; `#username`, `#pin`, `#loginBtn` |
| First-run surface | `index.html:276` empty `#firstRunSetup`; `app.js:7386–7399` `setupRenderForm` `replaceChildren()` then `#firstRunSetupTitle` = `SETUP_COPY.title` (`app.js:7252`) |
| LAN-only surface | `index.html:277` `#firstRunLanOnly`; shown when `needsSetup && !canSetupHere` (`app.js:7355–7364`). **Not named in BQ-1.** |
| App chrome | `index.html:279–281` `#appHeader`; CSS `#appHeader { display: flex; justify-content: space-between; align-items: center; }` at `:25`; heading `سالن` |
| Theme | Inline CSS, light backgrounds (`#fff`, `#f4f4f4`). No `data-theme`, no `prefers-color-scheme` |
| Static serving | `ServerApplication.cs:101–102` `UseDefaultFiles(); UseStaticFiles();`. No CSP header in `src/GameClub.Server` |
| Auth trap | `ApiMiddleware.cs:21–29` allowlists `/swagger`, `/operator`, login/logout/setup, `/api/local`, `/api/kiosk`, `/hubs/kiosk`. Else missing `X-Api-Key` → **401** (`:50–54`) |
| Shell panel URL | `src/GameClub.Shell/Shell/ShellPaths.cs:9` `PanelUrl = …/operator/` (read-only; Lane W does not edit Shell) |
| Playwright | `OperatorPanelPlaywrightHelper.LoginAsync` goes to `/operator/index.html`, fills `#username`/`#pin`, clicks `#loginBtn`, waits `#grid .tile`. Collection `"server"`. Test names are snake_case sentences |
| First-run tests today | HTTP `FirstRunSetupTests` + jsdom `FirstRunSetupJsTests` / `Scripts/first-run-setup-selftest.mjs`. **No Playwright first-run test** |
| HTML smoke | `S3OperatorPanelAcceptanceTests` GET `/operator/index.html` asserts `سالن`; `OperatorPanelServerStatusChipTests` asserts `serverStatusChip` |
| PackageRemoval | Six files `tests/GameClub.Server.Tests/PackageRemoval*.cs` exist and are out of Stage 3 scope |

### Verified Lane W asset inventory (do **not** copy in Stage 1)

| Source file | Bytes | Format | sha256 | Stage 3 dest URL |
| --- | --- | --- | --- | --- |
| `vector/checkpoint-lockup-stacked-light.svg` | 184300 | SVG `viewBox="0 0 744.68 677.41"` `width="745"` `height="677"`; ids `lscU`/`lsrim`/… | `0655ce81ab18aa10d75e071a2085a9cd4f741388a4c11a7ac73169f89fc99302` | `/operator/brand/checkpoint-lockup-stacked-light.svg` |
| `vector/checkpoint-mark-light.svg` | 140024 | SVG `viewBox="248.00 106.00 558.00 558.00"`; no width/height; ids `cU`,`cL`,`cG`,`rim` | `0c365c3aef8c5ae4fdb5ab9cb0ae4f0a9fe7cf0969488618d6256cf316725a9d` | `/operator/brand/checkpoint-mark-light.svg` |
| `vector/checkpoint-mark-small.svg` | 4433 | SVG `viewBox="242.00 121.00 563.00 563.00"`; ids `smp`,`smg` | `fe615bb4417cb5de43ed6b2d93b6ade213b5a8e83eb4e67f98a6c9cd47385d7d` | `/operator/brand/checkpoint-mark-small.svg` |
| `exports/favicon.ico` | 5538 | ICO, 3 PNG frames 16/32/48, 32bpp | `e1a48a93152422c63b93ad4d017d98c697216e6904aa3e5d6b83c965d96847a5` | `/operator/brand/favicon.ico` |

Stage 3 copies these four files **byte-identical** into `src/GameClub.Server/wwwroot/operator/brand/`. Dark variants, horizontal lockups, app icons, installer rasters, and mono marks are Lane N or unused on the fixed light panel.

SVGs are path + gradient + clipPath only (Stage 0): safe as `<img src>`. Inlining them would collide on shared gradient/clip ids (`cG`,`cL`,`cU`,`rim` on the light mark). **MUST** use `<img src>`, **MUST NOT** inline `<svg>`.

---

## Clarifications

### Locked owner decisions (verbatim)

- **BQ-1 (Web panel):** `#login` & `#firstRunSetup` = stacked full lockup above heading; `#appHeader` (next to «سالن») = icon-only mark at `36px` (no new topbar/sidebar). Render via `<img src="/operator/brand/...">` (NOT inline `<svg>`, to avoid gradient `id` collisions and stay inside `/operator/` so `ApiKeyMiddleware` never returns `401`).
- **BQ-2 (Web theme):** Current web panel is fixed light theme -> use `light` variants (`checkpoint-lockup-stacked-light.svg`, `checkpoint-mark-light.svg`), plus `favicon.ico` & `checkpoint-mark-small.svg` under `/operator/brand/`.
- **BQ-3..BQ-6:** Belong to parallel Lane N (`059b-brand-logo-windows`) — explicitly out of scope for Lane W.
- **BQ-7 (2 Zero-Overlap Parallel Lanes):** Lane W (`059a-brand-logo-web`, `cursor/brand-logo-web`) is strictly web panel + Server tests; Lane N (`059b-brand-logo-windows`, `cursor/brand-logo-windows`) is strictly Kiosk + Shell + Installers.
- **BQ-8 (Receipts):** Explicitly out of scope / skipped (no receipt code in `src`, post-MVP).

### UI spec / Stage 0 items closed by the locked decisions

| Item | Ruling |
| --- | --- |
| UI/UX §5 web topbar / sidebar rows | **BQ-1**: no new topbar/sidebar. Icon-only mark lives in existing `#appHeader` next to «سالن» at 36px |
| Stage 0 BQ-1 first-run | **BQ-1**: `#firstRunSetup` gets the stacked lockup above the heading |
| UI/UX §3 theme swap / preload both | **BQ-2**: panel is fixed light. Use light variants only. No theme switch, no dark files |
| UI/UX §3 size ≤32px uses small mark | Header mark is **36px** → `checkpoint-mark-light.svg`. Favicon / ≤32px uses `favicon.ico` + `checkpoint-mark-small.svg` |
| Stage 0 trap 1 root `/favicon.ico` 401 | Keep middleware. Declare icons under `/operator/brand/` |
| Stage 0 trap 9 inline SVG id collision | **BQ-1**: `<img src>` only |
| Stage 0 BQ-3..BQ-6 | **BQ-3..BQ-6** Lane N, out of scope |
| Stage 0 BQ-7 lanes | **BQ-7** two zero-overlap lanes |
| Stage 0 BQ-8 receipts | **BQ-8** skip |
| UI/UX §5 Kiosk / installer / receipt rows | Lane N or **BQ-8** |

---

## User Scenarios & Testing

### User Story 1 — Login shows the stacked lockup (Priority: P1)

An operator opening `/operator/` (or `/operator/index.html`) while logged out sees the official stacked lockup above «ورود اپراتور». The login form still works.

**Why this priority**: UI/UX §5 names the login page as the web lockup surface. Without it the panel has no official brand on the first screen.

**Independent Test**: Playwright opens `/operator/index.html` logged out; `#loginBrandLockup` is visible, decoded, and the existing login controls still submit.

**Acceptance Scenarios**:

1. **Given** a seeded server and a logged-out browser, **When** the operator opens `/operator/index.html`, **Then** `#login` shows `<img id="loginBrandLockup" src="/operator/brand/checkpoint-lockup-stacked-light.svg">` immediately above `<h1>ورود اپراتور</h1>`, `naturalWidth > 0`, aspect ratio matches 745∶677 within 1%, and no broken-image icon.
2. **Given** that login screen, **When** the operator fills `#username` / `#pin` and clicks `#loginBtn`, **Then** `#grid .tile` appears as today.
3. **Given** the login screen, **When** brand assets load, **Then** the lockup request URL is `/operator/brand/checkpoint-lockup-stacked-light.svg`, status **200**, content type `image/svg+xml`, and the response is **not** 401.

---

### User Story 2 — First-run setup shows the stacked lockup (Priority: P1)

On a 0-user server opened from loopback, `#firstRunSetup` shows the same stacked lockup above `#firstRunSetupTitle`. Existing setup copy and fields stay.

**Why this priority**: BQ-1 names `#firstRunSetup` as a lockup surface. `setupRenderForm()` wipes the section, so a static HTML image alone would disappear.

**Independent Test**: Playwright (zero-user host, loopback) waits for `#firstRunSetup:not(.hidden)` and asserts the lockup above the title; jsdom selftest still finds the title and fields.

**Acceptance Scenarios**:

1. **Given** `needsSetup=true` and `canSetupHere=true`, **When** `#firstRunSetup` is shown, **Then** `<img id="firstRunBrandLockup" src="/operator/brand/checkpoint-lockup-stacked-light.svg">` is the first child, immediately above `#firstRunSetupTitle`, decoded (`naturalWidth > 0`), aspect preserved.
2. **Given** that form, **When** the operator reads the page, **Then** `#firstRunSetupTitle` text is still `تنظیمات اولیهٔ حساب‌ها و رمزها` and `#setupSubmitBtn` is still present.
3. **Given** `needsSetup=true` and `canSetupHere=false`, **When** `#firstRunLanOnly` is shown, **Then** `#firstRunSetup` stays hidden (BQ-1 does not add a lockup to the LAN-only paragraph).

---

### User Story 3 — Hall header shows the icon-only mark (Priority: P1)

After login, `#appHeader` shows the light mark at 36px next to «سالن». The lockup (wordmark) is not shown in the hall chrome.

**Why this priority**: UI/UX §1 — inside the app, use icon-only. BQ-1 locks placement and size.

**Independent Test**: Playwright logs in with `OperatorPanelPlaywrightHelper`, then asserts `#appHeaderMark` 36×36, `src` is the light mark, and no visible lockup.

**Acceptance Scenarios**:

1. **Given** a successful login, **When** `#app` is visible, **Then** `#appHeader` contains `<img id="appHeaderMark" src="/operator/brand/checkpoint-mark-light.svg">` next to `<h1>سالن</h1>`, computed width and height **36px**, `naturalWidth > 0`.
2. **Given** the hall view, **When** the operator looks at chrome, **Then** no visible element uses a `lockup` URL, `#logoutBtn` still logs out, and `#appHeader` is still the only header (no new topbar/sidebar).
3. **Given** the hall view, **When** network requests after login are recorded, **Then** no new `lockup` request is required for the header; the mark request is `/operator/brand/checkpoint-mark-light.svg` with status **200**.

---

### User Story 4 — Favicon and brand files load without 401 (Priority: P1)

The browser tab icon and every brand file the panel references load from `/operator/brand/` with HTTP 200.

**Why this priority**: Stage 0 trap 1 — root `/favicon.ico` is 401 today. A missing or off-allowlist icon is a broken brand.

**Independent Test**: HTTP GET each of the four `/operator/brand/` URLs without `X-Api-Key`; Playwright reads the two `<link rel="icon">` tags.

**Acceptance Scenarios**:

1. **Given** `/operator/index.html`, **When** `<head>` is parsed, **Then** it contains `<link rel="icon" href="/operator/brand/favicon.ico">` and `<link rel="icon" href="/operator/brand/checkpoint-mark-small.svg" type="image/svg+xml">`.
2. **Given** an anonymous client (no API key), **When** it GETs each of the four `/operator/brand/` files, **Then** status is **200**, body sha256 matches the inventory, SVG content type is `image/svg+xml`, and ICO content type is an image type (`image/x-icon` or `image/vnd.microsoft.icon`).
3. **Given** the same anonymous client, **When** it GETs `/favicon.ico`, **Then** status remains **401** (middleware unchanged; behaviour recorded).
4. **Given** Stage 3, **When** `git diff` is inspected, **Then** `ApiMiddleware.cs` and every `PackageRemoval*.cs` file are unchanged.

---

### Edge Cases

- `#firstRunSetup` starts empty and `setupRenderForm()` calls `replaceChildren()`. The lockup MUST be created in `app.js` after that wipe, before the title. A static `<img>` inside `#firstRunSetup` in `index.html` is not sufficient.
- `#appHeader` is `justify-content: space-between` with two children today. Adding a third ungrouped child would spread mark, «سالن», and logout. Stage 3 MUST keep the mark adjacent to «سالن» (group mark + heading).
- Hidden `#login` after login may keep the lockup `<img>` in the DOM. Visibility checks use `:not(.hidden)` / computed visibility. The hall MUST NOT display the lockup.
- `checkpoint-mark-light.svg` has no `width`/`height`; tests assert `naturalWidth > 0` and computed 36×36, not a specific intrinsic size.
- Playwright panel routes rewrite requests through `WebApplicationFactory` (`OperatorPanelPlaywrightHelper`). Brand GETs MUST succeed on that path as well as on a direct `HttpClient`.
- Existing tests that `GetStringAsync("/operator/index.html")` and `Assert.Contains("سالن")` MUST stay green.
- jsdom first-run selftest looks up `#firstRunSetupTitle` and setup fields by id; inserting the lockup MUST NOT remove those ids.
- `/operator/` (Shell `PanelUrl`) is served by `UseDefaultFiles()`. Favicon hrefs MUST be absolute `/operator/brand/...` so they resolve from both `/operator/` and `/operator/index.html`.

---

## Requirements

### Functional Requirements

- **FR-001**: Stage 3 MUST copy the four inventory files byte-identical to `src/GameClub.Server/wwwroot/operator/brand/` using the exact filenames in the inventory table.
- **FR-002**: `#login` MUST render the stacked full lockup above `<h1>ورود اپراتور</h1>` via `<img id="loginBrandLockup" src="/operator/brand/checkpoint-lockup-stacked-light.svg">` (BQ-1, BQ-2).
- **FR-003**: `#firstRunSetup` MUST render the same stacked lockup above `#firstRunSetupTitle` via `<img id="firstRunBrandLockup" src="/operator/brand/checkpoint-lockup-stacked-light.svg">`, inserted in `setupRenderForm()` after `replaceChildren()` (BQ-1).
- **FR-004**: `#appHeader` MUST render the icon-only mark next to «سالن» via `<img id="appHeaderMark" src="/operator/brand/checkpoint-mark-light.svg">` at computed **36×36 CSS px**. MUST NOT add a topbar or sidebar (BQ-1, BQ-2).
- **FR-005**: Brand images MUST use `<img src="/operator/brand/...">`. The panel MUST NOT inline brand `<svg>` (BQ-1; Stage 0 trap 9).
- **FR-006**: `<head>` MUST declare `<link rel="icon" href="/operator/brand/favicon.ico">` and `<link rel="icon" href="/operator/brand/checkpoint-mark-small.svg" type="image/svg+xml">` (BQ-2; UI/UX §5 favicon row; Stage 0 trap 1).
- **FR-007**: Anonymous GET of each `/operator/brand/` inventory URL MUST return **200** and the inventory sha256. Requests MUST NOT receive **401** (BQ-1).
- **FR-008**: Each visible brand `<img>` MUST decode with `naturalWidth > 0`. Lockup aspect MUST match 745∶677 within 1%. Header mark computed size MUST be 36×36. Images MUST NOT be stretched, rotated, recoloured, or given an extra shadow (UI/UX §4).
- **FR-009**: Existing Persian headings and controls MUST stay: `ورود اپراتور`, `سالن`, `#username`, `#pin`, `#loginBtn`, `#logoutBtn`, `#firstRunSetupTitle`, `#setupSubmitBtn`. Stage 3 MUST NOT add any new user-visible Persian sentence.
- **FR-010**: Brand `<img>` elements MUST use `alt=""` (decorative; adjacent headings already name the surface). No new Persian `alt` / `aria-label` text.
- **FR-011**: `#appHeader` layout MUST keep the 36px mark grouped with «سالن» on the inline-start side and `#logoutBtn` on the opposite side.
- **FR-012**: Lockup display width MUST be **220 CSS px** with `height: auto` and `max-width: 100%`. Clear space around the header mark MUST be at least **9px** (one quarter of 36px) from other header controls (UI/UX §4).
- **FR-013**: `ApiKeyMiddleware` / `ApiMiddleware.cs` MUST NOT change. Root `/favicon.ico` MAY remain **401**.
- **FR-014**: Lane W MUST NOT edit Kiosk, Shell, installer, scripts, receipts, or `PackageRemoval*` tests (BQ-3..BQ-8).
- **FR-015**: Dark, mono, horizontal, and app-icon assets MUST NOT be copied into `wwwroot/operator/brand/` (BQ-2).
- **FR-016**: `#firstRunLanOnly` MUST NOT gain a brand image (BQ-1 names only `#login` and `#firstRunSetup`).
- **FR-017**: After login, the hall chrome MUST NOT display a lockup image (UI/UX §1 icon-only rule).
- **FR-018**: New tests MUST be behavioural (HTTP status/bytes/sha256 and Playwright decode/geometry). Source-text regex MUST NOT be the only proof of decode or 401 behaviour. Test names MUST be snake_case sentences. TDD: new tests MUST fail on base `e2e7f3da` before product GREEN.

### Key Entities

- **Brand asset file**: one of the four inventory files, served at `/operator/brand/<filename>`.
- **Lockup image**: stacked light lockup on pre-login surfaces (`#loginBrandLockup`, `#firstRunBrandLockup`).
- **Header mark**: icon-only light mark `#appHeaderMark` at 36px.

---

## Success Criteria

### Measurable Outcomes

- **SC-001**: Logged-out `/operator/index.html` shows a decoded stacked lockup above «ورود اپراتور»; login still reaches `#grid .tile`.
- **SC-002**: Loopback first-run shows a decoded stacked lockup above `#firstRunSetupTitle`; setup title and submit stay.
- **SC-003**: After login, `#appHeaderMark` is 36×36, decoded, icon-only; no visible lockup in the hall.
- **SC-004**: Both favicon `<link>` tags are present; all four `/operator/brand/` GETs return 200 with inventory sha256 and no 401.
- **SC-005**: `ApiMiddleware.cs` and `PackageRemoval*.cs` are byte-identical to base after Stage 3.
- **SC-006**: Existing operator Playwright / first-run jsdom / HTML smoke tests stay green.
- **SC-007**: Zero new user-visible Persian copy.

---

## Assumptions

1. **A1** — Lockup CSS width **220px** is a layout default that fits `#firstRunSetup { max-width: 440px }` and preserves aspect. If wrong, only visual size changes; placement rules stay.
2. **A2** — `alt=""` avoids invented Persian. Adjacent headings already name each surface.
3. **A3** — LAN-only `#firstRunLanOnly` stays without a lockup because BQ-1 does not name it.
4. **A4** — Root `/favicon.ico` stays 401; the panel declares `/operator/brand/` icons instead of changing middleware.
5. **A5** — Header mark file is `checkpoint-mark-light.svg` because 36px is above the 32px small-mark threshold (UI/UX §3 + BQ-2).
6. **A6** — ASP.NET Core default static types serve `.svg` as `image/svg+xml` and `.ico` as an image type (Stage 0). Tests accept `image/x-icon` or `image/vnd.microsoft.icon`.

---

## Stage 0 acceptance mapping (Lane W)

| Stage 0 ID | Lane W ruling |
| --- | --- |
| AC-1 Login lockup | **In scope** — US1, FR-002, FR-008, SC-001 |
| AC-2 Icon-only inside app | **In scope** — US3, FR-004, FR-017, SC-003. Host is `#appHeader` (BQ-1) |
| AC-3 No failed asset requests | **In scope** — US4, FR-007, SC-004. `/favicon.ico` recorded as 401 |
| AC-4 Favicon | **In scope** — FR-006, SC-004 |
| AC-5 Theme | **Web**: fixed light (BQ-2). No theme switch. Kiosk half is Lane N |
| AC-6..AC-13 | **Out of scope** — Lane N (BQ-3..BQ-7) |
| AC-14 No regressions | **In scope** for Server/panel tests — SC-006. Windows/installer legs are Lane N |
| Trap 1 ApiKey 401 | FR-007, FR-013 |
| Trap 2 no topbar/sidebar/theme | BQ-1, BQ-2 |
| Trap 9 inline SVG ids | FR-005 |
| Trap 12 behavioural proof | FR-018 |
| MI-1..MI-5 | Lane W mutants — see `plan.md` |
| MI-6..MI-13 | Lane N — out of scope |

---

## Out of scope

- Lane N: Kiosk, Shell, installers, `checkpoint-app.ico`, wizard banners, tray, splash (BQ-3..BQ-7)
- Receipts / print (BQ-8)
- New topbar, sidebar, or theme switch
- Dark / mono / horizontal lockup files on the web panel
- Changing `ApiKeyMiddleware` or serving `/favicon.ico` at site root
- Any new Persian UI sentence
- Stage 1 implementation
