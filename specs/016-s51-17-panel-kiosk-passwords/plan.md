# Implementation Plan: S51-17 Operator panel «رمزهای کیوسک» (kiosk-pw slice B)

**Branch**: `cursor/s51-17-panel-kiosk-passwords` | **Date**: 2026-12-19 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/016-s51-17-panel-kiosk-passwords/spec.md` (LOCK-1 C1–C12 + clarify Q1–Q7 locked).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords`. **Review** locks concrete app-code mutants from the candidate list below before Stage 3.

**Base**: `main` `ed3f35b9556c5864d1236842149de541b4ec9e1e`; Stage 1 commit `8b9b49ce1f9062a9b0498e57a9d3d4214465f0cc`. File:line citations are for that main tree unless noted.

**Clarify answers**: recorded verbatim in `spec.md` § Clarifications — **بن**, **2026-12-19 20:06 Tehran**, message id **`ask-jbkrse`** (Q1–Q7 all **A**).

## Summary

Add Manager/Owner-only in-page section «رمزهای کیوسک» to the operator panel: two independent password cards (create/replace, **no «رمز فعلی»**, no confirm dialog), wired to existing `GET`/`PUT /api/operator/kiosk-credentials`, with reject-only validation, secret hygiene, safe text rendering, and mid-session `403` wipe. Dynamic JS mount after `#pllIpLocksSection` (Q1 A / Q3 A); section-only chrome (Q4 A); `api({ suppressError: true, signal })` + AbortController timeout (Q2 A / Q5 A). Prove with jsdom `s51-17-*.mjs` + new Playwright `S51_17_KioskPasswordsPanelE2eTests.cs` (Q7 A). **Zero** `cp-layer.js` (Q6 A), **zero** C# / EF / CI / `package*.json`.

## Technical context

| Item | Value |
| --- | --- |
| Language | Browser JS (operator `wwwroot`) + C# **tests only** |
| Runtime | Served static files from ASP.NET; jsdom ^24 (existing) for selftests |
| Layout | Mobile-first 390; content max-width 440 @ ≥768 (Ui/Ux §4 visual) |
| Storage | N/A (no DB / no EF; server already stores hashes) |
| Testing | `Scripts/s51-17-*.mjs` via `NodeScriptRunner`; Playwright E2E in **new** `S51_17_KioskPasswordsPanelE2eTests.cs` |
| Dependencies | No new npm/NuGet; no `package*.json` edits |
| CSS home | Scoped `.kioskpw-*` (or equivalent) classes in `index.html` only — **no** `cp-layer.js` / no new CSS file |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | After `#pllIpLocksSection` (else last child of `#managerPanel`); destroy like PLL; GET only when mounted | `kioskpwRefreshForRole` insertAfter / appendChild |
| Q2 A | `suppressError: true` + AbortController on GET **and** PUT @ `PENDING_ACTION_TIMEOUT_MS` | `kioskpwApi` / fetch wrapper |
| Q3 A | Dynamic ensure/destroy; CSS in `index.html` | No static section markup in HTML body |
| Q4 A | Section-only §5.1; no chip row | No «کاربران» control |
| Q5 A | AbortError→timeout; TypeError→offlinePanel; HTTP→readFail/C8 (403→role) | Central `kioskpwClassifyError` |
| Q6 A | Zero `cp-layer.js` | Local Persian/text helpers in `app.js` only |
| Q7 A | New `S51_17_KioskPasswordsPanelE2eTests.cs` | Do not expand `OperatorPanelE2eTests.cs` |

## Locked Persian copy (verbatim — zero invention)

Same table as `spec.md` § Locked Persian. Tray-only keys **out**: `kioskpw.err.offline`, `kioskpw.err.generic`, `kioskpw.err.relogin`.

