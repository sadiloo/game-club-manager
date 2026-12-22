# Implementation Plan: Hide void invoice button from Operator (Issue #27)

**Branch**: `cursor/operator-hide-void-button` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/046-operator-hide-void-button/spec.md` (**AC-1..AC-17**; **MI-1..MI-13**; **0 open clarify questions**; locked `@Ui/Ux` ruling + **OC-1..OC-5**). Locked criteria sha256 `ec077e10e5e5da4c4108735f3775c90b933c3268167f78f13c6bc5f2a8bd98ef`.

**Stage 3 implement** under Stage 2 **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-5`)**. **NO PR** this turn (`develop` opens PR).

**Base**: `main` `5cd9cb1d5acc8611261c8ee66cab853b920e9a80`.

**Clarify**: **0 open clarify questions**. `@Ui/Ux` ruling + **OC-1..OC-5** locked verbatim (بن + `@Ui/Ux`, `2026-12-22 10:44 Tehran`, `ask-cpl6xc`). No `clarify-questions.md`.

## Summary

**FULL gate** for Issue #27 (PR #5 re-review I3). On base `5cd9cb1d`, `#voidInvoiceBtn` ships without `hidden` and is never role-toggled, so every authenticated role (including Operator) sees Void while `OperatorBillService.VoidAsync` already 403s non-Manager/Owner. Manager-only peers (`#managerPanel`, `#cafeSettings`, `#reportsPanel`) already default-`hidden` and toggle via allow-list.

Stage 3 (after explicit implement approval) will:

1. Add `hidden` to `#voidInvoiceBtn` in `index.html` (AC-1 / L-3).
2. Add shared `refreshVoidForRole()` (name may vary) in `app.js` that toggles `hidden` unless `currentRole === "Manager" || currentRole === "Owner"` (OC-3 = A).
3. Call it from the login handler (near `#managerPanel` toggle `:1008`) and from `refreshCafeSettingsUi()` (near `isMgr` `:3854`).
4. Leave the void click handler (`:1981–2009`) byte-identical (OC-2 = A).
5. Leave server void check (`:1591–1594`) and controllers byte-identical (AC-11).
6. Add new jsdom selftest + xUnit wrapper + small Playwright E2E (OC-4 = A) proving rendered visibility, role flips via reload+login (OC-1 = A), request-count parity, and label stability.
7. Kill reachable MI-* behaviourally; record MI-8 / MI-12 unreachable.

## Technical context

| Item | Value |
| --- | --- |
| Language | HTML + JS (operator wwwroot); C# tests (xUnit + Playwright + Node jsdom) |
| App files | `wwwroot/operator/index.html`, `wwwroot/operator/app.js` only |
| Testing | New `Scripts/*-selftest.mjs` via `NodeScriptRunner`; new Playwright E2E; existing F6 / scenario 14 unchanged |
| Target | Linux `ubuntu` net10 CI (Node 22 + Playwright Chromium) |
| Gate profile | **FULL** — behavioural AC-1..AC-17 + reachable MI kill; TDD; exact-SHA CI |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; zero Lane 2 overlap; zero invented Persian; zero regex proofs |
| Scale | Two app lines/sites + one helper + two call sites + new selftest/E2E |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| `@Ui/Ux` | Default `hidden`; show only Manager/Owner via `hidden` class; label unchanged; server 403 unchanged | Markup + helper only; no handler/server/copy edits |
| **OC-1 = A** | Reload + re-login; no panel logout | Playwright/jsdom prove AC-6/AC-7 via reload; **MI-8 unreachable** |
| **OC-2 = A** | Visibility only; handler unchanged | F6 unmodified; **MI-12 unreachable**; server 403 = defense in depth |
| **OC-3 = A** | Shared helper from login + `refreshCafeSettingsUi()` | One function; two call sites; no inline-only login toggle |
| **OC-4 = A** | jsdom selftest + xUnit + Playwright | Both run in linux CI; assert computed visibility + request counts |
| **OC-5** | `specs/046-operator-hide-void-button/**` | This folder |
| Clarify count | **0 open** | Implement AC text as locked |
| Lane 2 | Overlap 0 | Never touch Guard/** or specs/045-* |
| **ADJ-1** | Own computed style for AC-1 / M1 (jsdom) | No Playwright pre-login visibility |
| **ADJ-2** | No jsdom click for AC-3 | Playwright non-actionable + 0 void POST |
| **ADJ-3** | Unknown roles via `#loginBtn` mock | No helper-by-name harness |
| **ADJ-4** | Capture console/jsdomError/pageerror; all requests | Filter known SignalR hub noise only |
| **ADJ-5** | Invoke real 10 s poll callback | `setInterval` capture @10000 ms / `__operatorPollIntervalMs` |
| Locked mutants | **M1..M5, M6a, M7a, M7b, M8a, M8b, M9** (11) | MI-7/8/12 dropped per REPORT |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/046-*/**` only | PASS |
| Planned Stage 3 fence = brief allow-list; zero Lane 2 / server Operator+Controllers | PASS |
| FULL gate: AC-1..AC-17 + reachable MI-* with behavioural killers | PASS |
| TDD RED→GREEN (AC-2 red on base first) | PASS — tasks require RED first |
| Zero regex/source-text proofs; zero invented Persian | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/046-operator-hide-void-button/
├── spec.md         # Feature spec + clarify (0 open Qs; ruling + OC-1..OC-5 verbatim)
├── plan.md         # This file
├── tasks.md        # Ordered TDD tasks + MI kill matrix
├── analyze.md      # Coverage / consistency verdict
└── follow-ups.md   # Out-of-scope side findings
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/wwwroot/operator/
├── index.html          # ADD class="hidden" on #voidInvoiceBtn (label unchanged)
└── app.js              # ADD refreshVoidForRole(); call from login + refreshCafeSettingsUi()
                        # DO NOT edit voidInvoiceBtn.onclick body

tests/GameClub.Server.Tests/
├── Scripts/void-role-visibility-selftest.mjs   # NEW — jsdom; real index.html/app.js/cp-layer.js
├── VoidRoleVisibilityJsTests.cs                # NEW — xUnit NodeScriptRunner wrapper (name may vary)
└── VoidRoleVisibilityE2eTests.cs               # NEW — Playwright; computed visibility + request count
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/index.html` | `cp-layer.js` |
| `src/GameClub.Server/wwwroot/operator/app.js` | `src/GameClub.Server/Operator/**`, `Controllers/**` |
| New selftest + xUnit + Playwright under `tests/GameClub.Server.Tests/**` | Lane 2: `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/**`, `specs/045-*/**` |
| `specs/046-operator-hide-void-button/**` | `installer/**`, `src/GameClub.Kiosk*/**`, `src/GameClub.Shell/**`, `.github/workflows/**`, `PackageRemoval*` |
| | Invented Persian; source-regex proofs; new `Skip=`; weaken F6 / scenario 14 |

