# /speckit.clarify — 016-s51-17-panel-kiosk-passwords (unanswered)

**Feature dir**: `specs/016-s51-17-panel-kiosk-passwords`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS** / **PERSIAN UI COPY**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCK-1 criteria C1–C12 are frozen. These questions only choose details that C1–C12 / Ui/Ux v2.2 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

**Sources**: LOCK-1 clarify candidates **Q1** / **Q2** + ambiguities found on `main` `ed3f35b9556c5864d1236842149de541b4ec9e1e` during Stage 1 inspection (`index.html`, `app.js`, `cp-layer.js`, `KioskInstallerControllers.cs`, `KioskCredentialService.cs`, `OperatorPanelE2eTests.cs`, `KioskCredentialsApiTests.cs`, pinned Ui/Ux v2.2).

**Settled (do not re-ask)** — see `spec.md` § Settled: panel-only / no kiosk rule; **no «رمز فعلی»** on panel; zero C#/EF/CI/`package*.json`; timestamps hidden; no replace-confirm; Operator sees nothing; tray-only keys out; invented Persian = defect; mutants after plan.

---

## BUSINESS

None.

---

## TECHNICAL (بن)

### Q1. DOM anchor inside `#managerPanel` (LOCK-1 candidate)

**Tag**: TECHNICAL (بن)

**Context**: Ui/Ux v2.2 §4 places «رمزهای کیوسک» as an independent manager item **درست بعد از «کاربران»**. On `ed3f35b9`, `index.html` has **no** «کاربران» nav tab or section. `#managerPanel` (`index.html:240–278`) holds manager buttons + catalog/pc-rates panels. The closest existing dynamically managed manager subsection is `#pllIpLocksSection`, created by `pllEnsureUi()` via `mgr.appendChild(section)` (`app.js:4384–4443`) and destroyed for non-Manager/Owner by `pllRefreshForRole` (`:4591–4600`). C1 defers exact mount point to this question.

**Options**

- **A)** Mount `<section id="kioskPasswordsSection" aria-labelledby="kioskPasswordsTitle">` inside `#managerPanel` **immediately after** `#pllIpLocksSection` when that node exists (else append as last child of `#managerPanel`); destroy/remove on non-Manager/Owner the same way `pllRefreshForRole` destroys PLL UI; auto-`GET` only when mounted for Manager/Owner.
- **B)** Append as the **last child** of `#managerPanel` always (ignore PLL sibling order); still destroy on non-Manager/Owner and auto-`GET` only when mounted.
- **C)** بن names an exact insertion point / sibling id / static vs dynamic host that still satisfies C1 (agent must not invent a third DOM home).

**Impact**: Chooses where Managers see the section relative to «قفل‌های IP» and other manager controls; wrong anchor can hide the section below the fold or break role teardown.

---

### Q2. `api()` `suppressError` + AbortController timeout (LOCK-1 candidate)

**Tag**: TECHNICAL (بن)

**Context**: C2/C6/C8 require in-section / in-card errors with global `#error` kept clean, and PUT busy abort after `PENDING_ACTION_TIMEOUT_MS` (15000, `app.js:21`). Today's `api()` (`app.js:209–245`) supports `{ suppressError: true }` (skips `showError(msg)` paint; still clears `#error` unless `background: true`) and forwards unknown options (including `signal`) to `fetch`. `runPendingListAction` (`:1082–1094`) already wraps work in `AbortController` + timeout. Criteria asks to confirm this wiring for kiosk-credentials.

**Options**

- **A)** Confirm: every `GET`/`PUT /api/operator/kiosk-credentials` goes through `api(..., { suppressError: true, signal })` (or equivalent) so `#error` stays empty of raw failures; PUT (and optionally GET) uses `AbortController` aborted at `PENDING_ACTION_TIMEOUT_MS` (honour `window.__pendingActionTimeoutMs` override like `:1078–1081`); timeout → exit busy, keep typed values, show `cp.err.timeout` «زمان درخواست تمام شد؛ دوباره تلاش کنید.» (or `kioskpw.err.offlinePanel` when classified as offline per Q5).
- **B)** Same `suppressError: true` for GET/PUT, but **no** AbortController timeout wrapper (rely on browser/network only); C6 timeout branch then only applies if the environment surfaces an abort some other way — would need an explicit LOCK-1 carve if C6 stays as written.
- **C)** بن specifies an exact helper signature (e.g. reuse `runPendingListAction` shape vs a dedicated `kioskpw` wrapper) including whether GET also times out; agent must not invent.

