# Implementation Plan: Operator web panel official brand logo (`059a-brand-logo-web`)

**Branch**: `cursor/brand-logo-web` | **Date**: 2026-12-25 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/059a-brand-logo-web/spec.md` (locked **BQ-1..BQ-8**; **0 open clarify questions**).

**Stage 3**: implement in progress after `APPROVED: implement specs/059a-brand-logo-web`. Stage 2 **ADJ-W1..ADJ-W3** and locked mutants **MW-1..MW-18** apply.

**Base**: `main` `e2e7f3da1d14726c8ce0b3b3e5c39fd008fcf956`.

**UI/UX**: sha256 `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce`.

**Stage 0**: sha256 `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`.

## Request Summary

Place the official light Checkpoint lockup, header mark, and favicon on the operator web panel under `/operator/brand/`, proved by RED-first Server HTTP and Playwright tests, with zero `ApiKeyMiddleware` change and zero Lane N files.

## Summary

On base `e2e7f3da`, `/operator/` has no logo, no favicon link, and no files under `wwwroot/operator/brand/`. `ApiKeyMiddleware` returns 401 for static files outside `/operator/`. `#login` and `#appHeader` are static in `index.html`. `#firstRunSetup` is filled by `setupRenderForm()` which calls `replaceChildren()`.

Stage 3 (after explicit implement approval) will:

1. Write RED HTTP + Playwright tests first (they MUST fail on `e2e7f3da`).
2. Copy the four verified assets byte-identical into `src/GameClub.Server/wwwroot/operator/brand/`.
3. Add favicon `<link>` tags and the login lockup plus header mark in `index.html`, with inline CSS for 220px lockup, 36px mark, and 9px header clear space.
4. Insert the first-run lockup in `app.js` `setupRenderForm()` after `replaceChildren()`.
5. Prove decode (`naturalWidth > 0`), computed sizes, 200/non-401 asset GETs, favicon tags, icon-only hall chrome, and unchanged login/setup/logout.
6. Leave `ApiMiddleware.cs`, `PackageRemoval*`, Kiosk, Shell, installer, and scripts untouched.

## Technical context

| Item | Value |
| --- | --- |
| Language | Operator HTML/CSS/JS; C# Server tests net10.0; Playwright Chromium 1.49.0 |
| Primary files | `index.html`, `app.js`, new `wwwroot/operator/brand/*`, new Server tests |
| Storage | Static files only. **No EF migration.** |
| Testing | xUnit via `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "<expr>"`; full `scripts/agent/test.sh all` once at the end. Playwright collection `"server"`. First-run Playwright uses a zero-user host like `FirstRunSetupTests.ZeroUserHost` |
| Target | Linux net10 CI runs Server tests including Playwright. Windows kiosk/shell/installer jobs are Lane N |
| Constraints | Stage 1 = specs only; Stage 3 allow-list only; TDD; `<img src>` only; assets under `/operator/brand/`; zero invented Persian; zero `ApiKeyMiddleware` edits |
| Scale | 4 static files; 3 `<img>` placements; 2 favicon links; ~1 HTTP test class; ~1 Playwright test class; first-run jsdom stays green |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **BQ-1** | Lockup on `#login` and `#firstRunSetup`; 36px mark in `#appHeader` next to «سالن»; `<img src="/operator/brand/...">`; no new chrome | Markup + `setupRenderForm` insertion; no topbar/sidebar |
| **BQ-2** | Fixed light theme; light lockup + light mark + `favicon.ico` + `checkpoint-mark-small.svg` | Copy only those four files |
| **BQ-3..BQ-6** | Lane N | Do not touch Kiosk, Shell, installers |
| **BQ-7** | Lane W = web + Server tests | Fence below |
| **BQ-8** | Receipts skipped | No print work |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Stage 1 = `specs/059a-brand-logo-web/**` only | PASS |
| TDD RED→GREEN | PASS — tasks require RED first |
| Zero invented Persian | PASS — existing headings; `alt=""` |
| At most one EF migration, named after spec ID | PASS — **zero** migrations |
| Stage 1 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |
| `ApiKeyMiddleware` unchanged | PASS — planned Stage 3 also forbids it |

The repository constitution file is an unfilled template. This plan follows the Stage 1 brief, locked BQ-1..BQ-8, UI/UX brand spec, Stage 0 report, and `AGENTS.md` except where the brief overrides PR handling.

## Asset inventory (copy in Stage 3 only; byte-identical)