| Key | Exact string |
| --- | --- |
| `kioskpw.title` | رمزهای کیوسک |
| `kioskpw.body` | کیوسک‌ها رمز تازه را با اتصال بعدی می‌گیرند. |
| `kioskpw.manager.title` / `kioskpw.operator.title` | رمز مدیر کیوسک / رمز اپراتور کیوسک |
| `kioskpw.status.set` / `.unset` | ساخته شده / هنوز ساخته نشده |
| `kioskpw.manager.desc` | کیوسک‌ها در راه‌اندازی اول همین رمز را می‌پرسند. منوی مدیر کیوسک هم با همین رمز باز می‌شود. |
| `kioskpw.operator.desc` | منوی اپراتور کیوسک با این رمز باز می‌شود. |
| `kioskpw.field.new` / `.hint` / `.repeat` | رمز تازه / دست‌کم ۶ نویسه؛ فقط حرف لاتین و رقم. / تکرار رمز تازه |
| `kioskpw.btn.create` / `.change` / `.saving` | ساختن رمز / عوض کردن رمز / در حال ذخیره… |
| `kioskpw.loading` | در حال خواندن… |
| `cp.retry` | تلاش دوباره |
| `kioskpw.err.newEmpty` / `.repeatEmpty` | رمز تازه را وارد کنید. / رمز تازه را دوباره وارد کنید. |
| `kioskpw.err.tooShort` / `.charset` / `.mismatch` | رمز باید دست‌کم ۶ نویسه باشد. / رمز فقط حرف لاتین و رقم می‌پذیرد. / دو رمز یکی نیستند. |
| `kioskpw.err.mustDiffer` | رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند. |
| `kioskpw.warn.caps` | کلید ⁨Caps Lock⁩ روشن است. |
| `kioskpw.err.persianLayout` | زبان صفحه‌کلید فارسی است. رمز فقط حرف لاتین و رقم می‌پذیرد. |
| `kioskpw.saved` | ذخیره شد. با اتصال بعدی کیوسک اعمال می‌شود. |
| `kioskpw.err.offlinePanel` | سرور در دسترس نیست. اتصال را بررسی کنید. |
| `cp.err.generic` | کار انجام نشد. دوباره تلاش کنید. |
| `kioskpw.err.role` | فقط مدیر یا مالک می‌تواند رمزهای کیوسک را بسازد یا عوض کند. |
| `kioskpw.eye.show` / `.hide` | نمایش رمز / پنهان کردن رمز |
| `cp.err.timeout` | زمان درخواست تمام شد؛ دوباره تلاش کنید. |
| `kioskpw.err.readFail` | وضعیت رمزها خوانده نشد. |

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 + Q1–Q7 | PASS — open slots filled only |
| No invented Persian | PASS — table above |
| Track P scope | PASS — allow-list below; Q6 A zero `cp-layer.js` |
| No «رمز فعلی» | PASS — C3 / v2.2 |
| Safe text anti-SEC-U1 | PASS — textContent / createTextNode only |
| TDD C10 | PASS — jsdom + Playwright; no regex proof; no Skip |
| Server read-only | PASS — zero `src/**/*.cs` |
| Complexity | Extend `app.js` + CSS + tests only |

---

## Exact file allow-list (later implement)

### Product (ONLY these — Stage 3)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | All kioskpw logic: ensure/destroy/refresh, GET/PUT, validation, cards, states (boundaries below) |
| `src/GameClub.Server/wwwroot/operator/index.html` | Scoped CSS for section/cards/fields/badges/spinner/eyes only |

### Tests (Stage 3)

| Path | Change |
| --- | --- |
| `tests/GameClub.Server.Tests/Scripts/s51-17-*.mjs` (new) | Real-DOM jsdom coverage C1–C9 |
| `tests/GameClub.Server.Tests/S51_17_*JsTests.cs` (new) | `NodeScriptRunner` wrappers |
| `tests/GameClub.Server.Tests/S51_17_KioskPasswordsPanelE2eTests.cs` (new) | Playwright C10 (Q7 A) |

### Spec dir

| Path | This stage |
| --- | --- |
| `specs/016-s51-17-panel-kiosk-passwords/**` | clarify record + plan + tasks |