**Impact**: Controls whether mid-flight hangs leave the card stuck in «در حال ذخیره…» and whether raw API errors leak into `#error`.

---

### Q3. Mount strategy: static HTML vs dynamic ensure/destroy

**Tag**: TECHNICAL (بن)

**Context**: PLL builds `#pllIpLocksSection` entirely in JS (`pllEnsureUi` / `pllDestroyUi`). `#managerPanel` static markup in `index.html` has no kiosk-passwords nodes today. C1 requires zero Operator DOM for the section. Either approach can satisfy C1 if teardown is correct; choice affects jsdom fixtures and CSS placement.

**Options**

- **A)** **Dynamic ensure/destroy** (PLL-like): create the section in JS on Manager/Owner refresh; `remove()` on Operator / logout-equivalent; CSS classes live in `index.html`.
- **B)** **Static markup** in `index.html` inside `#managerPanel`, hidden/removed/emptied for Operator via role refresh (never leave password inputs in Operator DOM).
- **C)** بن names a hybrid (e.g. static empty `<section>` host + JS-filled cards) that still satisfies C1 secret wipe and Operator «sees nothing».

**Impact**: Affects how selftests bootstrap the DOM and how thoroughly Operator “sees nothing” is enforced (hidden vs absent nodes).

---

### Q4. Manager chip/tab chrome from Figma («کاربران» | «رمزهای کیوسک»)

**Tag**: TECHNICAL (بن)

**Context**: Ui/Ux v2.2 §4 / §12 Figma frames show a two-chip row (`CP/Chip`): «کاربران» (unselected) and «رمزهای کیوسک» (selected). «حساب من» / «کاربران» content is **out of scope** for this slice (v2.2 §1 / §15). On `ed3f35b9` the panel has no chip/tab primitive for manager subsections. C1 only requires the passwords section itself.

**Options**

- **A)** **Section-only**: render section header + body per §5.1; **no** «کاربران»/«رمزهای کیوسک» chip row in the live panel (Figma chips remain design reference).
- **B)** **Visual chip chrome only**: show the two chips with «رمزهای کیوسک» selected; «کاربران» chip is non-navigating (no Users page) and introduces **no** new Persian beyond the two labels already named in v2.2.
- **C)** بن specifies exact chrome (including whether «کاربران» is omitted, disabled, or linked later) without inventing extra user-visible sentences.

**Impact**: A minimises UI surface and avoids a dead «کاربران» control; B matches Figma chrome; C if neither fits manager IA.

---

### Q5. Classifying GET/PUT transport failures (`offlinePanel` vs `readFail` vs timeout)

**Tag**: TECHNICAL (بن)

**Context**: C2 maps GET network/offline/timeout → `kioskpw.err.offlinePanel`; other non-403 HTTP → `kioskpw.err.readFail`. C6/C8 map PUT abort/timeout → timeout copy (or offline per Ui/Ux §6.8/§6.10). Today's panel often treats `e.name === "AbortError"` as timeout and `e instanceof TypeError` as network (`app.js:1093–1096`). `api()` throws `Error` with `status`/`code` for HTTP failures (no status on pure fetch failure).

**Options**

- **A)** **Mirror existing panel heuristics**: `AbortError` → timeout string (`cp.err.timeout`); `TypeError` / failed fetch without `status` → `kioskpw.err.offlinePanel`; HTTP non-OK with `status` → GET `readFail` (unless 403) / PUT per C8 table.
- **B)** Treat **both** `AbortError` and `TypeError` as `kioskpw.err.offlinePanel` for this section (timeout copy unused unless Ben names when it appears).
- **C)** بن supplies an exact decision table (error shape → copy key) that still satisfies C2/C6/C8; agent must not invent.

