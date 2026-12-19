# Implementation Plan: S51-04 cp-layer + Back/history + non-money flows

**Branch**: `cursor/s51-04-cp-layer` | **Date**: 2026-12-18 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/010-s51-04-cp-layer/spec.md` (LOCK-1 C1–C17 + clarify Q1–Q15 locked).

**Plan stage only**. Do not tasks/implement until `APPROVED: implement specs/010-s51-04-cp-layer`.

**Base**: git tip after clarify-record commit on `cursor/s51-04-cp-layer` (ancestor `main` `3d7a9b76a60b51191b36cf05450a957956fbcc45`). File:line citations are for that main tree.

## Summary

Add `wwwroot/operator/cp-layer.js` (shared bottom-sheet / centred-dialog layer, Back/history, pure money/int/Jalali helpers, toast API) and wire **only** non-money flows in `app.js`: F4 station transfer, OQ-15 danger confirms (cancel bill, force logout F19, delete game, both pending rejects), OQ-22 pairing-code `cpAlert`, plus hybrid `showError` routing. Prove with jsdom selftests + Playwright (including C9 at 390 px and ≥600 px). Zero server/Billing/kiosk/shell/CI/`package*.json` edits; zero money-form changes; zero invented Persian.

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (operator `wwwroot`) + C# **tests only** |
| Runtime | Served static files from ASP.NET; jsdom ^24 (existing) for selftests; Playwright 1.49.0 for Chromium |
| Breakpoint | **600 px** (Q1 A) |
| Storage | N/A (no DB / no EF) |
| Testing | `Scripts/*.mjs` via `NodeScriptRunner`; Playwright under `tests/GameClub.Server.Tests/` |
| Dependencies | No new npm/NuGet; no `package*.json` edits (Q9 A / C16) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | 600 px breakpoint | Sheet &lt; 600; dialog ≥ 600 |
| Q2 | Exact Persian for three confirm families | Verbatim strings in § Locked copy |
| Q3 A | Both queues | C2C + wallet reject confirms |
| Q4 A | Sticky error toast; Success/Info ~4 s | `cpToast` lifetimes |
| Q5 A | Re-push on busy Back | History SM § below |
| Q6 A | Pairing alert = C9 layer | `pushState` / Back closes |
| Q7 C | Hybrid pass-through | `normalizeLayerError` |
| Q8 A | Leap/day helpers only | Server Jalali conversion untouched |
| Q9 A | New test files OK | Test allow-list |
| Q10 A | Toast API + tests only | No production toast wiring |
| Q11 A | Minimal UI | No money/number widgets |
| Q12 A | Confirm first, then guard | Reject click flow |
| Q13 A | `name` else `id` | Display helper |
| Q14 A | Six destination codes | F4 list refresh |
| Q15 C | Session panel = page | Single scrim; nested FOLLOW-UP |

## Locked Persian copy (verbatim — zero invention)

### Force logout (C13 / F19)

| Key | Exact string |
| --- | --- |
| title | `خروج اجباری ⁨{نام ایستگاه}⁩؟` (FSI/PDI around display name from Q13) |
| body | `جلسهٔ این ایستگاه همین حالا متوقف می‌شود.` |
| confirmLabel | `خروج اجباری` |
| cancelLabel | `انصراف` |

### Q2 — cancel bill

| Key | Exact string |
| --- | --- |
| title | `لغو صورتحساب؟` |
| body | `این صورتحساب باز لغو می‌شود.` |
| confirmLabel | `لغو صورتحساب` |
| cancelLabel | `انصراف` |

### Q2 — delete game

| Key | Exact string |
| --- | --- |
| title | `حذف بازی ⁨{نام بازی}⁩؟` (FSI `U+2068` / PDI `U+2069` around safe-text game title) |
| title fallback | `حذف این بازی؟` (if name unavailable) |
| body | `این بازی از فهرست بازی‌ها حذف می‌شود.` |
| confirmLabel | `حذف بازی` |
| cancelLabel | `انصراف` |

### Q2 — pending C2C reject

| Key | Exact string |
| --- | --- |
| title | `رد پرداخت کارت‌به‌کارت؟` |
| body | `این پرداخت در انتظار رد می‌شود.` |
| confirmLabel | `رد پرداخت` |
| cancelLabel | `انصراف` |

### Q2 — pending wallet top-up reject

| Key | Exact string |
| --- | --- |
| title | `رد شارژ کیف پول؟` |
| body | `این شارژ در انتظار رد می‌شود.` |
| confirmLabel | `رد شارژ` |
| cancelLabel | `انصراف` |

### Other locked UI strings (C6 / C12 / C14 / Q7)

| Use | Exact string |
| --- | --- |
| Busy timeout in layer | `زمان درخواست تمام شد؛ دوباره تلاش کنید.` |
| F4 title / primary | `پرش ایستگاه` / `جابه‌جا کن` |
| F4 warning (game present) | `بازی برداشته می‌شود` |
| F4 empty targets | `ایستگاه آزادی از همین نوع نیست.` |
| F4 fault checkbox label | `ایستگاه مبدأ خراب` (same as today) |
| Pairing alert title | `کد جفت‌سازی` |
| Pairing body | `این کد را روی ایستگاه ⁨{stationId}⁩ وارد کنید.` |
| Alert ok | `بستن` |
| Layer English fallback (Q7) | `کار انجام نشد. دوباره تلاش کنید.` |
| Default cancel | `انصراف` |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 C1–C17 unchanged | PASS — plan does not rewrite criteria |
| No invented Persian | PASS — only locked strings above |
| C16 scope | PASS — allow-list below; no server product C# |
| Safe text C2 | PASS — textContent / createElement only |
| TDD C17 | PASS — jsdom + Playwright matrix |
| Complexity | Single new JS file + HTML/CSS hooks + targeted `app.js` + tests |

---

## Exact file allow-list (later implement)

### Product (only these)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/cp-layer.js` | **New** — layer controller, APIs, helpers, toast, history |
| `src/GameClub.Server/wwwroot/operator/index.html` | CSS block for layer/toast; `#cpLayer` (or equivalent) container; `<script src="/operator/cp-layer.js">` **before** `app.js` |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only**: `showError` routing; F4 transfer; remove `ss14ConfirmTransferIfGame` panel usage; OQ-15 confirms; pairing success → `cpAlert`; no other prompt/alert migrations |

### Tests (Q9 A)

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs` (name may vary) | jsdom: layer chrome, keyboard, busy, XSS, toast, helpers |
| `tests/GameClub.Server.Tests/Scripts/s51-04-*-flow-selftest.mjs` (as needed) | Submit-level F4 / confirms / pairing / cancel-zero-request |
| `tests/GameClub.Server.Tests/S51_04_*JsTests.cs` | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/S51_04_CpLayerHistoryE2eTests.cs` (or similar **new** Playwright file) | C9 phone 390 + desktop ≥600; overflow |
| `tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs` | Update `:906` and `:937` to pick sheet destination (keep assertions) |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/010-s51-04-cp-layer/**` | plan / research / contracts / quickstart / clarify record |

### Forbidden

- Any `src/GameClub.Server/**/*.cs` product code, Billing, kiosk, shell, CI/workflow
- `package.json` / `package-lock.json` (root or Scripts)
- Money forms F01–F03, F05–F17; payment screen; void invoice; remaining `window.prompt`/`alert`; `pcInternetConfirmToggle`
- Changing `ss14ParseTomanInput` or PC-rate inputs
- Changing `jalaliToGregorian` / `gregorianToJalali` server calls

---

## Architecture — `cp-layer.js` + `index.html`

### DOM / CSS (C1)

- Container at end of `body` (e.g. `#cpLayerRoot`): scrim + sheet/dialog host + toast host.
- **&lt; 600 px**: bottom sheet; **≥ 600 px**: centred dialog (`@media (min-width: 600px)`).
- RTL: title right, close left, primary to the right of «انصراف» on phone.
- 390 px: no horizontal overflow (`document.scrollWidth <= viewport`); long names/errors wrap; toast inset 16 px + safe-area on phone; desktop toast bottom-right.