### Forbidden (zero edits)

- `src/GameClub.Server/wwwroot/operator/cp-layer.js` (**Q6 A**)
- Any `src/**/*.cs`, Billing, EF migrations, Kiosk/Guard/Shell product code
- `.github/**`, `package.json` / `package-lock.json` (root or Scripts)
- `OperatorPanelE2eTests.cs` (Q7 A)
- Invented Persian; tray-only keys; chip chrome; «رمز فعلی»

---

## Architecture — exact `app.js` function / state boundaries

All new symbols live in `app.js` (IIFE or top-level next to PLL block ~`:4379+`). Do **not** edit `cp-layer.js`. Wire hooks into existing login / `refreshCafeSettingsUi` / role paths beside `pllRefreshForRole` calls (`app.js:895`, `:3329–3330`).

### State (module-level)

| Symbol | Role |
| --- | --- |
| `kioskpwRoot` | Current `#kioskPasswordsSection` element or `null` |
| `kioskpwStatus` | Last successful `{ managerSet, operatorSet }` or `null` |
| `kioskpwGetInFlight` | AbortController / generation token for GET |
| `kioskpwPutInFlight` | `Map<"manager"\|"operator", AbortController>` — per-card busy |
| `kioskpwCardState` | Per-role: eye shown flags, field error keys, advisory flags, result kind, badge mode |

**Secret rule**: never store password strings in module state after submit success or 403 wipe; clear input `.value` and drop references.

### Constants / copy

| Symbol | Role |
| --- | --- |
| `KIOSKPW_COPY` (or individual `const`s) | Exact locked Persian table (keys above) |
| Timeout | Reuse `PENDING_ACTION_TIMEOUT_MS` (`app.js:21`); honour `window.__pendingActionTimeoutMs` |

### Lifecycle (Q1 A / Q3 A / C1)

| Function | Responsibility |
| --- | --- |
| `kioskpwIsMgrRole(role)` | `Manager` \| `Owner` |
| `kioskpwRefreshForRole(role)` | Non-mgr → `kioskpwDestroyUi()`; mgr → `kioskpwEnsureUi()` + `kioskpwLoadStatus({ initial: true })` |
| `kioskpwEnsureUi()` | If section missing: create `<section id="kioskPasswordsSection" aria-labelledby="kioskPasswordsTitle">` with header (`kioskpw.title`), body help (`kioskpw.body`), loading/error hosts, two card hosts; **insert after** `#pllIpLocksSection` when present else `mgr.appendChild`; **no chip row** (Q4 A) |
| `kioskpwDestroyUi()` | Clear secrets from DOM/memory; `remove()` section; null roots; abort in-flight GET/PUT |
| `kioskpwShowForbidden()` | Mid-session 403 path: destroy cards/inputs, clear secrets, render Danger `kioskpw.err.role` inside section host (or residual banner host), **no** retry button (C1) |

Call `kioskpwRefreshForRole(currentRole)` from the same sites as `pllRefreshForRole` (login success + `refreshCafeSettingsUi`).

### Transport (Q2 A / Q5 A)

| Function | Responsibility |
| --- | --- |
| `kioskpwTimeoutMs()` | `window.__pendingActionTimeoutMs ?? PENDING_ACTION_TIMEOUT_MS` |
| `kioskpwWithTimeout(run)` | `AbortController` + `setTimeout` abort; invoke `run(signal)`; clear timer |
| `kioskpwApi(path, options)` | Thin wrapper: `api(path, { ...options, suppressError: true, signal })` |
| `kioskpwClassifyError(err, { phase: "get"\|"put" })` | **Q5 A**: `AbortError` → `{ kind: "timeout", message: cp.err.timeout }`; `TypeError` / no `status` → `{ kind: "offline", message: kioskpw.err.offlinePanel }`; `status===403` → `{ kind: "forbidden" }`; GET other HTTP → `{ kind: "readFail", message: kioskpw.err.readFail }`; PUT → C8 mapping (below) |
| `kioskpwIsPersianText(s)` | Local ASCII/Persian heuristic in `app.js` (do **not** import from `cp-layer.js`) — used for C8 “server Persian message” |
| `kioskpwLoadStatus(opts)` | Show loading (C2); `GET /api/operator/kiosk-credentials` via `kioskpwWithTimeout`+`kioskpwApi`; on success render cards; on forbidden → `kioskpwShowForbidden`; on offline/timeout → offlinePanel+retry; else readFail+retry |
| `kioskpwSaveRole(role)` | Validate card; if errors → focus first invalid, **0 PUT**; else busy that card only; `PUT /api/operator/kiosk-credentials/{role}` body **`{ newPassword }` only**; handle 204 / C8 |