| Source (`/cursor/stores/bot/059-official-brand-logo/`) | Bytes | sha256 | Destination |
| --- | --- | --- | --- |
| `vector/checkpoint-lockup-stacked-light.svg` | 184300 | `0655ce81ab18aa10d75e071a2085a9cd4f741388a4c11a7ac73169f89fc99302` | `src/GameClub.Server/wwwroot/operator/brand/checkpoint-lockup-stacked-light.svg` |
| `vector/checkpoint-mark-light.svg` | 140024 | `0c365c3aef8c5ae4fdb5ab9cb0ae4f0a9fe7cf0969488618d6256cf316725a9d` | `src/GameClub.Server/wwwroot/operator/brand/checkpoint-mark-light.svg` |
| `vector/checkpoint-mark-small.svg` | 4433 | `fe615bb4417cb5de43ed6b2d93b6ade213b5a8e83eb4e67f98a6c9cd47385d7d` | `src/GameClub.Server/wwwroot/operator/brand/checkpoint-mark-small.svg` |
| `exports/favicon.ico` | 5538 | `e1a48a93152422c63b93ad4d017d98c697216e6904aa3e5d6b83c965d96847a5` | `src/GameClub.Server/wwwroot/operator/brand/favicon.ico` |

Public URLs (exact):

- `/operator/brand/checkpoint-lockup-stacked-light.svg`
- `/operator/brand/checkpoint-mark-light.svg`
- `/operator/brand/checkpoint-mark-small.svg`
- `/operator/brand/favicon.ico`

Do **not** copy dark, mono, horizontal, app-icon, or installer files.

## Design

### Serving and auth

- Keep `ServerApplication.cs:101–102` `UseDefaultFiles(); UseStaticFiles();`.
- Keep `ApiMiddleware.cs:22` `/operator` allowlist. Brand URLs start with `/operator/brand/`, so anonymous browser GETs succeed.
- Do **not** add `/favicon.ico` or `/brand` to the allowlist.
- Record: anonymous `GET /favicon.ico` remains **401**.

### Markup (`index.html`)

In `<head>`, after the viewport meta (`index.html:6`):

```html
<link rel="icon" href="/operator/brand/favicon.ico" />
<link rel="icon" href="/operator/brand/checkpoint-mark-small.svg" type="image/svg+xml" />
```

In `#login`, immediately before `<h1>ورود اپراتور</h1>` (`index.html:266`):

```html
<img id="loginBrandLockup" src="/operator/brand/checkpoint-lockup-stacked-light.svg" alt="" />
```

In `#appHeader` (`index.html:279–281`), group the mark with «سالن» so `space-between` does not split three loose children:

```html
<div id="appHeader">
  <div id="appHeaderBrand">
    <img id="appHeaderMark" src="/operator/brand/checkpoint-mark-light.svg" alt="" width="36" height="36" />
    <h1>سالن</h1>
  </div>
  <button id="logoutBtn" type="button" aria-label="خروج از حساب">خروج</button>
</div>
```

`#appHeaderBrand` is a layout wrapper only. It adds no Persian text.

CSS to add in the existing `<style>` block:

- `#loginBrandLockup, #firstRunBrandLockup { display: block; width: 220px; max-width: 100%; height: auto; }`
- `#appHeaderBrand { display: flex; align-items: center; gap: 9px; }`
- `#appHeaderMark { width: 36px; height: 36px; display: block; }`

9px gap = one quarter of the 36px mark (UI/UX §4 clear space).

**MUST NOT** paste SVG markup into HTML. Light-mark ids `cU`,`cL`,`cG`,`rim` would collide if inlined.

### First-run (`app.js`)

`setupRenderForm()` (`app.js:7386–7399`) currently:

1. hides `#login`
2. `root.replaceChildren()`
3. appends `#firstRunSetupTitle`

After `replaceChildren()` and **before** appending the title, create:

```javascript
var lockup = document.createElement("img");
lockup.id = "firstRunBrandLockup";
lockup.src = "/operator/brand/checkpoint-lockup-stacked-light.svg";
lockup.alt = "";
root.appendChild(lockup);
```

A static `<img>` inside the empty `#firstRunSetup` in `index.html` would be wiped. Do not add a lockup to `#firstRunLanOnly`.

Do not change `SETUP_COPY` strings.

### Selectors Stage 3 tests will use

| Surface | Selector | Expected `src` |
| --- | --- | --- |
| Login lockup | `#loginBrandLockup` | `/operator/brand/checkpoint-lockup-stacked-light.svg` |
| First-run lockup | `#firstRunBrandLockup` | `/operator/brand/checkpoint-lockup-stacked-light.svg` |
| Header mark | `#appHeaderMark` | `/operator/brand/checkpoint-mark-light.svg` |
| Favicon ICO | `link[rel="icon"][href="/operator/brand/favicon.ico"]` | — |
| Favicon SVG | `link[rel="icon"][href="/operator/brand/checkpoint-mark-small.svg"]` | — |
| Existing login | `#login`, `#username`, `#pin`, `#loginBtn` | unchanged |
| Existing hall | `#app`, `#appHeader`, `#logoutBtn`, `#grid .tile` | unchanged |
| Existing setup | `#firstRunSetup`, `#firstRunSetupTitle`, `#setupSubmitBtn` | unchanged |