### Controller invariants (C3, C8)

- Exactly **one** open sheet/dialog; exactly **one** scrim.
- Queue: if `cp*` called while active, enqueue; open next after close.
- Toast: never queued with layers; always above; replace-not-queue (C15).
- Exactly **one** document `keydown` listener for the layer lifetime (register once on first use / module init); one key → one action (U2).
- Session panel (`#sessionActions`) is page content (Q15): opening F4 adds the single layer scrim only.

### Safe text (C2)

- Build with `createElement` / `textContent` / `appendChild` only.
- Never `innerHTML` / `outerHTML` / `insertAdjacentHTML` / HTML strings for untrusted values (station id/name, game title, pairing code, server errors, queue text).
- Remove ss14 transfer panel that uses `innerHTML` (`app.js:2445`).

### Focus (C4) + scroll (C5)

- Open: focus first field; else «انصراف» if danger confirm; else primary/only button.
- Tab cycle inside layer; page behind `inert` (and `aria-hidden` fallback if needed).
- Close (any path including Back/success): restore focus to opener control.
- Cancel paths: «انصراف», close, Esc, scrim, Back — never send request; no second “discard?” prompt.
- Drag-down does **not** close.
- Lock page scroll on open; restore scroll position on close.

### Busy (C6)

- On primary/`onConfirm` with async work: `aria-busy` on primary; ignore primary, «انصراف», close, fields, Esc, scrim, Back (no second request / no close / no nav).
- Double click / double Enter → one request.
- Timeout `PENDING_ACTION_TIMEOUT_MS` (**15000**, reuse `app.js` const or shared binding): end busy, stay open, show «زمان درخواست تمام شد؛ دوباره تلاش کنید.» inside layer.