### Validation & advisories (C4)

| Function | Responsibility |
| --- | --- |
| `kioskpwValidateNew(val)` | Order: empty → `newEmpty`; `length < 6` → `tooShort`; `!/^[A-Za-z0-9]+$/.test(val)` → `charset`; **no trim / no digit convert** |
| `kioskpwValidateRepeat(newVal, repeatVal)` | Empty → `repeatEmpty`; char-by-char mismatch → `mismatch` |
| `kioskpwValidateCard(role)` | Run both; may set both errors; return first invalid field |
| `kioskpwOnRepeatBlur(role)` | If both non-empty and differ → show `mismatch` immediately |
| `kioskpwUpdateCrossCardWarn()` | If both cards have identical non-empty «رمز تازه» → Warning `mustDiffer` (non-blocking) |
| `kioskpwUpdateCapsHint(field, ev)` | `getModifierState?.("CapsLock")` → `kioskpw.warn.caps` under focused field; error wins over advisory |
| `kioskpwUpdatePersianHint(field, val)` | Any `U+0600`–`U+06FF` in value → `kioskpw.err.persianLayout` advisory; clearing those chars clears hint; does **not** block submit (charset blocks on submit) |
| `kioskpwClearFieldErrorOnInput(role, which)` | Clears that field’s validation error + card result/server error on typing |

### Card render / a11y (C3 / C5 / C7 / C9)

| Function | Responsibility |
| --- | --- |
| `kioskpwRenderCards(status)` | Two `role="group"` cards; badges Free/Pause; buttons create/change; **no** timestamps; **no** current-password field; **no** confirm dialog |
| `kioskpwSetBadge(role, set)` | Pause «هنوز ساخته نشده» / Free «ساخته شده»; icon `aria-hidden="true"` |
| `kioskpwSetBusy(role, busy)` | Disable that card’s inputs/eyes/button; button spinner + `kioskpw.btn.saving` + `aria-busy`; other card untouched |
| `kioskpwToggleEye(input, btn)` | `password`↔`text`; `aria-label` show/hide; touch ≥44×44 |
| `kioskpwClearCardSecrets(role)` | `value=""` both inputs; reset eyes to `password`; drop JS refs |
| `kioskpwSetResult(role, { kind, message })` | Success → `role="status"` `aria-live="polite"` `kioskpw.saved`; error → `role="alert"`; **textContent only** |
| `kioskpwApplyPutSuccess(role)` | Clear secrets; badge Free; button change; saved line; focus button; **no toast** |
| `kioskpwApplyPutError(role, classified)` | C8: `must_differ` / format under «رمز تازه»; offline/timeout/generic on result line; badge unchanged; inputs kept (except 403 → destroy) |
| `kioskpwText(el, s)` / `kioskpwTextNode(s)` | Safe text helpers — **never** `innerHTML` for dynamic/server strings |

### PUT error mapping (C8) — inside `kioskpwApplyPutError` / `kioskpwClassifyError`

