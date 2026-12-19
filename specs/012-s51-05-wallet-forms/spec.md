# Feature Specification: S51-05 Panel wallet forms (F2, F3, F9, F15)

**Feature Branch**: `cursor/s51-05-wallet-forms` (git); SpecKit dir `specs/012-s51-05-wallet-forms`

**Created**: 2026-12-19

**Status**: Clarify locked (Q1–Q10). **Plan written** — do not tasks/implement until the coordinator writes `APPROVED: implement specs/012-s51-05-wallet-forms`.

**Input**: KERNEL-SK v1 Checkpoint v3 — S51-05 Panel wallet forms (F2, F3, F9, F15): specify + clarify + `/speckit.plan` ONLY

**Product / copy**: Artifacts English except operator-visible Persian locked in LOCK-1 / Ui/Ux v2.8 / clarify answers. Invented Persian = defect. Any new user-visible Persian sentence or copy choice is BUSINESS clarify for صادق (agent must not decide).

**Base commit**: `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9` (`main`, PR #93 / S51-04 merged; verified `git rev-parse HEAD`)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-05/criteria.md` (sha256 `7e7ec0c7d566dea26235b2309f0cb0da6b011475618de436e780f2059ce1d023`) — attached upload used in this environment; C1–C13 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only.

**Pinned Ui/Ux**: `/workspace/uiux/spec-mvp-inpage-forms.md` v2.8 (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`; local mirror `/cursor/stores/bot/handoff-in/panellock-r7-phaseb/spec-mvp-inpage-forms.md`) — F02 / F03 / F09 / F15; §4.2–4.6 field kinds; §5.4–5.8 Back / busy / toast / one-layer step swap.

**Scope source**: `/workspace/specs/pr51-restart/SPLIT-PROPOSAL.md` line 55 + bound owner rulings `O1`, `O2`, `O6`, صادق 2026-12-03 ruling («شارژ کیف بدون تایید نداریم پس در انتظار هم نداریم»), and historical defect pins `U1`, `U5`, `U6`, `SEC-U1`.

**Related (read-only)**: S51-04 `cp-layer` on this base (`specs/010-s51-04-cp-layer`); S51-03 strict money JSON (server unchanged this slice). `PackageRemoval*` untouched. Mutants deferred after `plan` / before `implement`.

---

## Goal

Replace native `window.prompt` / `window.alert` / `window.confirm` in operator panel wallet flows **F2** (wallet top-up cash/card/card-to-card), **F3** (wallet correction pick→form), **F9** (manager gift, UI `> 0` per O2), and **F15** (operator gift cap) with `cp-layer`, adding only the minimal `cp-layer.js` field/`cpPrompt`/`cpPick`/U5 primitives (and matching `.cp-*` CSS) that those flows need — zero C# server product changes, zero S51-04 regression — and update the two existing wallet idempotency Playwright tests to drive `cp-layer`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `4a944dfc1d137bb1a3319fce2b21f2e35bf42aa9`; branch `cursor/s51-05-wallet-forms` created from that SHA |
| Feature dir | **PASS** — NEW `specs/012-s51-05-wallet-forms` (next after `011-s51-09-rounding-settings` on this base) |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Criteria LOCK-1 hash | **PASS** — sha256 `7e7ec0c7d566dea26235b2309f0cb0da6b011475618de436e780f2059ce1d023` (brief pin); C1–C13 copied verbatim |
| Ui/Ux v2.8 hash | **PASS** — sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b` |
| Remote branch empty | **PASS** — `git ls-remote --heads origin cursor/s51-05-wallet-forms` empty (no push this Stage 1 run) |
| Goal already met? | **NO** — F2/F3/F9/F15 still use `window.prompt`/`alert`; `cpPrompt`/`cpPick` are no-op stubs; `cpForm` only renders `radios`/`checkbox` (see Evidence) |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** F2, F3, F9, F15 handlers migrated to `cp-layer` |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | Minimal: `money`/`number`/`text`/`textarea`/`select` fields, inline errors, `cpPrompt`, `cpPick`, U5 pick→form step/Back — zero S51-04 regression |
| `src/GameClub.Server/wwwroot/operator/index.html` | Minimal matching `.cp-*` field/list CSS only |
| `tests/GameClub.Server.Tests/Scripts/s51-05-*.mjs` + C# `NodeScriptRunner` wrappers + Playwright | Real-DOM / Chromium proof (C13); update 2 wallet idempotency E2Es |
| `specs/012-s51-05-wallet-forms/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- C# server product code (`src/GameClub.Server/**/*.cs`), `GameClub.Billing`, EF migrations, kiosk, Shell, installer, CI/workflows, `package*.json`
- Pending top-up state / «در انتظار تأیید» UI (صادق 2026-12-03)
- Other `window.prompt`/`alert`/`confirm` flows (F1, F5–F8, F10–F14, F16, F17, PC internet confirm)
- Invented Persian copy
- `PackageRemoval*`

### Hard rules for later implement (must remain true in this spec)

- **LOCK-1 C1–C13** are the GO criteria; clarify answers fill open slots only (O2 vs v2.8, empty-card copy, history machine, validation copy, gift-cap range copy, cards freshness, primitives confirmation, plus any new Qs).
- **Safe text (C4)**: dynamic values via `textContent`/`createTextNode` only — zero `innerHTML` interpolation.
- **Every server-request flow uses layer `onSubmit` busy + in-layer error** (Ui/Ux §8.2 / S51-04 chrome).
- **R2a TDD**: behaviour proven on real DOM / Chromium; regex or source-text checks never count (C13).
- **Invented Persian = defect.**

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-05/criteria.md` sha256 `7e7ec0c7d566dea26235b2309f0cb0da6b011475618de436e780f2059ce1d023`

- **C1 (No native dialogs in F2/F3/F9/F15; `cp-layer` chrome):**
  F2, F3, F9, and F15 never call `window.prompt`, `window.alert`, or `window.confirm`. Each opens in `cp-layer` respecting S51-04 chrome (`< 600 px` bottom sheet, `>= 600 px` dialog, `390 px`-safe with no horizontal overflow, single active layer, single keydown listener, focus trap & opener focus restore).

- **C2 (Shared `money` / `number` / `text` / `textarea` / `select` field contract):**
  - `money` fields render `<input type="text" inputmode="numeric" dir="ltr" autocomplete="off">` with `تومان` suffix and validate via `cpParseMoney` (reject-only, no live sanitization/rewrite; accepts ASCII/Persian/Arabic-Indic digits and valid thousands grouping; rejects non-digits, malformed grouping, leading zero on multi-digit numbers, `> 15` digits, and `0` when `positive: true`).
  - `number` fields render `<input type="text" inputmode="numeric" dir="ltr" autocomplete="off">` (with optional suffix e.g. `٪`) and validate via `cpParseInt` (reject-only, no thousands separators, `<= 15` digits) plus flow bounds.
  - Validation runs on primary submit; the first error per invalid field renders inline below that field with `aria-invalid="true"` and `aria-describedby`, focuses the first invalid field, and sends **zero** HTTP requests.
  - Sample defaults are removed (F2 amount and F9 gift start empty; F3 and F15 prefill with live server values).

- **C3 (Strict primitive JSON numbers — anti-U1 & S51-03):**
  Every money and integer field in F2, F3, F9, and F15 request bodies is serialized as a JS primitive integer (`typeof v === "number" && Number.isInteger(v)`), never a string, wrapped object (e.g. `{ value }`), `NaN`, or `null`. In F2, an empty optional gift field sends `giftToman: 0` (number).

- **C4 (Busy guard, in-layer server error, and XSS-safe rendering — anti-SEC-U1):**
  - While a submit is in flight, primary, cancel, close (`×`), and Back controls are disabled (`busy` state), preventing double submission.
  - On server error (4xx/5xx) or timeout, the layer stays open with user input intact and displays the error inside the layer.
  - All dynamic values (customer name, `destinationCardId`, `cpPick` row text, dates, amounts, server error text) are inserted via `textContent`/`createTextNode` only — zero `innerHTML` interpolation.

- **C5 (Cancel / close / Back sends zero mutating requests):**
  Closing F2, F3 (Step 1 or Step 2), F9, or F15 via Cancel, `×`, scrim, Escape, or browser Back sends **zero** `POST`/`PUT` requests and resets draft state (`resetWalletTopUpForm` / `resetWalletCorrectForm`) where applicable.

- **C6 (F2 — Wallet top-up `walletTopUp`):**
  - When no customer is linked, the sheet does not open and `showError("عضوی پیوسته نیست.")` runs.
  - Title equals the clicked button label (`شارژ نقدی کیف پول`, `شارژ کارتخوان`, or `شارژ کارت‌به‌کارت`); body shows the linked customer's name (safe text).
  - Fields:
    1. `مبلغ شارژ (تومان)` (`money`, required, `positive: true`, initially empty).
    2. `اعتبار هدیه (تومان)` (`money`, optional, helper `خالی = ۰`; empty submits `giftToman: 0` per **O1**).
    3. `CardToCard` only: `کارت مقصد` (`select` populated from `destinationCards`, first card preselected, required per **O6**). If `destinationCards` is empty, submission is blocked (cannot POST without `destinationCardId`) and an empty-state message is shown.
    4. `CardToCard` only: `ارجاع` (`text`, optional; omitted/`undefined` when blank).
  - Submit button: `ثبت شارژ`.
  - **صادق 12-03 ruling:** no pending top-up state, toggle, or «در انتظار تأیید» UI wording is added in F2.
  - Sends `POST /api/operator/members/customers/${linked.id}/wallet/top-up` with `{ method, amountToman, giftToman, commandId }` (+ `destinationCardId` and optional `reference` for `CardToCard`).
  - Preserves draft-key idempotency (`buildWalletTopUpDraftKey` + `ensureWalletTopUpCommandIdForDraft` + `walletTopUpCommandId`/`walletC2cCommandId`): retrying the same draft after a failure (e.g. 503) reuses the exact same `commandId`; changing draft inputs generates a new `commandId`.
  - Preserves `walletTopUpInFlight` and `setWalletTopUpButtonsDisabled`. On success: `renderCustomerChip(linked)` + `resetWalletTopUpForm()`, no toast.

- **C7 (F3 — Wallet correction Step 1 `cpPick`):**
  - When no customer is linked, the sheet does not open and `showError("عضوی پیوسته نیست.")` runs.
  - Calls `GET /api/operator/members/customers/${linked.id}/wallet/top-ups`.
  - If empty: sheet does not open; shows `cpToast` Info `"شارژ قابل اصلاحی نیست."`.
  - Otherwise opens `cpPick` titled `"اصلاح شارژ (موقت)"`, prompt `"شارژی را که می‌خواهید اصلاح کنید انتخاب کنید."`, rows ordered newest-first (`atUtc` descending).
  - Each row renders Persian method (`Cash` → `نقد`, `CardReader` → `کارتخوان`, `CardToCard` → `کارت‌به‌کارت`), subtitle `"{تاریخ و ساعت تهران} · هدیه {gift} تومان"` (`Asia/Tehran`, `fa-IR`), and trailing `"{amount} تومان"`. Raw `topUpGroupId` GUID is never displayed.

- **C8 (F3 — Wallet correction Step 2 `cpForm`):**
  - Selecting a row transitions to Step 2 titled `"اصلاح شارژ (موقت)"`, subtitle `"{روش} · {مبلغ فعلی} تومان + هدیه {هدیهٔ فعلی} تومان"`.
  - Fields:
    1. `مبلغ پرداختی درست (تومان)` (`money`, required, `>= 0` — zero allowed, prefilled with `row.currentAmountToman`).
    2. `هدیه درست (تومان)` (`money`, required, `>= 0` — zero allowed, prefilled with `row.currentGiftToman ?? 0`).
    3. `توضیح` (`textarea`, required; empty/whitespace inline error `"توضیح الزامی است."`).
  - Submit button: `ثبت اصلاح`.
  - Sends `POST /api/operator/members/wallet/top-ups/${row.topUpGroupId}/correct` with `{ newAmountToman, newGiftToman, description: trimmed, commandId }`.
  - Preserves draft-key idempotency (`ensureWalletCorrectCommandIdForDraft`): retrying the same draft after 503 reuses the exact same `commandId`; disables `#walletCorrectBtn` while in-flight.
  - On success: `renderCustomerChip(linked)`, `cpToast` Success `"اصلاح ثبت شد."`, and `resetWalletCorrectForm()`.

- **C9 (F3 — U5 / U6 pick→form Back & history contract in real Chromium):**
  - Opening Step 1 pushes at most one history entry (matching S51-04).
  - From Step 2, clicking the in-layer Back button OR pressing browser/phone Back returns cleanly to Step 1 (`cpPick`) without leaving `/operator/` and without double-popping history (anti-**U5**).
  - Exiting F3 from Step 1 or Step 2 via `×`, scrim, Escape, Cancel, Back, or successful submit leaves **zero dead history entries** (anti-**U6**: one subsequent browser Back navigates away to the prior entry, never swallowed as a no-op) and never leaves `/operator/` during layer close.
  - Back pressed while Step 2 is `busy` does not close the layer, does not leave `/operator/`, and leaves zero dead entries after `busy` finishes.

- **C10 (F9 — Manager gift `mgrGiftBtn`):**
  - When no customer is linked, the sheet does not open and `showError("عضو پیوسته نیست.")` runs.
  - Opens single-field `cpPrompt`/`cpForm` titled `"اعتبار هدیه"`, field `هدیه (تومان)` (`money`, required, **`positive: true` / `> 0` per owner ruling O2**, overriding spec v2.8 line 721; initially empty), submit button `"ثبت هدیه"`.
  - Rejects empty, malformed, leading zero, `> 15` digits, and `0` inline with zero HTTP requests.
  - Cancel sends zero HTTP requests.
  - Submit sends `POST /api/operator/members/customers/${linked.id}/wallet/gift` with `{ giftToman: <positive integer number> }`, then calls `await refreshWalletBalance()` (no toast).

- **C11 (F15 — Operator gift cap `mgrGiftCapBtn`):**
  - Calls `GET /api/operator/members/settings/operator-gift-cap`, then opens `cpForm` titled `"سقف هدیه اپراتور (موقت)"`.
  - Fields prefilled with `cur.maxToman ?? 0` and `cur.maxPercent ?? 0`:
    1. `سقف مبلغ هدیه (تومان)` (`money`, required, `>= 0` — zero allowed).
    2. `سقف درصد هدیه` (`number` with suffix `٪`, required, integer `0..100` — rejects `< 0`, `> 100`, separators, decimals, non-digits).
  - Submit button: `ذخیره`.
  - Cancel sends zero `PUT` requests.
  - Submit sends `PUT /api/operator/members/settings/operator-gift-cap` with `{ maxToman: <integer number>, maxPercent: <integer number> }`, then shows `cpToast` Success `"سقف هدیه ذخیره شد."`.

- **C12 (Scope guard — Track P only):**
  - Zero edits to C# server product code (`src/GameClub.Server/**/*.cs`), `GameClub.Billing`, EF migrations, kiosk, Shell, CI/workflows, or `package*.json`.
  - In `wwwroot/operator/app.js`, only F2, F3, F9, and F15 handlers are migrated; all other `window.prompt`/`window.alert` flows (F1, F5–F8, F10–F14, F16, F17) remain untouched.
  - Edits to `wwwroot/operator/cp-layer.js` (and minimal `.cp-*` field/list CSS in `wwwroot/operator/index.html`) are strictly limited to what F2/F3/F9/F15 need (`money`/`number`/`text`/`textarea`/`select` fields, inline errors, `cpPrompt`, `cpPick`, and U5 pick→form step/Back), with zero regression to S51-04 contracts.

- **C13 (Test proof):**
  - Real-DOM jsdom submit-level selftests (`tests/GameClub.Server.Tests/Scripts/s51-05-*.mjs`, wired via xUnit `NodeScriptRunner`) proving every flow (F2 Cash/CardReader/CardToCard/empty cards, F3 empty/pick/form/Back/submit, F9, F15): actual input + submit, exact method/URL/JSON body with `typeof === "number"` integers, zero requests on cancel or validation error, inline errors, busy guard + in-layer server error recovery, `commandId` reuse on 503 retry, and XSS safe text.
  - Real-Chromium Playwright E2E tests pinning C9 (U5/U6 pick→form Back/history on all exit paths + busy+Back), plus updating the 2 existing `OperatorPanelE2eTests.cs` wallet idempotency E2E tests to drive `cp-layer` with zero `page.Dialog` usage.
  - Zero regex/source-text proof tests; zero `Skip =`; all existing S51-04 tests stay green.

Out of scope (criteria footer / hard scope): pending top-up UI; other prompt/alert flows; C# server product; Billing; kiosk/Shell/CI/installer; `package*.json`; mutants locked after plan and before implement (not this run).

---

## DONE LIST

| ID | Maps to |
| --- | --- |
| D1 | C1 |
| D2 | C2 |
| D3 | C3 |
| D4 | C4 |
| D5 | C5 |
| D6 | C6 |
| D7 | C7 |
| D8 | C8 |
| D9 | C9 |
| D10 | C10 |
| D11 | C11 |
| D12 | C12 |
| D13 | C13 |

---

## Evidence from main (`4a944dfc`) — confirmed file:line

Inspected on this checkout (`app.js` 4174 lines; `cp-layer.js` 1026 lines; `index.html` 316 lines; `OperatorPanelE2eTests.cs` 1976 lines).

### 1.1 F2 / F3 / F9 / F15 in `app.js` & `index.html`

| Flow | Evidence |
| --- | --- |
| F2 `walletTopUp` | `app.js:427–490` — 4× `window.prompt` (`:433`, `:444`, `:453`, `:472`); POST `…/wallet/top-up`; draft helpers `:12–16`, `:36–64`; in-flight `:474–498`; buttons `#walletTopUpCash`/`Card`/`C2c` `:501–518`; `index.html:135–137` |
| F2 no-linked | `showError("عضوی پیوسته نیست.")` `:430` |
| F2 defaults today | amount prompt default `"50000"` `:433`; gift default `""` `:444` |
| F2 destination cards | init `GET /api/operator/destination-cards` → `destinationCards` `:773`; C2C prompt uses `destinationCards[0]?.id` `:453` |
| F2 post-success | `renderCustomerChip` + `resetWalletTopUpForm()`, no toast `:484–485` |
| F3 `walletCorrectTopUp` | `app.js:520–601` — empty `window.alert("شارژ قابل اصلاحی نیست (موقت)")` `:528`; 4× prompt `:535`, `:547`, `:552`, `:557` (raw GUID in pick lines `:531–534`); POST `…/correct`; success `window.alert("اصلاح ثبت شد (موقت)")` `:587`; button `#walletCorrectBtn` `:596–601`; `index.html:138` |
| F3 draft | `ensureWalletCorrectCommandIdForDraft` / `resetWalletCorrectForm` `:14`, `:17`, `:51–54`, `:66–71` |
| F9 manager gift | `app.js:1635–1642` — `window.prompt("هدیه", "10000")` `:1640`; **bug**: cancel → `Number(null)===0` still POSTs; `#mgrGiftBtn` `index.html:214`; no-linked `showError("عضو پیوسته نیست.")` `:1637` |
| F15 gift cap | `app.js:1816–1824` — GET then 2× prompt `:1818–1819`; **bug**: cancel still PUTs `{0,0}`; `#mgrGiftCapBtn` `index.html:220` |
| Other prompts untouched | Still present for F1/F5–F8/F10–F14/F16/F17 etc. (e.g. `:243`, `:1410`, `:1522`, `:1615`, `:1760+`, `:1845`) — C12 leaves them |

### 1.2 `cp-layer.js` gap (justifies minimal primitives)

| Piece | Evidence |
| --- | --- |
| Parsers present | `cpParseMoney` `:77–100`; `cpParseInt` `:102–116` |
| `cpForm` field kinds | **Only** `radios` `:783–815` and `checkbox` `:816–828` — no `money`/`number`/`text`/`textarea`/`select` |
| `cpPrompt` / `cpPick` | **Stubs** return `Promise.resolve(null)` `:940–945` |
| Chrome already shipped | `cpConfirm` / `cpAlert` / `cpToast`; history/`popstate` busy re-push (S51-04 Q5); export map `:987–999` |
| CSS today | `index.html:48–101` — scrim/panel/header/footer/radio/toast; **no** `.cp-field` / input suffix / pick-list / inline-error styles yet |

### 1.3 Server contracts (read-only; zero server edits this slice)

| Route | Evidence |
| --- | --- |
| TopUp | `Controllers/OperatorMemberControllers.cs:19–37` (`TopUpRequest` + POST); `OperatorMemberServices.cs:117–131` parse (`giftToman` Undefined → `0L`); positivity `amountToman <= 0` → 400 `:147–150`; `commandId` required via `EnsureCommandIdPresent` `:144` |
| ListCorrectableTopUps | Controller GET `:52–54`; service `OperatorMemberWalletGiftCorrection.cs:170–207` — returns `topUpGroupId`, `atUtc`, `method`, `currentAmountToman`, `currentGiftToman`, `actorUserId`; ordered `atUtc` descending `:206` |
| CorrectTopUp | Controller `:56–66`; service `:211–224` — `newAmountToman`/`newGiftToman` via `ParseMoney` (`>= 0`); `description` required non-whitespace `:213–216`; `commandId` optional |
| Gift | Controller `:86–93`; service `IssueGiftAsync` `:438–449` — rejects `< 0` only (server unchanged; **O2** is UI `> 0`) |
| OperatorGiftCap | Controller GET/PUT `:41–50`; service `:76–107` — `maxToman` `ParseMoney` `>= 0`; `maxPercent` int `0..100` |
| Destination cards | `GET /api/operator/destination-cards` — `DestinationCardService.ListAsync` (`OperatorAuthService.cs:354–355`); entity `Id` + `Label` (`Entities.cs:397–404`) |

### 1.4 Tests interacting with F2/F3

| Test | Evidence |
| --- | --- |
| Top-up idempotency | `OperatorPanelE2eTests.cs:961–1050` — `page.Dialog` prompt handler `:984–990`; asserts 503 → retry same `commandId` |
| Correction idempotency | `OperatorPanelE2eTests.cs:1053–1177` — prompt handler `:1088–1112` + alert `:1156–1162`; same `commandId` assert |
| S51-04 must stay green | `S51_04_CpLayerJsTests.cs`, `S51_04_HelpersJsTests.cs`, `S51_04_CpLayerHistoryE2eTests.cs` + `Scripts/s51-04-*.mjs` |

### 1.5 Ui/Ux v2.8 conflicts locked into clarify

| Topic | Pin |
| --- | --- |
| F09 allows `0` | v2.8 §9 F09 line ~721 («صفر رد نمی‌شود») vs owner **O2** `> 0` → **Q1** |
| F02 empty `destinationCards` | O6 requires card; v2.8 §9 F02 gives no empty-list Persian → **Q2** |
| F02 validation copy | §4.2 standardized money errors vs §9 F02 legacy «مبلغ نامعتبر است.» / «هدیه نامعتبر است.» → **Q5** |
| F03 step history | §5.8: swap content in **same** sheet + Back to step 1; C9 must hold in Chromium → **Q4** |
| F15 `maxPercent > 100` | No exact Persian in F15 section; nearby F14 «درصد باید بین ۰ و ۱۰۰ باشد.» → **Q6** |

---

## User scenarios (specify; acceptance locked by C1–C13)

### US1 — Shared field primitives + chrome (P1)

Operator opens F2/F3/F9/F15 sheets with `money`/`number`/`text`/`textarea`/`select` fields, inline errors, busy, cancel, and safe text per C1–C5 / C12.

**Independent test**: jsdom loads shipped `cp-layer.js`; field render + validate + busy without product APIs; S51-04 selftests still green.

### US2 — F2 wallet top-up (P1)

Cash / CardReader / CardToCard top-up via `cpForm`; no native dialogs; JSON integers; draft `commandId` reuse; empty cards blocked (C6).

**Independent test**: submit-level request asserts + empty-cards + cancel zero-request; updated E2E idempotency test without `page.Dialog`.

### US3 — F3 correction pick→form + Back (P1)

Empty → toast; else `cpPick` → `cpForm`; U5/U6 history on all exits + busy+Back (C7–C9).

**Independent test**: jsdom pick/form/Back; Playwright Chromium history matrix; updated correction E2E.

### US4 — F9 manager gift + F15 gift cap (P1)

F9 positive-only gift; F15 prefilled cap form + success toast; cancel never mutates (C10–C11).

**Independent test**: submit-level body typeof-number; cancel/validation zero requests; XSS on dynamic names/errors.

---

## Clarifications

Source: `/workspace/briefs/s51-05/clarify-answers.md` sha256 `d9b1dc9baf04807cd0ca753d7063dc1f540c4863ad7e1a4e860d86038670974d` (LOCKED 2026-12-19 06:27 Tehran, `ask-sdtee6`). Recorded **verbatim** below. Agent must not alter wording.

### Q1 (BUSINESS, صادق O2) — O2 vs Ui/Ux v2.8 line 721 for F9 manager gift

**A)** O2 wins (`> 0` / `positive: true`). F9 rejects `0` inline using the standardized §4.2 positive-integer error (`«مبلغ باید عدد صحیح مثبت باشد.»`) with zero HTTP requests. Server unchanged.

### Q2 (BUSINESS, Ui/Ux per صادق's «از ui ux بپرس» ruling) — F2 CardToCard empty `destinationCards` Persian copy & footer

**B)** Empty-state text: `«کارت مقصدی تعریف نشده است.»`. Primary button `«ثبت شارژ»` remains visible and **disabled**; `«انصراف»` enabled (matches F04 line 645); zero POST requests.