### Server error (C7 / Q7)

- On `onSubmit`/`onConfirm` throw: stay open, re-enable, `role=alert` inside layer (not `#error` behind scrim).
- `normalizeLayerError(msg)`:
  - If Persian (incl. SHOW_CODE ` (کد: …)` suffix) → show as-is.
  - If English-only / empty / unknown → «کار انجام نشد. دوباره تلاش کنید.»; `console` raw English only.
- `showError` in `app.js`: when `cpLayer.active && cpLayer.active.busy` → `setServerError(normalizeLayerError(msg))`; else existing `#error` paint.

### Toast (C15 / Q4 / Q10 / N6)

- `cpToast({ tone, text })`: safe text; `role=status`; `aria-live=polite`.
- Success/Info: ~4 s auto-dismiss; tap closes earlier.
- Error: **sticky** until tap/close, replaced by a new toast, **or a subsequent user action** (N6 / Q4 — e.g. opening a layer or clicking a page control that dismisses via documented `cpToastDismiss` / interaction hook used in tests).
- Replace-not-queue for all tones.
- **No** production call sites in S51-04 (Q10 A) — API + selftests only.
- Do not change `#pllSettingsSaved`.

### Timeout hook (N7)

Layer busy timeout reads `window.__pendingActionTimeoutMs ?? PENDING_ACTION_TIMEOUT_MS` at call time (15000 default). Tests may set `window.__pendingActionTimeoutMs` for fast deterministic timeout coverage (M-BUSY-TIMEOUT, M-REJ-TIMEOUT-LAYER).

### showError (N9)

Route to the active layer **only when** `cpLayer.active && cpLayer.active.busy` (Ui/Ux §8.3). Idle-open layers leave background errors on `#error`.

### Minimal APIs this slice (Q11 A)

Fully implement: `cpConfirm`, `cpForm` (warning + radio list + checkbox + empty state), `cpAlert`, `cpToast`, helpers, history, busy, error.
`cpPrompt` / `cpPick`: optional thin stubs returning `null` (documented FOLLOW-UP) unless a selftest needs a minimal shell for queue/one-layer — see [contracts/cp-layer-api.md](./contracts/cp-layer-api.md).

---

## Back / history state machine (C9 / Q5 / Q6 / B1–B3)

State fields (conceptual): `active` | `busy` | `historyId` (opaque token) | `pendingDrop` (Promise for in-flight programmatic `back`) | `closedTokens` (Set of tokens that must never reopen) | `scrollY0` (page scroll before first layer — N4) | `openingUrl` (path+hash).

