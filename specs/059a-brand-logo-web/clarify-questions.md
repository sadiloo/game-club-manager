# /speckit.clarify — 059a-brand-logo-web (**RESOLVED**)

**Feature dir**: `specs/059a-brand-logo-web`  
**Spec**: `spec.md` § Clarifications — `BQ-1`..`BQ-8` recorded verbatim.  
**Round**: clarify complete. This file remains the question roster. Answers are recorded verbatim in `spec.md`.  
**Lock**: Stage 1 brief BQ-1..BQ-8 plus UI/UX spec sha256 `658f17e1664a78791751082e95e2334a451d62f74ff5d6a4caf92e27fc0131ce` and Stage 0 report sha256 `5546b09ec4bcee0cf72ef107e87f2638e3fa9e33c551baa4da9d03a721861b5e`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

No remaining `BUSINESS` or `PERSIAN UI COPY` ambiguity. Placement, theme, lanes, and receipts are locked. Existing headings stay. Brand images use `alt=""` so no new Persian sentence is required.

---

## Locked BQ-1..BQ-8 (verbatim)

- **BQ-1 (Web panel):** `#login` & `#firstRunSetup` = stacked full lockup above heading; `#appHeader` (next to «سالن») = icon-only mark at `36px` (no new topbar/sidebar). Render via `<img src="/operator/brand/...">` (NOT inline `<svg>`, to avoid gradient `id` collisions and stay inside `/operator/` so `ApiKeyMiddleware` never returns `401`).
- **BQ-2 (Web theme):** Current web panel is fixed light theme -> use `light` variants (`checkpoint-lockup-stacked-light.svg`, `checkpoint-mark-light.svg`), plus `favicon.ico` & `checkpoint-mark-small.svg` under `/operator/brand/`.
- **BQ-3..BQ-6:** Belong to parallel Lane N (`059b-brand-logo-windows`) — explicitly out of scope for Lane W.
- **BQ-7 (2 Zero-Overlap Parallel Lanes):** Lane W (`059a-brand-logo-web`, `cursor/brand-logo-web`) is strictly web panel + Server tests; Lane N (`059b-brand-logo-windows`, `cursor/brand-logo-windows`) is strictly Kiosk + Shell + Installers.
- **BQ-8 (Receipts):** Explicitly out of scope / skipped (no receipt code in `src`, post-MVP).

---

## BUSINESS

None open. Stage 0 §4 BQ-1, BQ-2, BQ-7, and BQ-8 are closed by the locked decisions above. Stage 0 BQ-3..BQ-6 are Lane N.

---

## PERSIAN UI COPY

None open. Stage 3 MUST keep existing headings (`ورود اپراتور`, `سالن`, `تنظیمات اولیهٔ حساب‌ها و رمزها`) and MUST NOT add a new Persian sentence. Decorative `alt=""` is specified in FR-010.

---

## Closed without a new question

| Topic | Why closed |
| --- | --- |
| Web topbar / sidebar in UI/UX §5 | BQ-1: use existing `#appHeader`; no new chrome |
| First-run lockup | BQ-1 names `#firstRunSetup` |
| Light vs dark files | BQ-2: fixed light panel |
| Favicon path / 401 | BQ-1 + Stage 0 trap 1: `/operator/brand/`; no middleware change |
| Inline SVG | BQ-1: `<img src>` only |
| Receipts | BQ-8 skip |
| Kiosk / Shell / installers | BQ-3..BQ-7 Lane N |
| LAN-only `#firstRunLanOnly` | BQ-1 names only `#login` and `#firstRunSetup` |
| Lockup CSS width 220px, 9px header clear space, `alt=""` | Technical defaults in `spec.md` Assumptions A1–A2 and FR-010 / FR-012; not business or new Persian copy |