### Q3 (TECHNICAL, بن) — `cp-layer.js` + `index.html` CSS primitives scope

**A)** Pre-approved minimal set only: `money` / `number` / `text` / `textarea` / `select` fields, per-field inline errors (`aria-invalid="true"` / `aria-describedby`), real `cpPrompt`, real `cpPick`, U5 pick→form step/Back inside one active layer, and strictly matching `.cp-*` CSS in `index.html`. Zero unused FieldSpec kinds and zero S51-04 regression.

### Q4 (TECHNICAL, بن) — F3 U5/U6 history state machine

**A)** Single-entry content swap (Ui/Ux v2.8 §5.8): one history entry for the entire F3 layer; Step 2 Back button or browser/phone `popstate` restores Step 1 content and keeps/re-pushes that single entry; close/success removes it cleanly with zero dead entries on every exit path and safe busy+Back handling, verified in real Chromium.

### Q5 (TECHNICAL / Ui/Ux v2.8 §4.2, بن) — Money validation inline copy across F2/F3/F9/F15

**A)** Use Ui/Ux v2.8 §4.2 standardized `cpParseMoney` inline error strings uniformly across all money fields in F2, F3, F9, and F15 (optional empty F2 gift has no error and sends `giftToman: 0`).

### Q6 (BUSINESS, Ui/Ux) — F15 `maxPercent` out-of-range `< 0` / `> 100` inline error