**Do not rely solely on a boolean `ignoreNextPop` (B1).** Match every `popstate` against the **popped** `event.state` / current `history.state` token: whether `cpLayer` equals the active layer id, a token awaiting drop settlement, or a closed token.

| Event | Transition |
| --- | --- |
| Open layer (incl. pairing `cpAlert`) | **Await `pendingDrop` settlement first** (B2). If no layer was open and queue empty, capture `scrollY0`. Then `history.pushState({ cpLayer: historyId }, "", currentUrl)`; one entry (C9a). Toast: **no** push (C9f). Stubs `cpPrompt`/`cpPick` push **no** history (N8). |
| Cancel: «انصراف» / close / Esc / scrim | Mark `historyId` in `closedTokens`. Start `pendingDrop` that resolves when a `popstate` arrives whose state **no longer** carries this active token (or after a short fallback). Call at most one `history.back()`. Close UI as cancel; clear active. **Do not** open a queued layer until `pendingDrop` resolves (B2). |
| Success close | Same history drop as cancel (C9c); then resolve promise; then drain queue after `pendingDrop`. |
| Back / `popstate` while open, not busy, state token === active | Close as cancel; **do not** navigate away; path+hash stay `/operator/` (C9b). This is a user Back — no second `history.back()`. |
| Back / `popstate` while **busy**, state token === active | Re-`pushState` same `{ cpLayer: historyId }` immediately (Q5 A); do not close; do not leave `/operator/` (C9d). |
| `popstate` while `pendingDrop` waiting for that token | Resolve `pendingDrop` only; **do not** treat as a second cancel (B1 — real Back that raced a programmatic drop is consumed as the drop). After settlement, history is clean: one Back does what Back did before the layer opened. |
| Forward onto a **closed** token (B3 / C9g) | Never reopen. If `history.state.cpLayer` ∈ `closedTokens` (or unknown stale id), `history.replaceState` to strip `cpLayer` (keep URL); stay on `/operator/`; leave no dead Back entry. |
| Reload | Ignore `history.state.cpLayer` on load; never auto-reopen (C9g). |
| Queued layer after button-close (B2) | Open+push **only after** previous layer's `pendingDrop` has been consumed, so the drop cannot remove the queued entry or instantly close the new layer. |
| Scroll restore (N4 / C5) | Restore `scrollY0` captured before the **first** layer in a stack/queue chain when the last layer closes — not `0` captured under a locked body. |

Pairing-code `cpAlert` is a **normal layer** under this machine (Q6 A).

---

## Pure helpers (C10 / C11 / Q8)

### Export

Single `cp-layer.js` exposes helpers on `window` for the browser and via `module.exports` / `globalThis` for Node jsdom (see research.md). No network.

### `cpParseMoney` (C10)