Playwright entry URL remains `/operator/index.html` (`OperatorPanelPlaywrightHelper.cs:28`). Also open `/operator/` once to prove `UseDefaultFiles()` still shows the login lockup and favicon links.

## Stage 0 coverage (Lane W)

| Criterion / trap | Plan proof |
| --- | --- |
| TDD red-first | Phase 1 tasks write tests and record RED on `e2e7f3da` before any `src/` edit |
| Exact `/operator/brand/` paths | Inventory URLs above; tests GET those four paths |
| `<img src>` non-401 | Anonymous HTTP + Playwright request log: status 200, never 401 |
| `naturalWidth > 0` | Playwright `evaluate` on each visible brand `<img>` |
| Computed dimensions | Header mark `getBoundingClientRect` / computed style 36×36; lockup width 220 (or max-width 100% on a narrow viewport) and aspect 745∶677 ±1% |
| Favicon `<link>` tags | Playwright / HTML parse of both hrefs |
| Zero `ApiKeyMiddleware` changes | Stage 3 `git diff` excludes `ApiMiddleware.cs`; test records `/favicon.ico` still 401 |
| Zero inline `<svg>` gradient-ID collisions | Assert panel HTML/JS create `<img>` nodes; `document.querySelectorAll("#login svg, #firstRunSetup svg, #appHeader svg").length === 0` |
| `PackageRemoval*` untouched | Stage 3 `git diff -- tests/GameClub.Server.Tests/PackageRemoval*.cs` empty |
| AC-1 Login lockup | US1 Playwright |
| AC-2 Icon-only in app | US3 Playwright; no visible lockup after login |
| AC-3 No failed asset requests | Collect image/icon responses during login, first-run, hall; all 200 image types |
| AC-4 Favicon | Link tags + GET `/operator/brand/favicon.ico` bytes = inventory sha256; GET small SVG too |
| AC-5 Theme (web) | Assert light filenames only; no dark asset under `/operator/brand/` |
| AC-14 No regressions | Existing panel E2E + first-run jsdom + HTML smoke; full `scripts/agent/test.sh all` |
| Trap 1 | Assets under `/operator/brand/` |
| Trap 2 | No new topbar/sidebar/theme |
| Trap 9 | `<img src>` only |
| Trap 12 | Behavioural HTTP + Playwright, not source regex alone |

Lane N AC-6..AC-13 and MI-6..MI-13 are out of scope.

## Mutants (Lane W app/product code)

| ID | Mutant | Killer |
| --- | --- | --- |
| **MI-1** | Login renders the icon-only mark, or no image, instead of the stacked lockup | US1: `#loginBrandLockup` `src` contains `lockup-stacked-light` and `naturalWidth > 0` |
| **MI-2** | Hall header renders the lockup (wordmark) instead of the icon-only mark | US3: `#appHeaderMark` `src` is the light mark; no visible `lockup` in `#app` |
| **MI-3** | Brand asset path moved outside `/operator/` (e.g. `/brand/...`) | US4: referenced URL 401 or 404; decoded image fails |
| **MI-4** | Favicon `<link>` removed or points at a missing file | US4: both link hrefs present; GET returns 200 + sha256 |
| **MI-5** | Login lockup or header mark uses a dark variant | US1/US3: `src` filenames are the light inventory names |
| **MI-W6** | Brand SVG inlined in HTML | Trap 9 assertion: no brand `<svg>` in login/setup/header |
| **MI-W7** | First-run lockup omitted because `replaceChildren()` wiped a static tag | US2: `#firstRunBrandLockup` present after setup render |

Killers are behavioural. Do not add `Skip=`. Do not weaken existing tests.

## Stage 2 adjustments (verbatim application)

- **ADJ-W1:** After login, assert across the whole visible page (not just `#app`) that zero visible `<img>` has `src` containing `lockup`, and assert `#login` is `display:none`. Repeat after logout→login.
- **ADJ-W2:** In network monitoring, filter to `/operator/brand/` and `<img>`/icon link requests so baseline root `/favicon.ico` `401` does not cause false fails. Record whether Chromium requests `/favicon.ico`.
- **ADJ-W3:** For every visible brand image, assert `naturalWidth > 0`, aspect ratio (lockup `745:677 ±1%`, mark `1:1`), and HTTP response body `sha256`.

Locked killers: Stage 2 table **MW-1..MW-18**. Behavioural tests only.

## Test design (TDD)

New files (Stage 3):

