# Feature Specification: S51-04 cp-layer + Back/history + non-money flows

**Feature Branch**: `cursor/s51-04-cp-layer` (git); SpecKit dir `specs/010-s51-04-cp-layer`

**Created**: 2026-12-18

**Status**: Draft — specify + clarify answers recorded; plan done (see `plan.md`). Do not tasks/implement until the coordinator writes `APPROVED: implement specs/010-s51-04-cp-layer`.

**Input**: KERNEL-SK v1 Checkpoint v3 — S51-04 Stage 2: record clarify answers + `/speckit.plan` ONLY

**Product / copy**: Artifacts English except operator-visible Persian locked in LOCK-1 / Ui/Ux v2.8 / clarify Q2. Invented Persian = defect.

**Base commit**: `3d7a9b76a60b51191b36cf05450a957956fbcc45` (`main`, PR #90 / S51-03 merged)

**Criteria source**: LOCK-1 `/workspace/briefs/s51-04/criteria.md` (sha256 `67eee14d805542f11453c4a12020442005e6676aac6221f06c4c9e2843f30fd3`) — C1–C17 below are **verbatim**. Do not add, rewrite, or weaken. Anything new → `follow-ups.md` only.

**Pinned Ui/Ux**: `/workspace/uiux/spec-mvp-inpage-forms.md` v2.8 (sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b`) — JS API §8.1–8.3; F4 / F18 / F19 / toast / Back rules as cited in Evidence.

**Clarify answers source**: `uploads/clarify-answers.md` (sha256 `660bf4290245e59f73028cc136b9d54cc71e66cba8ea7725737f6bec683d5e3a`), locked 2026-12-18 22:22 Tehran — recorded verbatim in § Clarifications. Breakpoint locked to **600 px** (Q1 A).

---

## Goal

Ship the shared operator in-page layer (`cp-layer.js` + CSS/container), the Back/history contract, pure money/number/Jalali helpers, and migrate only the non-money flows named in LOCK-1: F4 station transfer, OQ-15 danger confirms, OQ-22 pairing-code info box, OQ-23 toasts (plus `showError` routing when needed). Money forms, payment screen, void invoice, and remaining `window.prompt`/`alert`/`confirm` stay on today's behaviour.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `git rev-parse HEAD` = `3d7a9b76a60b51191b36cf05450a957956fbcc45`; branch `cursor/s51-04-cp-layer` created from that SHA |
| `.specify/` present | **PASS** — present (no edits to `.specify/` this run) |
| Criteria LOCK-1 hash | **PASS** — sha256 `67eee14d805542f11453c4a12020442005e6676aac6221f06c4c9e2843f30fd3` |
| Ui/Ux v2.8 hash | **PASS** — sha256 `b329bd74af3d005f2be64790a89b2d0e80323410b4d738bacd378f246f72f84b` |
| Goal already met? | **NO** — no `cp-layer.js`; F4 still `window.prompt`; OQ-15 flows have no confirm; pairing code paints `#error`; no generic toast (see Evidence) |

---

## Scope allow-list (later implement; this run writes specs only)

| Allowed | Notes |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` (new) | Layer APIs, helpers, Back/history, toast |
| `src/GameClub.Server/wwwroot/operator/index.html` | Script tag, CSS block, layer container only |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only** F4, OQ-15 confirms, pairing code, toasts, `showError` routing if needed |
| `tests/GameClub.Server.Tests/Scripts/*.mjs` + C# wrappers + Playwright | Real-DOM / Chromium proof (C17); Q9 A allows new test files |
| `specs/010-s51-04-cp-layer/**` | This feature dir |

### Out of scope (forbidden in implement diff)

- Money forms F01–F03, F05–F17; payment screen; void invoice
- Remaining `window.prompt` / `window.alert` / `window.confirm` (including `pcInternetConfirmToggle`)
- Server / Billing / kiosk / shell / CI workflow product edits
- `package.json` / `package-lock.json` unless clarify / later APPROVED says otherwise
- Invented Persian copy

### Hard rules for later implement (must remain true in this spec)

- **LOCK-1 C1–C17** are the GO criteria; clarify answers fill open slots only (breakpoint, copy, toast lifetime, error mapping, Jalali scope, test wrappers, etc.).
- **Safe text (C2)**: no untrusted value via `innerHTML` / `outerHTML` / `insertAdjacentHTML` / HTML strings.
- **Every server-request flow uses `onSubmit` / `onConfirm`** (Ui/Ux §8.2) so busy + in-layer error apply.
- **R2a TDD**: behaviour proven on real DOM / Chromium; regex or source-text checks never count (C17).
- **Invented Persian = defect.**

---

## GO criteria (LOCK-1 — VERBATIM)

Source: `/workspace/briefs/s51-04/criteria.md` sha256 `67eee14d805542f11453c4a12020442005e6676aac6221f06c4c9e2843f30fd3`

C1. Layout. Every cp-layer sheet/dialog/confirm/alert renders as a bottom sheet below the breakpoint and as a centred dialog at or above it. The breakpoint value (600 or 768 px) is locked in clarify (Q1). At 390 px width no layer, toast or page content causes horizontal overflow or clipping (document scrollWidth <= viewport width), including long names and long error text. RTL: title on the right, close button on the left, primary button on the right of «انصراف» on phone.

C2. Safe text. No untrusted value (station id/name, game title, member/customer name, pairing code, server error text, queue row text) is ever written through innerHTML/outerHTML/insertAdjacentHTML or an HTML string. A value such as `<img src=x onerror=…>`, `"><script>` or `&` is shown literally as text and creates no element and runs no script.

C3. Keyboard and one listener. Across any number of opens, closes and re-renders there is exactly one key listener for the layer; one key press triggers the action once (U2: no repeated submit with a fresh commandId). Esc means «انصراف». Enter in a text/number field presses the primary button (with the same validation); Enter in a textarea inserts a new line. On a danger confirm the initial focus is on «انصراف», so Enter right after opening cancels.

C4. Focus. On open, focus goes to the first field when there is one; with no field it goes to «انصراف» for a danger confirm and to the primary/only button otherwise. Tab and Shift+Tab cycle only inside the open layer and the page behind is inert. On every close (button, close, Esc, scrim, Back, success) focus returns to the control that opened the layer.

C5. Closing and cancel. «انصراف», the close button, Esc, a scrim tap and phone Back all mean cancel. Cancel never sends a request. Closing a typed form asks no second question. Dragging the sheet down does not close it. While the page behind is open under a layer, it does not scroll, and its scroll position is restored after close.

C6. Busy guard. After the primary button is pressed and while the request is in flight, the primary button shows busy (aria-busy), and the primary button, «انصراف», close, fields, Esc, scrim and Back do nothing: no second request, no close, no navigation. A double click or double Enter sends exactly one request. If there is no answer within PENDING_ACTION_TIMEOUT_MS (15000), the busy state ends, the layer stays open with its values, and «زمان درخواست تمام شد؛ دوباره تلاش کنید.» is shown inside the layer.

C7. Server error inside the layer. When the request of an open layer fails, the layer stays open with its values, the buttons are enabled again, and the error is shown inside the layer (role=alert), not in the page-level <p id="error"> behind the scrim. Persian server messages are shown as they are; the existing SHOW_CODE setting behaviour is not changed. If an English message can reach the layer, no English text is shown to the operator (Q7).

C8. One layer at a time. Only one sheet/dialog is open and only one scrim exists. If another layer is requested while one is open (e.g. a SignalR-driven refresh), it waits and opens after the current one closes. A toast is not queued and shows above any layer. A form opened from the session panel adds no second scrim.

C9. Back/history contract (real Chromium, phone viewport, both the Android Back and browser history back):
  a. Opening a layer adds exactly one history entry.
  b. One Back with a layer open closes exactly that layer as cancel and the page stays on /operator/ (path and hash unchanged). It never leaves /operator/ (U4).
  c. Closing by «انصراف», close button, Esc, scrim or success removes that layer's history entry, so the next Back is not a no-op dead entry (U6, U7). After open→close by any of these ways, one Back does what Back did before the layer was opened.
  d. Back during busy neither closes the layer nor leaves /operator/, and leaves no dead entry afterwards (U8).
  e. Repeated open/close cycles in any mix of ways do not accumulate history entries.
  f. A toast never adds a history entry.
  g. Reload or forward navigation does not reopen a stale layer.

C10. Shared money parser (pure function, shipped in cp-layer.js). Input is trimmed at both ends only. Persian (U+06F0–06F9), Arabic (U+0660–0669) and Latin digits are accepted, including mixed. Thousands separators `,` `،` `٬` are accepted only with correct grouping (from the right in groups of 3, leftmost group 1–3 digits): `۱۲٬۵۰۰` and `1,250,000` accepted; `۱۲٬۵۰`, `٬۵۰۰`, `۱۲۵۰۰٬`, `۱۲٬٬۵۰۰` rejected. Any other character (letter, inner space, decimal point, `+`, `-`, «تومان») is rejected. A multi-digit value starting with 0 (`۰۵۰۰`, `0,500`) is rejected; a lone `0` parses to 0. More than 15 digits (separators not counted) is rejected; exactly 15 is accepted. The result distinguishes the reject reason (empty, format, leading zero, too long, zero) and never returns a cleaned value for invalid input. The typed text is never rewritten in the field. Nothing in S51-04 changes ss14ParseTomanInput or the PC-rate inputs.

C11. Shared number and Jalali pure helpers. The integer parser accepts Persian/Arabic/Latin digits, accepts leading zeros (`۰۵` = 5), rejects separators and other characters, rejects more than 15 digits, and returns the reject reason. The Jalali helpers are pure (no network) and decide leap years exactly as .NET PersianCalendar.IsLeapYear; in a leap year 30 Esfand is valid, in a non-leap year it is not (U11); months 1–6 have 31 days, 7–11 have 30; month 1–12; year 4 digits.

C12. F4 station transfer. «پرش ایستگاه» opens one cpForm titled «پرش ایستگاه»; the separate ss14 «بازی برداشته می‌شود» panel is removed, and that warning shows inside the sheet only when the source tile has a current game. The destination is a radio list of allowed targets from lastGridTiles only: status Free, same non-null groupKind as the source, not the source, grid order, each row shows name and id. No row is preselected and «جابه‌جا کن» stays disabled until one is chosen. An empty list shows «ایستگاه آزادی از همین نوع نیست.» with only «انصراف». The «ایستگاه مبدأ خراب» checkbox is inside the sheet when it is visible today, starts with the current value, and writes back to the outside checkbox on close. Submitting sends the same POST /api/operator/sessions/{id}/transfer with targetStationId = the chosen row id, markSourceBroken, expectedVersion and commandId as today; on success the session panel closes and the grid refreshes as today. On a target error code the grid is re-read, the list refreshes, and the message shows above the footer. Cancel in any way sends nothing. No window.prompt.

C13. OQ-15 confirm sheets. Each of «لغو صورتحساب», «خروج اجباری», «حذف» of a game title, and «رد» in the pending card-to-card and pending wallet top-up queues opens a danger confirm (role=alertdialog, initial focus on «انصراف»). Only confirming sends the request, exactly once, to the same route with the same body as today (cancel bill: POST …/bill/cancel; force logout: POST …/force-logout; delete game: DELETE /api/operator/game-titles/{id}; rejects: POST /api/operator/payments/{id}/reject and POST /api/operator/members/wallet/pending/{id}/reject, keeping the existing in-flight/timeout guard). Any cancel sends nothing and leaves state unchanged. After success the same refresh/close behaviour as today follows. Force-logout copy is F19: title «خروج اجباری ⁨{نام ایستگاه}⁩؟», body «جلسهٔ این ایستگاه همین حالا متوقف می‌شود.», buttons «خروج اجباری» (Danger) and «انصراف». «توقف» (pause), «تأیید پرداخت» and buffet line delete get no confirm. The PC-internet window.confirm is not changed.

C14. OQ-22 pairing-code info box. After a successful POST /api/operator/stations/{stationId}/pairing-code, the code is shown in a cpAlert Tone=Info titled «کد جفت‌سازی» with text «این کد را روی ایستگاه ⁨{stationId}⁩ وارد کنید.» and the code in Latin digits, LTR, selectable. It stays until the user closes it («بستن», close, Esc, scrim, Back). It is not written into the error line <p id="error"> and gets no error role or colour. A failed request still shows its error as today.

C15. OQ-23 toasts. cpToast supports Success, Info and Error with role=status and aria-live=polite, renders text safely, and sits at the bottom (phone: 16 px from edges above the safe area; desktop: bottom right). A success toast disappears after about 4 s and closes earlier on tap. A new toast replaces the previous one and does not queue. Error-toast lifetime follows the clarify answer (Q4). Existing inline messages such as #pllSettingsSaved are not changed unless the spec says so.

C16. Scope guard. Changes only in src/GameClub.Server/wwwroot/operator/cp-layer.js (new), index.html (cp-layer script tag, CSS block, layer container), app.js (only the named flows: F4, the OQ-15 confirms, pairing code, toasts, and showError routing if needed), and tests (Scripts/*.mjs, their C# wrappers, Playwright tests). No server, Billing, kiosk, shell or CI/workflow edits; no package.json/package-lock change unless the spec says so. Money forms (F01–F03, F05–F17), the payment screen, void invoice, and the remaining window.prompt/alert calls keep today's behaviour.

C17. Test proof. Behaviour is proven on the real DOM: jsdom selftests that load the shipped cp-layer.js/app.js and drive clicks/keys, plus real-Chromium Playwright tests for the Back/history contract (C9) at a phone viewport and at a desktop viewport. Each migrated flow has a submit-level test that actually presses the primary/confirm button and checks the request method, URL and JSON body, and that cancel sends zero requests. The pure helpers have table-driven unit tests with the boundary cases in C10/C11. XSS is proven by rendering a hostile value and checking the DOM. Regex or source-text checks never count as proof. The two existing Chromium tests that answer the F4 window.prompt (OperatorPanelE2eTests.cs:906, :937) are updated to pick the destination in the sheet, keeping their existing assertions.

Out of scope (criteria footer): money forms (F01–F03, F05–F17), payment screen, void invoice, remaining window.prompt/alert/confirm, server/C# product code, Billing, kiosk, shell, CI/workflow, package.json/package-lock unless clarify says otherwise.

- Mutants: app code only, locked after plan and before implement, not in this run.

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
| D14 | C14 |
| D15 | C15 |
| D16 | C16 |
| D17 | C17 |

---

## Evidence from main (`3d7a9b76`) — confirmed file:line

Inspected on this checkout (`app.js` 3974 lines; `index.html` 257 lines; `OperatorPanelE2eTests.cs` 1967 lines). Counts: **33** `window.prompt`, **3** `window.alert`, **1** `window.confirm` (`pcInternetConfirmToggle`). **No** `cp-layer.js`.

### Shared plumbing

| Piece | Evidence |
| --- | --- |
| `showError` | `app.js:89–92` — writes `textContent` of `#error` only (no layer routing) |
| `api()` | `app.js:118–153` — clears/paints `#error` via `showError`; attaches `err.message` / `err.code`; `not_pending` Persian override `:139–141`; SHOW_CODE via `formatOperatorErrorDisplay` `:98–102` |
| `PENDING_ACTION_TIMEOUT_MS` | `app.js:19` = `15000` |
| `#error` | `index.html:22` CSS; `index.html:60` `<p id="error" role="alert">` |
| Scripts / harness | `tests/GameClub.Server.Tests/Scripts/*.mjs` + `package.json` (`jsdom ^24`); `NodeScriptRunner.cs`; e.g. `S51_02_OperatorErrorsJsTests.cs`; Playwright `Microsoft.Playwright` 1.49.0 in test csproj |

### F4 station transfer (C12)

| Piece | Evidence |
| --- | --- |
| Button / fault UI | `index.html:115–116` `#transferBtn`, `#transferFaultWrap` / `#transferFaultChk` |
| Visibility | `app.js:1191–1194` — shown when status Playing/Paused; fault checkbox reset to false |
| Click handler | `app.js:1206–1230` — `ss14ConfirmTransferIfGame` then `window.prompt("شناسه ایستگاه مقصد (مثلاً PS5-2)")` `:1212`; POST `/api/operator/sessions/{id}/transfer` with `targetStationId`, `markSourceBroken`, `expectedVersion`, `commandId`; hides `#sessionActions`; `finally refreshGrid()` |
| ss14 game warning panel | `app.js:2440–2466` — builds panel with **`innerHTML`** `:2445–2446` «بازی برداشته می‌شود»; promise confirm before prompt |
| Grid cache | `lastGridTiles` `app.js:811`, set in `refreshGrid` `:835–837` |
| Tile fields | Grid DTO includes `id`, `Name`→`name`, `groupKind`, `status`, … — `OperatorBillService.cs` / `OperatorGridService` `:1062–1072` (and playing branch similarly). UI tile title today uses **`t.id` only** (`app.js:846–848`); session label `${t.id} — ${t.status}` `:1169` |
| E2E prompt answers | `OperatorPanelE2eTests.cs:906` (`AcceptAsync("STALE-C")`); `:937` (`AcceptAsync("PS5-TO")`) |

### OQ-15 danger confirms (C13)

| Flow | Today | Evidence |
| --- | --- | --- |
| Cancel bill | No confirm; POST `…/bill/cancel` | `#cancelBillBtn` `index.html:187`; `app.js:1351–1356` |
| Force logout | No confirm; POST `…/force-logout` | `#forceLogoutBtn` `index.html:111`; `app.js:1237–1242` |
| Delete game title | No confirm; DELETE `/api/operator/game-titles/{id}` | Button wiring `app.js:2603`, `:2611`; `ss14DeleteManagerTitle` `:2784–2792` |
| Pending C2C «رد» | No confirm; POST `/api/operator/payments/{id}/reject` + AbortSignal | `bindPendingListAction` `:907–951`; reject bind `:974–977` |
| Pending wallet «رد» | No confirm; POST `/api/operator/members/wallet/pending/{id}/reject` | `:1397–1400` |
| Explicitly **not** OQ-15 | Pause, confirm payment, buffet line delete — no confirm added | pause `app.js:1232–1235`; confirm payment earlier in bill flow |
| PC internet confirm (unchanged) | `window.confirm` | `pcInternetConfirmToggle` `app.js:3105–3112` |

### OQ-22 pairing code (C14)

| Piece | Evidence |
| --- | --- |
| Button | `index.html:138` `#mgrPairingCodeBtn` |
| Handler | `app.js:1473–1478` — POST `/api/operator/stations/{stationId}/pairing-code`; success paints **`showError(\`کد جفت‌سازی: ${res.code}\`)`** into `#error` |

### OQ-23 toasts (C15)

| Piece | Evidence |
| --- | --- |
| Generic toast | **Absent** |
| `#pllSettingsSaved` inline | Created dynamically `:3450`; success text `app.js:3689–3692` «تنظیم قفل IP ذخیره شد.» — **not** migrated unless clarify/spec says so |
| F03 success alert | `window.alert("اصلاح ثبت شد (موقت)")` `app.js:544` — **out of scope** (money form) |

### Parsers / Jalali (C10–C11)

| Piece | Evidence |
| --- | --- |
| `ss14ParseTomanInput` | `app.js:2545–2558` — returns `null` on reject; rejects `n <= 0`; **unchanged by S51-04** |
| Jalali↔Gregorian | `jalaliToGregorian` / `gregorianToJalali` `app.js:1742–1747` — **server** `api(/api/operator/shift/…)` |
| Display helper | `im11aFmtJalaliDate` `app.js:2105–2107` — pure string join only |

### index.html shell (C16)

| Piece | Evidence |
| --- | --- |
| Scripts | `signalr.min.js` `:7`; **only** `app.js` at end `:255` — no cp-layer script |
| `#sessionActions` | `:97–117` |
| Layer container | **Absent** |

### Ui/Ux v2.8 API (pinned; not yet in repo)

Signatures §8.1–8.3 (confirm / prompt / form / pick / alert / toast; `onSubmit` busy; `showError` → `cpLayer.active.setServerError` when busy). F4 / F18 / F19 / §5.4 Back / §5.7 toast / §3.1 breakpoint **768** (conflicts with OQ-1 **600** → Q1).

---

## User scenarios (specify; acceptance locked by C1–C17)

### US1 — Shared cp-layer shell (P1)

Operator opens any in-scope sheet/confirm/alert on phone or desktop and gets layout, focus, keyboard, busy, cancel, one-layer, and safe-text behaviour per C1–C8.

**Independent test**: jsdom loads shipped `cp-layer.js`; open/close/Esc/Enter/busy/XSS without product flows.

### US2 — Back/history (P1)

On real Chromium at phone and desktop viewports, Back and history behave per C9 (including busy Back and no toast history).

**Independent test**: Playwright tests driving history; path stays `/operator/`.

### US3 — F4 station transfer (P1)

«پرش ایستگاه» uses one `cpForm` with radio targets from `lastGridTiles`; no `window.prompt`; POST body unchanged; ss14 separate panel gone (C12).

**Independent test**: submit-level request assertion + updated E2E `:906`/`:937`.

### US4 — OQ-15 danger confirms (P1)

Named destructive actions open danger confirms; cancel sends zero requests; confirm hits today’s routes once (C13). Force-logout copy = F19. Cancel-bill / delete / reject copy = clarify Q2.

**Independent test**: per-flow submit + cancel zero-request tests.

### US5 — Pairing-code info + toasts + helpers (P2)

Success pairing code uses `cpAlert` Info (C14). `cpToast` exists per C15 (call-site wiring = clarify Q10). Pure money/number/Jalali helpers per C10–C11 (Jalali conversion scope = Q8).

**Independent test**: table-driven helper tests; alert DOM/XSS; toast role/lifetime per Q4.

---

## Clarifications

Source: `uploads/clarify-answers.md` sha256 `660bf4290245e59f73028cc136b9d54cc71e66cba8ea7725737f6bec683d5e3a` (LOCKED 2026-12-18 22:22 Tehran). Recorded **verbatim** below. Agent must not alter wording.

### Q1 (TECHNICAL, بن) — Breakpoint

**A — 600 px** (below 600 px = bottom sheet; >= 600 px = centred dialog; matches OQ-1 & SPLIT-PROPOSAL).

### Q2 (BUSINESS, صادق `t1645s6574` «از ui ux بپرس» → exact copy from `Ui/Ux`, 2026-12-18 22:21 Tehran)

- Cancel bill (`#cancelBillBtn`): `title`: «لغو صورتحساب؟», `body`: «این صورتحساب باز لغو می‌شود.», `confirmLabel`: «لغو صورتحساب», `cancelLabel`: «انصراف».
- Delete game title (`#ss14GameDeleteBtn`): `title`: «حذف بازی ⁨{نام بازی}⁩؟» (FSI `U+2068` / PDI `U+2069` around safe-text game title; fallback if name unavailable: «حذف این بازی؟»), `body`: «این بازی از فهرست بازی‌ها حذف می‌شود.», `confirmLabel`: «حذف بازی», `cancelLabel`: «انصراف».
- Queue reject (separate strings per queue):
  - Pending card-to-card (`c2c`): `title`: «رد پرداخت کارت‌به‌کارت؟», `body`: «این پرداخت در انتظار رد می‌شود.», `confirmLabel`: «رد پرداخت», `cancelLabel`: «انصراف».
  - Pending wallet top-up (`topup`): `title`: «رد شارژ کیف پول؟», `body`: «این شارژ در انتظار رد می‌شود.», `confirmLabel`: «رد شارژ», `cancelLabel`: «انصراف».

### Q3 (TECHNICAL, بن) — Queue reject coverage

**A — Both queues** (pending C2C and pending wallet top-up) get danger confirms in S51-04.

### Q4 (TECHNICAL, بن) — Error toast lifetime

**A — Sticky error (OQ-23)**: Error toast stays until tap/close or a subsequent user action/toast replaces or dismisses it; Success/Info stay ~4 s (tap closes earlier); replace-not-queue applies to all.

### Q5 (TECHNICAL, بن) — Busy + Back

**A — Re-push on busy Back**: while busy, `popstate` is intercepted and immediately re-pushes the layer history entry so busy Back neither closes the layer nor leaves `/operator/`, and one Back after busy ends still cancels with zero dead entries.

### Q6 (TECHNICAL, بن) — Pairing-code alert and Back

**A — Normal layer under C9**: pairing-code `cpAlert` pushes one history entry; Back closes it; closing removes the entry.

### Q7 (TECHNICAL, بن) — Error text in the layer

**C — Hybrid pass-through**: display `api()` / thrown `err.message` as-is when Persian (preserving `SHOW_CODE` «(کد: …)» suffix); if English-only or empty/unknown, show Ui/Ux v2.8 §5.6 fallback «کار انجام نشد. دوباره تلاش کنید.» and log raw English to `console` only.

### Q8 (TECHNICAL, بن) — Jalali helpers scope

**A — Leap-year and month/day-count helpers only** (`.NET PersianCalendar.IsLeapYear` match); keep existing `jalaliToGregorian`/`gregorianToJalali` server calls untouched.

### Q9 (TECHNICAL, بن) — Test file additions

**A — Yes**: add new `*.mjs` selftests, `*Tests.cs` `NodeScriptRunner` wrappers, and Playwright test files under `tests/GameClub.Server.Tests/` (tests only; zero product C#; zero `package*.json` edits).

### Q10 (TECHNICAL, بن) — cpToast call sites

**A — API + tests only** for `cpToast` in S51-04 (`#pllSettingsSaved` and money flows unchanged).

### Q11 (TECHNICAL, بن) — FieldSpec / money UI surface

**A — Minimal UI**: layer chrome + APIs for F4 / confirms / alert / toast / error routing + pure money/integer/Jalali helpers (C10–C11); money/number input widgets defer to S51-05..07.

### Q12 (TECHNICAL, بن) — Pending «رد» vs in-flight guard

**A — Confirm first, guard on confirm**: clicking «رد» opens danger confirm first (zero in-flight state on cancel); confirming executes `bindPendingListAction`'s existing `run(signal)` guard (disable row buttons, `AbortSignal`, timeout).

### Q13 (TECHNICAL, بن) — Station display name

**A — `tile.name` when non-empty, else `tile.id`** (F4 rows still show both name and id per C12).

### Q14 (TECHNICAL, بن) — F4 target-error codes

**A — Destination error codes** (`same_station`, `transfer_type`, `inactive`, `target_unavailable`, `no_group`, `station_busy`) trigger grid re-read + destination list refresh + message above footer; session errors refresh grid via `finally refreshGrid()`.

### Q15 (TECHNICAL, بن) — Session panel + scrim

**C (A in S51-04 + follow-up)**: `#sessionActions` is ordinary page content on `main`, so F4/confirm opens the single `cp-layer` scrim; document nested-sheet support as follow-up.

---

## Assumptions (locked by clarify)

- LOCK-1 C1–C17 and pinned Ui/Ux signatures remain binding; clarify fills open slots only.
- Breakpoint = **600 px** (Q1 A).
- Session panel is ordinary page content; one scrim for the open layer (Q15 C). Nested host-sheet → `follow-ups.md`.
- Minimal FieldSpec UI this slice (Q11 A); pure money/integer/Jalali helpers still ship (C10–C11); `ss14ParseTomanInput` / PC-rate inputs unchanged.
- `cpToast` is API + tests only (Q10 A).
- Jalali↔Gregorian stays on server (Q8 A).

---

## Open questions

None — Q1–Q15 answered in § Clarifications. Further product questions go to `follow-ups.md` or a new clarify round.
)