**B)** `«درصد باید بین ۰ و ۱۰۰ باشد.»` (matches v2.8 F14 line 917 verbatim, with Persian digits `۰` and `۱۰۰`).

### Q7 (TECHNICAL, بن) — F2 `destinationCards` freshness

**A)** Init-loaded `destinationCards` only (matching `main` today); no extra GET on F2 open.

### Q8 (TECHNICAL / Ui/Ux v2.8 §9 F02/F05 ت‌۳, بن) — Destination-card `<select>` option visible text

**A)** Option visible text and value are card `id` (`dir="ltr"`), matching v2.8 ت‌۳.

### Q9 (TECHNICAL, بن) — F3 / F15 pre-open GET failure handling

**A)** Keep today's `api()` / `showError` behaviour: on pre-open GET failure, do not open the layer, page-level `#error` remains, and send zero mutating requests.

### Q10 (BUSINESS, Ui/Ux) — F15 `maxPercent` empty / format / too-long inline errors

**A)** Exact v2.8 §4.3 + F14 set:

- Empty: `«درصد را وارد کنید.»` (F14 line 916)
- Format: `«عدد درست نیست؛ فقط رقم بنویسید.»` (`cp.err.number.format`, §4.3 line 298)
- Too long (> 15 digits): `«عدد نباید بیشتر از ۱۵ رقم باشد.»` (`cp.err.number.tooLong`, §4.3 line 299)
- Range (`< 0` / `> 100`): Q6 (`«درصد باید بین ۰ و ۱۰۰ باشد.»`).

---

## Assumptions (non-criteria; superseded by clarify answers above)

- S51-04 chrome contracts (600 px breakpoint, focus trap, one keydown listener, busy re-push, toast lifetimes) remain as merged on `4a944dfc` and are not reopened here.
- Server money/gift/cap routes stay byte-compatible; this slice only changes operator wwwroot + tests.
- All operator-visible Persian for this slice is either locked inside C6–C11 or recorded in § Clarifications (Q1–Q10); inventing further copy is a defect.