| Condition | UI |
| --- | --- |
| `400` + `kiosk_passwords_must_differ` | Under «رمز تازه»: Persian `message` or `kioskpw.err.mustDiffer`; focus new |
| Other `400` | Under «رمز تازه»: Persian `message` if Persian; else re-run `kioskpwValidateNew` → tooShort/charset; else `cp.err.generic`; English → `console` only (**never** log password) |
| `403` | `kioskpwShowForbidden` |
| Offline / TypeError | Result Danger `offlinePanel`; keep inputs |
| `AbortError` | Result Danger `cp.err.timeout`; keep inputs |
| `401` / `500` / other | Result Danger: Persian `message` or `cp.err.generic`; `#error` empty |

### Integration points (existing code — surgical hooks only)

| Site | Change |
| --- | --- |
| Login success after `pllRefreshForRole` (`~:895`) | Also `kioskpwRefreshForRole(currentRole)` |
| `refreshCafeSettingsUi` after PLL (`~:3329`) | Also `kioskpwRefreshForRole(isMgr ? currentRole : "Operator")` |
| Optional logout / session reset paths | Ensure destroy if any exist that clear manager UI |

Do **not** alter `api()` itself beyond calling it with options; do not change PLL functions except ordering coexistence (insert after PLL section).

---

## CSS (`index.html`) — scoped only

Add classes for: section padding/gap, card surface/border/radius, field `dir=ltr`, eye hit-target 44×44, badge Free/Pause tones, spinner, inline Danger/Warning, result Free/Danger, disabled busy, desktop max-width 440. Prefer existing panel CSS variables/tokens where present; do not invent new Persian in CSS `content:`.

---

## Test matrix (C10)

Regex / source-text greps **never** count. Zero `Skip =`. Prior `s51-02..s51-07` stay green.

### jsdom (`Scripts/s51-17-*.mjs` + `S51_17_*JsTests.cs`)

| Assert | Maps |
| --- | --- |
| Manager mounts section after PLL (or last); GET fired once | C1, Q1 A, Q3 A |
| Operator: no section, 0 GET | C1 |
| Loading hides cards; spinner + `kioskpw.loading` | C2 |
| GET offline → offlinePanel + retry; readFail + retry; retry → loading | C2, Q5 A |
| 4 badge combos; no timestamps; no current-password; no confirm | C3 |
| Validation order empty→short→charset; reject-only spaces/Persian digits | C4 |
| Blur mismatch; dual field errors; 0 PUT until valid | C4 |
| Caps Lock advisory; Persian layout advisory; cross-card warn non-blocking | C4 |
| Eye toggle + aria-labels; a11y roles | C5 |
| Busy: card A disabled, card B free; double-click → 1 PUT | C6 |
| AbortError → timeout copy; keep values | C6, Q5 A |
| 204: clear fields/eyes; badge Free; saved line; no toast; payload `{ newPassword }` only | C7 |
| 400 must_differ under new; format fallback; 401/500 generic; badge unchanged | C8 |
| 403 wipe secrets + role message, no retry | C1/C8 |
| Secret hygiene spies: no storage/console/URL with password | C7 |
| XSS `<img onerror>` in server message → text only | C9 |
| `suppressError`: `#error` empty on handled failures | Q2 A |
| Zero chip row «کاربران» | Q4 A |

### Playwright (`S51_17_KioskPasswordsPanelE2eTests.cs`)

| Assert | Maps |
| --- | --- |
| Manager/Owner create both roles → 204, badges Free, reload persistence | C10 / US1 |
| Replace existing password (no confirm / no current field) | C3 / US2 |
| `400 kiosk_passwords_must_differ` shown under «رمز تازه» | C8 |
| Operator: section absent; optional direct API still 403 | C1 |

---

## Candidate app-code mutants (for **review** to lock before implement)

Mutants target **wwwroot** app code only (`app.js` / `index.html` CSS behaviour). **Review** selects/locks the concrete set after this plan; Stage 3 kills the locked set. This list is not yet authoritative.