**Impact**: Determines which Persian line operators see on hung vs disconnected requests; must stay consistent between GET retry and PUT card result.

---

### Q6. May `cp-layer.js` change in this slice?

**Tag**: TECHNICAL (بن)

**Context**: Allow-list permits `cp-layer.js` **only if** a shared helper is genuinely needed. `cp-layer.js` already exports/`isPersianText` and `FALLBACK_ERR` / `TIMEOUT_MSG` (`:5–6`, `:21`). It has **no** password FieldSpec / eye toggle today. C4–C5 password UX can be built with plain DOM in `app.js` + CSS in `index.html` without new layer primitives. Broadening `cpForm` password kinds risks S51-04…07 regressions.

**Options**

- **A)** **Zero `cp-layer.js` edits**: implement password cards entirely in `app.js` + `index.html`; duplicate or locally inline only what is required for Persian detection / timeout strings already locked (no new shared API).
- **B)** **Minimal shared read-only reuse**: export or call existing `isPersianText` / timeout/`cp.err.generic` helpers from `cp-layer.js` with **no** new password field kinds; still zero change to layer open/history behaviour.
- **C)** بن authorises a **named** minimal `cp-layer.js` diff (exact symbols) that still forbids new FieldSpec kinds unless listed; agent must not invent a password-widget framework.

**Impact**: A keeps Track P blast radius smallest; B avoids duplicating Persian detection; C only if Ben wants shared primitives now.

---

### Q7. Playwright E2E home for C10

**Tag**: TECHNICAL (بن)

**Context**: C10 requires real-Chromium Playwright E2E for Manager/Owner create+replace, reload persistence, `400 kiosk_passwords_must_differ` UI, and Operator zero-section. Existing panel E2E lives mainly in `OperatorPanelE2eTests.cs` (large) with smaller feature files like `S51_05_WalletFormsHistoryE2eTests.cs` / `PanelLoginLockUiE2eTests.cs`. Server API coverage already exists in `KioskCredentialsApiTests.cs` (must not be weakened).

**Options**

- **A)** New focused file `tests/GameClub.Server.Tests/S51_17_KioskPasswordsPanelE2eTests.cs` (or similarly named) using the same Playwright + `GameClubWebApplicationFactory` patterns; do not expand unrelated cases inside `OperatorPanelE2eTests.cs`.
- **B)** Add S51-17 facts into `OperatorPanelE2eTests.cs` beside existing panel flows.
- **C)** بن names the exact test class file(s) and whether Owner is a separate fact or parameterised with Manager.

**Impact**: Reviewability and bisect cost; behaviour under C10 is identical if coverage is complete.

---

## PERSIAN UI COPY

None.

All user-visible Persian required by C1–C12 is already locked in Ui/Ux v2.2 §14, criteria citations, existing `cp.err.generic` / `cp.err.timeout` / `cp.retry` strings in `cp-layer.js`/`app.js`, or server `message` values from `KioskCredentialService` / `KioskCredentialsController`. Tray-only keys (`kioskpw.err.offline`, `kioskpw.err.generic`, `kioskpw.err.relogin`) must not appear. If a later answer to **Q4** needs any sentence beyond the two chip labels already named in v2.2, that sentence must be raised as a new PERSIAN UI COPY question before implement — do not invent it.

---

## Roster map

| Source | This file |
| --- | --- |
| criteria Q1 DOM anchor | **Q1** TECHNICAL |
| criteria Q2 suppressError + timeout | **Q2** TECHNICAL |
| Extra: static vs dynamic mount | **Q3** TECHNICAL |
| Extra: Figma chip chrome vs section-only | **Q4** TECHNICAL |
| Extra: offline/timeout classification | **Q5** TECHNICAL |
| Extra: `cp-layer.js` touch | **Q6** TECHNICAL |
| Extra: Playwright file home | **Q7** TECHNICAL |
| BUSINESS | **None** |
| PERSIAN UI COPY | **None** (see note above) |