- `tests/GameClub.Server.Tests/BrandLogoWebStaticAssetTests.cs` — anonymous GET of the four URLs; sha256; content types; `/favicon.ico` 401; HTML contains the two favicon hrefs and the login/header `<img src>` paths (HTML parse is supporting; decode is Playwright).
- `tests/GameClub.Server.Tests/BrandLogoWebE2eTests.cs` — Playwright, `[Collection("server")]`, snake_case facts:
  - `login_shows_decoded_stacked_lockup_above_heading`
  - `login_still_reaches_hall_grid_after_brand_lockup`
  - `hall_header_shows_36px_icon_only_mark_next_to_salon`
  - `hall_does_not_show_lockup_wordmark`
  - `favicon_links_resolve_under_operator_brand`
  - `brand_image_requests_are_200_not_401`
  - `first_run_setup_shows_decoded_stacked_lockup_above_title` (zero-user factory, loopback)

Use `OperatorPanelPlaywrightHelper` for login/hall. First-run cannot use the seeded factory; start a zero-user host and route Playwright like the helper.

RED command (Stage 3, before product edits):

```bash
scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~BrandLogoWeb"
```

Expected on base: FAIL (missing nodes / 404 assets).

GREEN: same filter after markup + assets. Then `scripts/agent/test.sh all`.

Also re-run `FullyQualifiedName~FirstRunSetupJs` so the jsdom selftest still sees `#firstRunSetupTitle`.

## Stage 3 file fence

**Allowed**

- `specs/059a-brand-logo-web/**`
- `src/GameClub.Server/wwwroot/operator/index.html`
- `src/GameClub.Server/wwwroot/operator/app.js`
- `src/GameClub.Server/wwwroot/operator/brand/checkpoint-lockup-stacked-light.svg`
- `src/GameClub.Server/wwwroot/operator/brand/checkpoint-mark-light.svg`
- `src/GameClub.Server/wwwroot/operator/brand/checkpoint-mark-small.svg`
- `src/GameClub.Server/wwwroot/operator/brand/favicon.ico`
- `tests/GameClub.Server.Tests/BrandLogoWebStaticAssetTests.cs` (new)
- `tests/GameClub.Server.Tests/BrandLogoWebE2eTests.cs` (new)

**Forbidden (zero touches)**

- `src/GameClub.Kiosk/**`
- `src/GameClub.Shell/**`
- `installer/**`
- `scripts/**`
- `src/GameClub.Server/Middleware/ApiMiddleware.cs`
- `tests/GameClub.Server.Tests/PackageRemovalBriefAcceptanceTests.cs`
- `tests/GameClub.Server.Tests/PackageRemovalCloseDayIncomeTests.cs`
- `tests/GameClub.Server.Tests/PackageRemovalCorrectionTests.cs`
- `tests/GameClub.Server.Tests/PackageRemovalPr37FixR1Tests.cs`
- `tests/GameClub.Server.Tests/PackageRemovalPr37FixR5Tests.cs`
- `tests/GameClub.Server.Tests/PackageRemovalRoundTests.cs`
- `src/GameClub.Server/wwwroot/operator/cp-layer.js`
- `src/GameClub.Server/wwwroot/operator/lib/signalr.min.js`

`cp-layer.js` is inside `wwwroot/operator/**` in the brief allow-list but this plan does not need it. Do not edit it.

## Project structure

```text
specs/059a-brand-logo-web/
├── spec.md
├── clarify-questions.md
├── plan.md
├── tasks.md
└── analyze.md

src/GameClub.Server/wwwroot/operator/
├── index.html          # Stage 3: favicon links, login lockup, header mark, CSS
├── app.js              # Stage 3: first-run lockup insert only
└── brand/              # Stage 3: four byte-identical assets
    ├── checkpoint-lockup-stacked-light.svg
    ├── checkpoint-mark-light.svg
    ├── checkpoint-mark-small.svg
    └── favicon.ico

tests/GameClub.Server.Tests/
├── BrandLogoWebStaticAssetTests.cs
└── BrandLogoWebE2eTests.cs
```

## Complexity tracking

No constitution violation. No new dependency. No middleware change.

## Security / optimality / side effects (Stage 3 preview)

1. **Security**: Brand files stay on the existing `/operator` static allowlist. No auth change. SVGs have no script (Stage 0). `alt=""` adds no injection surface. Do not inline SVG.
2. **Optimality**: Four static files and three `<img>` tags. No theme engine, no new chrome, no middleware edit.
3. **Side effects**: `#appHeader` flex children change (wrapper). `setupRenderForm` DOM order gains one image. Existing tests that query `#login h1` or `#appHeader h1` by tag should still work; tests that assume `#appHeader` has exactly two children could fail — none found on `e2e7f3da`. First-run jsdom looks up ids, not child index 0.
