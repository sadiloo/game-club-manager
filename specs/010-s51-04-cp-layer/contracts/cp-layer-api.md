# Contract — cp-layer JS API (S51-04)

Pinned signatures from Ui/Ux v2.8 §8.1–8.3. S51-04 ships these; money/number **field widgets** deferred (Q11 A) but `cpForm` must still support the F4 radio list + checkbox + warning.

## Public APIs

```js
cpConfirm({
  title, body?, warning?,
  confirmLabel, cancelLabel = "انصراف",
  tone = "default" | "danger",
  onConfirm?: async () => void,
}) → Promise<boolean>

cpPrompt({
  title, body?, warning?, confirmLabel,
  field: FieldSpec,
  onSubmit?: async (value) => void,
}) → Promise<value | null>

cpForm({
  title, body?, warning?, confirmLabel, tone = "default" | "danger", wide = false,
  fields: FieldSpec[],
  validate?: (values) => ({ [name]: string } | { _form: string } | null),
  onSubmit?: async (values) => void,
}) → Promise<values | null>

cpPick({ title, body?, items, emptyText }) → Promise<item | null>

cpAlert({
  title, body?, tone = "info" | "danger",
  rows?, emptyText?, okLabel = "بستن", wide = false,
}) → Promise<void>

cpToast({ tone = "success" | "info" | "error", text }) → void
```

### `onSubmit` / `onConfirm` (§8.2)

- Without callback: resolve and close immediately.
- With callback: enter busy (C6); resolve+close on completion; on throw show `err.message` (via Q7 hybrid) inside layer and stay open.
- Every server-request flow **must** use the callback.

### `showError` routing (C7 / Q7 / §8.3)

```js
function showError(msg) {
  if (cpLayer.active && cpLayer.active.busy) {
    cpLayer.active.setServerError(normalizeLayerError(msg));
    return;
  }
  document.getElementById("error").textContent = msg || "";
}
```

`normalizeLayerError`: if message is Persian (pass-through, keep SHOW_CODE suffix); if English-only / empty / unknown → «کار انجام نشد. دوباره تلاش کنید.» and `console` the raw English.

## Pure helpers (C10 / C11)

| Export | Behaviour |
| --- | --- |
| `cpParseMoney(raw)` | C10 rules; result distinguishes reject reason (`empty` \| `format` \| `leadingZero` \| `tooLong` \| `zero`) and never returns cleaned value on invalid |
| `cpParseInt(raw)` | C11 integer: FA/AR/LA digits; leading zeros OK; reject separators/other; >15 digits reject; reason on fail |
| `cpJalaliIsLeapYear(jy)` | ≡ `.NET PersianCalendar.IsLeapYear` |
| `cpJalaliDaysInMonth(jy, jm)` | 31 / 30 / 29\|30 Esfand |
| `cpJalaliIsValidDate(jy, jm, jd)` | year 4 digits; month 1–12; day in month; 30 Esfand only if leap |

Exact JS return shape (e.g. `{ ok: true, value }` / `{ ok: false, reason }`) is implement detail; must satisfy C10/C11 and be unit-testable from Node/jsdom.

## Minimal FieldSpec for S51-04 (Q11 A)

Required this slice:

- Radio group (F4 destinations) — may be a dedicated field kind or first-class `cpForm` option; rows: name + id, none preselected, primary disabled until selected.
- Checkbox (F4 «ایستگاه مبدأ خراب»).
- Confirm / alert / toast chrome (no free-text money widgets).

`cpPrompt` / money FieldSpec widgets: ship stub or omit UI until S51-05..07, but **do not** break the public function presence if Ui/Ux lists them — prefer implementing the function shell that can open a minimal text field **only if** needed for API completeness tests; product flows must not use money widgets yet. Preferred: implement `cpConfirm`, `cpForm` (radio+checkbox+warning), `cpAlert`, `cpToast` fully; `cpPrompt`/`cpPick` may be thin stubs that throw/`console` “not in S51-04” **only if** no test requires them — C17 does not require money prompts. Plan default: **implement `cpConfirm`, `cpForm`, `cpAlert`, `cpToast` + helpers; add `cpPrompt`/`cpPick` as no-op-safe stubs returning `null` with a documented follow-up**, unless a selftest needs fuller behaviour for queueing/one-layer (then minimal shell without money kind).
