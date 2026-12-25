# Tasks: Operator web panel official brand logo (`059a-brand-logo-web`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/brand-logo-web`  
**Status**: Stage 3 implement after `APPROVED: implement specs/059a-brand-logo-web`. Apply ADJ-W1..ADJ-W3 and kill MW-1..MW-18.  
**Rule**: TDD RED→GREEN. BQ-1..BQ-8. Zero invented Persian. Zero `ApiKeyMiddleware` change. `PackageRemoval*` untouched. Assets only under `/operator/brand/`. `<img src>` only. **No EF migration.**

**Files (Stage 3 allow-list)**: see `plan.md` Stage 3 file fence.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/059a-brand-logo-web` before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list; working tree has no out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** and BQ-1..BQ-8 still hold
- [ ] T003 [P] Confirm base ancestry `e2e7f3da` or rebase onto latest `main` before Stage 3 product edits
- [ ] T004 [P] Re-hash the four source assets; abort if any sha256 differs from `plan.md` inventory

**Checkpoint**: Implement unlocked. No product code until T000.

---

## Phase 1 — RED tests first

> Write these tests FIRST. They MUST FAIL on base `e2e7f3da` (no brand files, no lockup, no favicon links, no header mark).

- [ ] T010 [P] [US4] Anonymous GET `/operator/brand/checkpoint-lockup-stacked-light.svg` returns 200, `image/svg+xml`, sha256 `0655ce81ab18aa10d75e071a2085a9cd4f741388a4c11a7ac73169f89fc99302`, not 401 (FR-001, FR-007, AC-3, MI-3) — `tests/GameClub.Server.Tests/BrandLogoWebStaticAssetTests.cs`
- [ ] T011 [P] [US4] Anonymous GET `/operator/brand/checkpoint-mark-light.svg` returns 200, `image/svg+xml`, sha256 `0c365c3aef8c5ae4fdb5ab9cb0ae4f0a9fe7cf0969488618d6256cf316725a9d` (FR-001, FR-007)
- [ ] T012 [P] [US4] Anonymous GET `/operator/brand/checkpoint-mark-small.svg` returns 200, `image/svg+xml`, sha256 `fe615bb4417cb5de43ed6b2d93b6ade213b5a8e83eb4e67f98a6c9cd47385d7d` (FR-001, FR-006, FR-007, AC-4)
- [ ] T013 [P] [US4] Anonymous GET `/operator/brand/favicon.ico` returns 200, image content type, sha256 `e1a48a93152422c63b93ad4d017d98c697216e6904aa3e5d6b83c965d96847a5` (FR-006, FR-007, AC-4, MI-4)
- [ ] T014 [P] [US4] Anonymous GET `/favicon.ico` remains 401; `ApiMiddleware.cs` is not edited (FR-013, AC-3)
- [ ] T015 [P] [US4] `/operator/index.html` declares both favicon `<link rel="icon">` hrefs under `/operator/brand/` (FR-006, AC-4, MI-4)
- [ ] T016 [P] [US1] Playwright: logged-out `/operator/index.html` shows `#loginBrandLockup` above `ورود اپراتور`, `src` is the stacked light lockup, `naturalWidth > 0`, aspect 745∶677 ±1%, computed width 220px (or max-width 100%), no broken image (FR-002, FR-008, AC-1, MI-1, MI-5) — `tests/GameClub.Server.Tests/BrandLogoWebE2eTests.cs`
- [ ] T017 [US1] Playwright: login with `#username` / `#pin` / `#loginBtn` still reaches `#grid .tile` (FR-009, SC-001, AC-14)
- [ ] T018 [P] [US3] Playwright: after login, `#appHeaderMark` is next to `سالن`, `src` is `/operator/brand/checkpoint-mark-light.svg`, computed 36×36, `naturalWidth > 0` (FR-004, FR-008, AC-2, MI-2, MI-5)
- [ ] T019 [US3] Playwright: after login, hall chrome shows no visible lockup; `#logoutBtn` still works (FR-017, AC-2, MI-2)
- [ ] T020 [P] [US2] Playwright zero-user loopback: `#firstRunSetup:not(.hidden)` shows `#firstRunBrandLockup` above `#firstRunSetupTitle`, decoded stacked light lockup; title text unchanged (FR-003, FR-009, AC-1, MI-W7)
- [ ] T021 [P] [US4] Playwright: during login, first-run, and hall use, every brand image/icon response is 200 with an image type; zero 401/404 (FR-007, AC-3, MI-3)
- [ ] T022 [P] [US1] Playwright: `#login`, `#firstRunSetup`, and `#appHeader` contain zero brand `<svg>` nodes (FR-005, trap 9, MI-W6)
- [ ] T023 [P] [US4] `/operator/brand/` contains only the four inventory filenames; no `*-dark.svg` (FR-015, AC-5 web)
- [ ] T024 Run `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~BrandLogoWeb"` on base and record RED
- [ ] T025 Ban `Skip=`, source-regex as the only mutant killer, and naked sleep synchronizers in the new tests (FR-018)