| ID | Intent (function / boundary) | Suggested kill |
| --- | --- | --- |
| M-ROLE-OPERATOR-GET | Mount section or fire GET for Operator (`kioskpwRefreshForRole`) | C1 Operator 0 GET |
| M-ROLE-403-NO-WIPE | Mid-session 403 leaves inputs/secrets (`kioskpwShowForbidden`) | C1/C8 wipe |
| M-ANCHOR-WRONG | Append without respecting `#pllIpLocksSection` (Q1 A) | Q1 A insertAfter |
| M-CHIP-CHROME | Add «کاربران» chip row (Q4 A) | Q4 A absent |
| M-GET-SHOW-CARDS-LOADING | Cards visible during loading (`kioskpwLoadStatus`) | C2 |
| M-GET-WRONG-COPY | offline vs readFail swapped (Q5 A) | C2 / Q5 A |
| M-VALIDATE-TRIM | Trim spaces or convert Persian digits (`kioskpwValidateNew`) | C4 reject-only |
| M-VALIDATE-ORDER | Skip empty/short before charset | C4 order |
| M-BLUR-SKIP | No blur mismatch | C4 |
| M-CROSS-BLOCK | Cross-card warn blocks PUT | C4 advisory |
| M-CARD-COUPLE | Disable card B while A busy (`kioskpwSetBusy`) | C3/C6 independence |
| M-PAYLOAD-REPEAT | Send `repeatPassword` / both fields in JSON (`kioskpwSaveRole`) | C7 |
| M-204-LEAK | Leave password in input/memory after 204 (`kioskpwApplyPutSuccess`) | C7 |
| M-204-EYE | Fail to reset eye to `password` | C7 |
| M-LOG-SECRET | `console.*` / storage / URL with password | C7 hygiene spy |
| M-SUPPRESS-OFF | Call `api` without `suppressError: true` (Q2 A) | Q2 A `#error` empty |
| M-NO-TIMEOUT | No AbortController on GET/PUT (Q2 A) | Q2 A / C6 |
| M-MUST-DIFFER-PLACE | Put must_differ on result line not under «رمز تازه» | C8 |
| M-BADGE-ON-FAIL | Change badge on failed PUT | C8 |
| M-ENGLISH-LEAK | Show raw English 500 instead of `cp.err.generic` | C8 |
| M-INNERHTML | `innerHTML` for server/dynamic text (`kioskpwText`) | C9 / SEC-U1 |
| M-CURRENT-PW | Add «رمز فعلی» field | C3 |
| M-CONFIRM-DIALOG | Add replace confirm | C3 |
| M-CP-LAYER-TOUCH | Edit `cp-layer.js` (Q6 A) | Q6 A allow-list |
| M-CS-TOUCH | Edit any `src/**/*.cs` | Track P fence |

**Explicit note:** Stage 3 does not start until (1) review locks mutants, (2) develop writes `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords`.

---

## Project structure (this feature)

```text
specs/016-s51-17-panel-kiosk-passwords/
├── spec.md
├── clarify-questions.md
├── plan.md                 # this file
└── tasks.md                # /speckit.tasks

# Later implement (not this commit):
src/GameClub.Server/wwwroot/operator/{app.js,index.html}   # NOT cp-layer.js
tests/GameClub.Server.Tests/Scripts/s51-17-*.mjs
tests/GameClub.Server.Tests/S51_17_*JsTests.cs
tests/GameClub.Server.Tests/S51_17_KioskPasswordsPanelE2eTests.cs
```

**Structure decision**: extend operator static JS + CSS + existing Server.Tests harness; new focused E2E file; no new projects; no `cp-layer.js`.

## Complexity tracking

None — no constitution violations. Largest surface is validation + dual-card state in `app.js`; isolated behind `kioskpw*` prefix.

## Analyze note

`/speckit.analyze` (this Stage 2): zero contradictions found among `spec.md` (Q1–Q7 A), this `plan.md`, `tasks.md`, LOCK-1 criteria (`9ddcbb20…`), and Ui/Ux v2.2 (`7d63a1a4…`) — see tasks Stop / analyze checklist.

## Stop

**HARD STOP.** Do not implement. Do not push. Do not open a PR. Await review mutant lock + `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords`.