**Structure decision** (normative):

```html
<button id="voidInvoiceBtn" type="button" class="hidden">باطل (مدیر)</button>
```

```javascript
function refreshVoidForRole() {
  const btn = document.getElementById("voidInvoiceBtn");
  if (!btn) return;
  const show = currentRole === "Manager" || currentRole === "Owner";
  btn.classList.toggle("hidden", !show);
}
// call from login handler after currentRole is set (near managerPanel toggle)
// call from refreshCafeSettingsUi() after isMgr is computed
```

Do **not** add a role check inside `voidInvoiceBtn.onclick`. Do **not** use `disabled` / opacity. Do **not** change the label text.

---

## Detailed design (verified against `5cd9cb1d`)

### 1. Default hidden markup (AC-1 / MI-1)

**Current** (`index.html:436`): no `hidden` class.

**Target**: add `class="hidden"` (or append to existing classes if any — today there are none). Label text `باطل (مدیر)` unchanged (AC-9 / MI-11).

`#app` is already `hidden` until login, but default-`hidden` on Void matches `#managerPanel` / `#cafeSettings` / `#reportsPanel` and prevents any pre-auth flash if shell visibility changes.

### 2. Shared visibility helper (AC-2..AC-10 / OC-3)

Allow-list: show iff `currentRole === "Manager" || currentRole === "Owner"`. Otherwise add `hidden`.

Call sites:

1. **Login handler** (`app.js` ~`:1008`) — immediately after / beside `#managerPanel` toggle, once `currentRole` is set from `user.role`.
2. **`refreshCafeSettingsUi()`** (`app.js` ~`:3854`) — after `isMgr` is known; may reuse `isMgr` or call the helper (helper must still use the exact allow-list; do not invert).

Do **not** update Void from `#loadInvoiceBtn` or poll paths except insofar as those already call `refreshCafeSettingsUi()` (MI-9: must not force-show).

### 3. Handler + server unchanged (AC-4, AC-11, AC-13 / OC-2)

- `voidInvoiceBtn.onclick` (`:1981–2009`) — **byte-identical** to base.
- `OperatorBillService.cs:1591–1594` + `OperatorControllers.cs:392–396` — **byte-identical**.
- `s3_scenario_14_invoice_permissions_and_void` — unmodified, stays green.
- `s51-06-bill-flows-selftest` F6 — unmodified (still activates via `.onclick()` with default Operator role).

### 4. Tests (AC-12 / OC-4)

#### 4a. jsdom selftest (primary)

Model on `s51-06-bill-flows-selftest.mjs`: load real `index.html` (scripts stripped) + `cp-layer.js` + `app.js`. Mock `fetch` / login. Drive `#loginBtn` with per-role login responses.

Must cover:

| Proof | How |
| --- | --- |
| AC-1 | Before login: `classList.contains("hidden")` + computed `display === "none"` |
| AC-2 / AC-3 | Operator login → hidden; programmatic/real click attempt → no sheet / 0 void POST; after load invoice still hidden |
| AC-4 / AC-5 | Manager / Owner login → visible; sheet + POST + `باطل شد.` |
| AC-6 | Fresh boot + Manager login → visible; new boot + Operator login → hidden (and reverse) |
| AC-7 / AC-8 | Fresh boot (unauthenticated) → hidden |
| AC-9 | `textContent === "باطل (مدیر)"` for every role |
| AC-10 | Inject `currentRole` via `vm.runInContext` to `""`, `"manager"`, unexpected → hidden after helper |
| AC-14 | Request log: visibility helper itself adds 0 requests (compare counts excluding login) |
| MI killers | Same assertions; see MI table |

Visibility helper: prefer `getComputedStyle(btn).display === "none"` (jsdom with `pretendToBeVisual` + real `.hidden` CSS from index.html).

#### 4b. xUnit wrapper

Mirror `S51_06_BillFlowsJsTests.cs`: `NodeScriptRunner.RunScriptAsync` → assert ok.

#### 4c. Playwright E2E (small)

Real server + Chromium. Login as `operator`/`1111`, `manager`/`1234`, `owner`/`5678` via `#username`/`#pin`/`#loginBtn`.

Assert:

- Operator: `!checkVisibility()` (or computed none) + `classList` hidden; request count after login/load matches base parity for void POSTs (= 0).
- Manager/Owner: visible.
- Reload → login screen → Void hidden (AC-7).
- Reload → login as other role → visibility flips (AC-6 / OC-1 = A).

Do **not** add sleeps/retries; follow existing E2E patterns (`S51_16_*`, `PanelLoginLockUiE2eTests`).

### 5. Mutant intents → concrete Stage 3 mutants

| ID | Concrete mutant (app code) | Reachable? | Killer |
| --- | --- | --- | --- |
| **MI-1** | Remove `hidden` from `#voidInvoiceBtn` in `index.html` | Yes | AC-1 fresh-load visibility |
| **MI-2** | Invert allow-list (show Operator, hide Manager/Owner) | Yes | AC-2 + AC-4 |
| **MI-3** | Drop Owner (`=== "Manager"` only) | Yes | AC-5 |
| **MI-4** | Always show after login / `currentRole !== ""` | Yes | AC-2 + AC-3 |
| **MI-5** | Deny-list (e.g. hide only `"Operator"`) | Yes | AC-10 unexpected role |
| **MI-6** | Never call helper after login (stays default-hidden for all) | Yes | AC-4 + AC-5 |
| **MI-7** | Only `classList.remove("hidden")` for Manager/Owner; never re-add | Yes | AC-6 Manager→Operator |
| **MI-8** | Skip hide on logout | **Unreachable** (OC-1 = A — no logout path) | Record; AC-7 via reload covers unauthenticated |
| **MI-9** | Force-show Void inside `#loadInvoiceBtn` / poll | Yes | AC-2 after load |
| **MI-10** | Use `disabled` / `opacity:0` / `visibility:hidden` instead of `hidden` | Yes | AC-2/AC-3 computed-style / checkVisibility |
| **MI-11** | Change label (drop `(مدیر)` or alter text) | Yes | AC-9 exact text |
| **MI-12** | Invert/remove JS handler guard | **Unreachable** (OC-2 = A — no handler guard added) | Record; AC-3 via hidden + server 403 |
| **MI-13** | Weaken `VoidAsync` to allow Operator | Outside app change; confirm only | AC-11 existing scenario 14 (must stay green unmodified) |

Zero-survivor bar on reachable mutants. Proofs are behavioural only — **no** `rg` / source-text checks of `app.js`/`index.html` as AC evidence.

### 6. Non-goals / follow-ups

See [follow-ups.md](./follow-ups.md): full audit of other Manager-only controls; panel logout feature.

### 7. Lane 2 fence

Issue #80 owns `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/**` and `specs/045-guard-restart-tamper-seam/**`. This plan's Stage 3 allow-list shares **0** paths with that lane.

---

## Complexity tracking

| Item | Why needed | Simpler alternative rejected |
| --- | --- | --- |
| Shared helper (OC-3 = A) | Login + `refreshCafeSettingsUi` both change role-gated UI | Inline-only in login (OC-3 = B) misses refresh path |
| jsdom + Playwright (OC-4 = A) | jsdom = fast role matrix; Playwright = real Chromium computed visibility | Single runtime leaves a gap the criteria forbids |
| Visibility-only (OC-2 = A) | Keeps F6 green without role setup | Handler guard (OC-2 = B) forces F6 churn |

## Stage 2 stop

After `tasks.md` + `analyze.md`: single push of `specs/046-operator-hide-void-button/**` only. **STOP before implement.** **NO PR.**