**Checkpoint**: New tests exist and are RED on base. No product GREEN yet.

---

## Phase 2 — GREEN assets and markup

- [ ] T030 [US4] Create `src/GameClub.Server/wwwroot/operator/brand/` and copy the four inventory files byte-identical (FR-001). Verify sha256 after copy
- [ ] T031 [US4] Add the two favicon `<link>` tags in `index.html` `<head>` with exact `/operator/brand/` hrefs (FR-006)
- [ ] T032 [US1] Insert `#loginBrandLockup` immediately above `<h1>ورود اپراتور</h1>` as `<img src="/operator/brand/checkpoint-lockup-stacked-light.svg" alt="">` (FR-002, FR-010)
- [ ] T033 [US3] Wrap mark + `سالن` in `#appHeaderBrand`; add `#appHeaderMark` 36×36 `<img src="/operator/brand/checkpoint-mark-light.svg" alt="">`; keep `#logoutBtn` (FR-004, FR-011)
- [ ] T034 [US1] Add CSS: lockup width 220px / height auto / max-width 100%; header mark 36×36; `#appHeaderBrand` gap 9px (FR-008, FR-012)
- [ ] T035 [US2] In `app.js` `setupRenderForm()`, after `replaceChildren()` and before the title, append `#firstRunBrandLockup` `<img src="/operator/brand/checkpoint-lockup-stacked-light.svg">` with `alt=""` (FR-003, FR-010, MI-W7)
- [ ] T036 Confirm no inline brand `<svg>` was added to `index.html` or `app.js` (FR-005)
- [ ] T037 Confirm `ApiMiddleware.cs`, `scripts/**`, `installer/**`, Kiosk, Shell, and `PackageRemoval*` are unmodified (FR-013, FR-014)

**Checkpoint**: Product markup and assets exist. Tests not yet claimed green.

---

## Phase 3 — GREEN proof and regression

- [ ] T040 Run `--filter "FullyQualifiedName~BrandLogoWeb"` and confirm GREEN
- [ ] T041 [P] Run `--filter "FullyQualifiedName~FirstRunSetupJs"` and confirm the jsdom selftest still passes (AC-14)
- [ ] T042 [P] Run existing operator panel Playwright / HTML smoke filters used by CI for `/operator/index.html` (`سالن`, login) (AC-14, SC-006)
- [ ] T043 Open `/operator/` (default document) in Playwright and confirm login lockup + favicon links still resolve (UseDefaultFiles / Shell `PanelUrl`)
- [ ] T044 `git diff --stat` shows only Stage 3 allow-list paths; `PackageRemoval*` diff empty; `ApiMiddleware.cs` diff empty
- [ ] T045 Run `scripts/agent/test.sh all` once
- [ ] T046 Confirm zero new Persian user-visible strings versus `spec.md` FR-009 / FR-010

**Checkpoint**: Lane W acceptance is green. Lane N remains untouched.

---

## Phase 4 — Stage 0 criterion checklist (must all be tasked)

- [ ] T050 TDD red-first recorded (T024) then green (T040)
- [ ] T051 Exact `/operator/brand/` paths used in markup, links, and tests (T010–T013, T031–T035)
- [ ] T052 `<img src>` non-401 verification (T010–T013, T021)
- [ ] T053 `naturalWidth > 0` on login lockup, first-run lockup, and header mark (T016, T018, T020)
- [ ] T054 Computed dimensions: lockup aspect + 220px; mark 36×36 (T016, T018)
- [ ] T055 Favicon `<link>` tags (T015, T031)
- [ ] T056 Zero `ApiKeyMiddleware` changes (T014, T037, T044)
- [ ] T057 Zero inline `<svg>` gradient-ID collisions (T022, T036)
- [ ] T058 `PackageRemoval*` untouched (T037, T044)
- [ ] T059 AC-1, AC-2, AC-3, AC-4, AC-5 (web light files), AC-14 mapped and green

---

## Dependencies

- T000 blocks every later task
- T010–T025 block T030–T037
- T030–T037 block T040–T046
- T040–T046 block T050–T059

## Parallel opportunities

- T010–T016, T018, T020–T023 can be written in parallel (same new test files: coordinate per file)
- T041 and T042 can run in parallel after GREEN

## Implementation strategy

1. Finish Phase 0
2. Write RED tests (Phase 1) and record failure on `e2e7f3da`
3. Copy assets and apply minimal HTML/CSS/JS (Phase 2)
4. Prove GREEN, fence, and full test run (Phase 3–4)
5. Stop. Do not start Lane N work
