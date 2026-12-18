# Research — S51-04 cp-layer

## Current behaviour (main `3d7a9b76`)

- No `cp-layer.js`. Operator UI is `index.html` + monolithic `app.js` (3974 lines).
- F4: `window.prompt` for target id (`app.js:1212`) after optional ss14 game panel built with `innerHTML` (`:2445–2466`).
- OQ-15 targets fire immediately with no confirm (cancel bill, force logout, delete game, queue rejects).
- Pairing success paints `#error` via `showError` (`:1477`).
- No generic toast; `#pllSettingsSaved` is inline (unchanged this slice — Q10 A).
- Money parser today: `ss14ParseTomanInput` (`:2545`) — **must not change** (C10).
- Jalali conversion: server `api` (`:1742–1747`) — **must not change** (Q8 A).
- Tests: jsdom via `NodeScriptRunner` + Playwright `OperatorPanelE2eTests.cs` (F4 Dialog handlers `:906`, `:937`).

## Clarify decisions (locked)

| ID | Decision | Plan consequence |
| --- | --- | --- |
| Q1 A | Breakpoint **600 px** | CSS `@media (min-width: 600px)` centred dialog; below = bottom sheet |
| Q2 | Exact Persian for cancel-bill / delete / both reject queues | Wire strings verbatim; FSI/PDI around game title |
| Q3 A | Both pending queues | C2C + wallet reject confirms |
| Q4 A | Sticky error toast; Success/Info ~4 s | `cpToast` lifetime rules |
| Q5 A | Re-push on busy Back | History state machine |
| Q6 A | Pairing alert = normal C9 layer | One `pushState` / Back closes |
| Q7 C | Hybrid pass-through + §5.6 English fallback | Layer error helper |
| Q8 A | Leap/day helpers only | No client Jalali↔Gregorian |
| Q9 A | New mjs + C# wrappers + Playwright files OK | Test allow-list |
| Q10 A | `cpToast` API + tests only | No production toast call sites |
| Q11 A | Minimal FieldSpec UI | Radio/checkbox/confirm/alert/toast; no money widgets |
| Q12 A | Confirm first, then guard | Reject click → confirm → `bindPendingListAction` run |
| Q13 A | `name` else `id` | F19 / display helper |
| Q14 A | Six destination codes refresh list | F4 `onSubmit` error branch |
| Q15 C | Session panel = page content | Single scrim; nested sheet FOLLOW-UP |

## Why not alternatives

| Rejected | Why |
| --- | --- |
| 768 px breakpoint (Ui/Ux §3.1) | Q1 A locks 600 |
| Uniform 4 s error toast | Q4 A sticky |
| §5.6الف full ERROR_MAP in S51-04 | Q7 C hybrid pass-through |
| Move Jalali conversion client-side now | Q8 A |
| Wire `#pllSettingsSaved` to toast | Q10 A |
| Full money FieldSpec widgets | Q11 A → S51-05..07 |
| In-flight before reject confirm | Q12 A confirm-first |

## Export / testability

Ship `cp-layer.js` so browser loads it as a classic script (globals on `window`) **and** jsdom selftests can `import` pure helpers (or evaluate the file and read globals). Prefer a single file with:

```js
const api = { cpConfirm, cpPrompt, cpForm, cpPick, cpAlert, cpToast, cpParseMoney, cpParseInt, cpJalaliIsLeapYear, cpJalaliDaysInMonth, cpJalaliIsValidDate, /* … */ };
if (typeof module !== "undefined" && module.exports) module.exports = api;
Object.assign(typeof window !== "undefined" ? window : globalThis, api);
```

(Exact export shape is implement detail; plan requires both browser global and Node/jsdom access without `package.json` changes.)

## Leap-year equivalence

C11: match `.NET PersianCalendar.IsLeapYear`. Product already wraps that in `JalaliCalendar.IsLeapYear` (`src/GameClub.Billing/JalaliCalendar.cs:90`). Golden years from Billing tests (`ReviewFixesTests` / `InvoiceAndPaymentTests`):

| Year | Leap? |
| --- | --- |
| 1375 | yes |
| 1399 | yes |
| 1403 | yes |
| 1408 | yes |
| 1404 | no |
| 1407 | no |

Plan algorithm for JS: use the **33-year cycle** remainder set `{1, 5, 9, 13, 17, 22, 26, 30}` (standard .NET PersianCalendar leap rule). Table-driven tests must include the golden years above; if any future mismatch with `PersianCalendar` is found during implement, replace with the exact formula from the running .NET BCL — do not invent a third calendar.

Month lengths: 1–6 → 31; 7–11 → 30; 12 → 30 iff leap else 29. Year must be 4 digits; month 1–12; day in range.