- Trim ends only.
- Accept FA `U+06F0–06F9`, AR `U+0660–0669`, LA digits (mixed OK).
- Thousands `,` `،` `٬` only with correct grouping (from right, groups of 3; leftmost 1–3).
- Reject any other char (letter, inner space, decimal, `+`, `-`, «تومان»).
- Multi-digit leading zero → reject (`leadingZero`); lone `0` → value `0`.
- Digit count (separators excluded) &gt; 15 → `tooLong`; exactly 15 OK.
- Distinguish reasons: `empty` | `format` | `leadingZero` | `tooLong` | `zero` (when product needs zero-as-reject for positive fields — parser still returns value 0 for lone zero; “zero” reason applies when callers request positive-only via validate, **or** document that C10’s “zero” reason is returned when parsed value is 0 and caller uses a positive flag — implement: return `{ ok:true, value:0 }` for lone zero; separate `reason:"zero"` only if design uses reject-on-zero at parse — **C10 says result distinguishes reject reason including zero**. Reading C10: lone `0` parses to 0 (success); “zero” is a reject reason for invalid/rejected zero cases in positive contexts. Plan: parser success for lone `0` with value 0; `reason: "zero"` used when a positive-only wrapper rejects 0 — **or** parser returns ok with value 0 and F4 does not use money fields. For unit tests of C10 boundaries, cover accept/reject table from C10; for `zero` reason, expose `cpParseMoney(raw, { positive: true })` optional flag that rejects 0 with reason `zero` without rewriting the field — keeps C10 table testable without money widgets.
- Never return cleaned value on invalid; never rewrite the field (no widgets this slice anyway).
- Do **not** change `ss14ParseTomanInput`.

### `cpParseInt` (C11)

- FA/AR/LA digits; leading zeros OK (`۰۵` → 5).
- Reject separators and other characters; &gt;15 digits reject; return reason on fail.

### Jalali (Q8 A / N1)

- `cpJalaliIsLeapYear(jy)` ≡ `.NET PersianCalendar.IsLeapYear` **exactly**, including years ≥1497 (N1). Prefer embedding a bitset / table generated from `PersianCalendar.IsLeapYear` for years 1–3000 (or porting `GetAbsoluteDatePersian` + `CalendricalCalculationsHelper`). Do **not** rely on the 33-year remainder set alone outside 1200–1500.
- Golden tests: 1375/1399/1403/1408 leap; 1404/1407 not; plus ≥1497 leap (e.g. 1510) and a nearby non-leap.
- Days: months 1–6 = 31; 7–11 = 30; Esfand = 30 iff leap else 29.
- Valid date: year 4 digits; month 1–12; day in month; 30 Esfand only if leap (U11).
- **Do not** replace `jalaliToGregorian` / `gregorianToJalali` server calls.

---

## Non-money flow wiring (`app.js`)

### `showError`

Implement Q7 hybrid routing when layer busy (see Architecture). Non-busy behaviour unchanged for page-level errors (pairing **failure** still uses today’s error path).

### F4 — station transfer (C12)

1. `#transferBtn` opens **one** `cpForm` titled «پرش ایستگاه».
2. Delete / stop using `ss14ConfirmTransferIfGame` + `#ss14TransferConfirm` panel; if `tile.currentGameTitleId`, set form `warning` to «بازی برداشته می‌شود».
3. Destination field: radio list from `lastGridTiles` filtered: `status === "Free"`, **strict** `groupKind` equality (N3: both non-null/non-undefined; no PC/`"1"`/`groupId` looseness), `id !==` source, grid order. Row shows **name and id** (Q13: name when non-empty else id for name side; always show id). None preselected; «جابه‌جا کن» disabled until selection. Empty → «ایستگاه آزادی از همین نوع نیست.» with **only** «انصراف» visible (N2 — no disabled primary).
4. Checkbox «ایستگاه مبدأ خراب» when `#transferFaultWrap` would be visible today; initial = `#transferFaultChk.checked`; on any close write back to `#transferFaultChk`.
5. `onSubmit`: `POST /api/operator/sessions/{selectedSessionId}/transfer` with `{ targetStationId: chosenId, markSourceBroken, expectedVersion: tile.rowVersion ?? null, commandId: newCommandId() }` — same as today (`app.js:1217–1224`).
6. Success: hide `#sessionActions`; `refreshGrid()` (today’s behaviour).
7. On `err.code` ∈ Q14 set `{ same_station, transfer_type, inactive, target_unavailable, no_group, station_busy }`: await `refreshGrid()`, rebuild radio list from new `lastGridTiles`, show normalized error above footer; keep sheet open.
8. Other errors: layer error via busy/`onSubmit` throw path; `finally`-style grid refresh may still run as today where applicable without breaking list-refresh rule.
9. Cancel any path → zero requests. **No** `window.prompt`.

### OQ-15 — danger confirms (C13 / Q2 / Q3 / Q12)

All: `cpConfirm` `tone:"danger"`, `role=alertdialog`, initial focus «انصراف». Cancel → zero requests / unchanged state. Success → today’s refresh/close.

| Control | Copy | Request |
| --- | --- | --- |
| `#cancelBillBtn` | Q2 cancel-bill | `POST …/bill/cancel` (no body) |
| `#forceLogoutBtn` | F19 + Q13 name | `POST …/force-logout` |
| `#ss14GameDeleteBtn` / `ss14DeleteManagerTitle` | Q2 delete (+ FSI name) | Capture `ss14MgrSelectedId` **and** game title name at click time (N5); `DELETE /api/operator/game-titles/{capturedId}` |
| Pending C2C «رد» | Q2 c2c | Confirm **first** (Q12); on confirm run existing `bindPendingListAction` `run(signal)` → `POST /api/operator/payments/{id}/reject` |
| Pending wallet «رد» | Q2 topup | Same pattern → `POST …/wallet/pending/{id}/reject` |

**Reject timeout ownership (B4 / C6 / N7):** Layer owns the 15 s busy timeout for reject confirms. Resolve timeout ms as `window.__pendingActionTimeoutMs ?? PENDING_ACTION_TIMEOUT_MS` (N7 — same hook as the row guard). On timeout: end layer busy, keep layer open, show «زمان درخواست تمام شد؛ دوباره تلاش کنید.» inside the layer, abort the in-flight reject (`AbortSignal`), re-enable row buttons; ignore any late response. Prefer a single owner path so the row timer and layer timer do not race to paint a raw AbortError/network message.

Do **not** add confirms for pause, confirm payment, buffet line delete. Do **not** change `pcInternetConfirmToggle`.

### OQ-22 — pairing code (C14 / Q6)

On successful POST pairing-code: `cpAlert` Tone=Info, title «کد جفت‌سازی», body «این کد را روی ایستگاه ⁨{stationId}⁩ وارد کنید.», code Latin digits, `dir=ltr`, selectable (`user-select: all`). Stays until dismiss; **not** written to `#error`; no error role/colour. Failed request: today’s `showError` path. History: normal layer (Q6).

### OQ-23

Ship `cpToast` only (Q10 A). No production wiring.

---

## Test matrix (C17 / Q9)

### jsdom selftests (`Scripts/*.mjs` + `NodeScriptRunner` wrappers)

| Area | Proof |
| --- | --- |
| Layer chrome | Open/close; one scrim; queue; inert; focus restore; Esc/Enter rules; danger focus on «انصراف» |
| Busy | Double Enter/click → one async; timeout message; Back ignored + re-push behaviour mockable via History |
| XSS | Hostile strings (`<img…>`, `"><script>`, `&`) → text only, no elements/scripts |
| Toast | Success auto ~4 s + tap; Error sticky; replace-not-queue; no history |
| Helpers | Table-driven C10/C11 boundaries + leap golden years |
| F4 | Click primary → POST method/URL/JSON body; cancel → 0 requests; empty list UI; warning when game |
| OQ-15 | Each confirm submit → exact route; cancel → 0 requests; reject confirm-first (no in-flight on cancel) |
| Pairing | Success → alert not `#error`; code LTR text |
| `showError` | When busy → in-layer alert, not `#error` |

Regex / source-text greps **never** count as proof.

### Playwright (real Chromium)

| Test | Viewport | Assert |
| --- | --- | --- |
| C9 open → Back | 390 px phone | Closes layer; stays `/operator/`; path+hash unchanged |
| C9 open → dismiss → Back | 390 + ≥600 | Next Back matches pre-open behaviour; no dead entry |
| C9 busy Back | 390 | No close / no leave; after complete, one Back cancels; no dead entry |
| C9 cycles | 390 | No history accumulation |
| C9 toast | any | No history entry |
| C9 reload | any | No stale layer reopen |
| Overflow | 390 | `scrollWidth <= innerWidth` with long name/error |
| Desktop layout | ≥600 | Centred dialog (not bottom sheet) |
| Existing F4 E2E | as today | `OperatorPanelE2eTests.cs:906`, `:937` pick radio destination instead of `page.Dialog`; **keep existing assertions** |

---

## Project structure (this feature)

```text
specs/010-s51-04-cp-layer/
├── spec.md
├── clarify-questions.md
├── follow-ups.md
├── plan.md                 # this file
├── research.md
├── quickstart.md
└── contracts/
    └── cp-layer-api.md

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{cp-layer.js,index.html,app.js}
tests/GameClub.Server.Tests/Scripts/s51-04-*.mjs
tests/GameClub.Server.Tests/S51_04_*Tests.cs
tests/GameClub.Server.Tests/OperatorPanelE2eTests.cs  # F4 lines only
```

**Structure decision**: operator static JS + existing Server.Tests harness; no new projects.

## Complexity tracking

None — no constitution violations.

## Stop

Plan complete. **Do not** run `/speckit.tasks` or `/speckit.implement` in this stage.
)
