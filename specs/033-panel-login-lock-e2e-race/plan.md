# Implementation Plan: PanelLoginLockUiE2eTests late `page.Request` attachment race

**Branch**: `cursor/panel-login-lock-e2e-race` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/033-panel-login-lock-e2e-race/spec.md` (AC-1..AC-8, M-01..M-05; **0 open clarify questions**). Locked criteria sha256 `1c781533bb9b0450d51644da15ea644ce4ff8e81683c031992deeb4c7b99dbc5`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/033-panel-login-lock-e2e-race`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `17b8871e8ca93a9184fab010a9020a4799b4c41d`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Fix a **TEST-ONLY (`t1566`)** flake: `e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` attaches `page.Request +=` at `PanelLoginLockUiE2eTests.cs:154-160` **after** `LoginAsAsync` (`:153`) returns. Login already triggered `pllRefreshForRole` → `GET /api/operator/panel-login-lock/client-ips` (`app.js:1017` / `:5141` / `:5533`). Unlock only POSTs and redraws locally (`app.js:5473`) — no second GET rescues the collector. `:199` Assert.Contains GET+client-ips therefore flakes. Stage 3: arm collector before Goto/`#loginBtn` (**AC-1**), keep all asserts (**AC-2**), leave other facts/callers unchanged (**AC-3**), honor sibling audit (**AC-4**), scratch RED→GREEN (**AC-5**), forbid Delay/Skip/retry/weaken/extra GET/src (**AC-6**), ≥20 local or CI + suite (**AC-7**), 5/5 CI with test executed (**AC-8**), kill M-01..M-05. Fence: `tests/GameClub.Server.Tests/**` + this specs dir; expected diff `PanelLoginLockUiE2eTests.cs` only; **0** Lane 1 overlap.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / xunit 2 / Microsoft.Playwright; TFM net10.0 on Linux CI |
| Primary test | `PanelLoginLockUiE2eTests.e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` (`:136-200`) |
| Helpers | `NewPanelPageAsync` (`:36-83`), `LoginAsAsync` (`:85-94`) |
| Product (read-only) | `src/GameClub.Server/wwwroot/operator/app.js` — login → `pllRefreshForRole` → GET client-ips; unlock POST local redraw |
| Testing | `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter FullyQualifiedName~PanelLoginLockUiE2eTests` |
| Gate profile | **`t1566` TEST-ONLY fast gate** — `0 src/**` + scratch RED→GREEN + exact-SHA 5/5 CI + M-01..M-05 |
| Constraints | No committed Delay as fix; no timeout bumps; no Skip/retries; no weaken GET+client-ips; no `#pllRefreshBtn` manufactured GET; no installer/scripts/.github |
| Scale | Small test/helper reorder inside one file |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| Classification | TEST-ONLY (`t1566`) | Stage 3 plans **`0 src/**`**; escalate if GET never fires |
| Gate | t1566 + scratch RED→GREEN + 5/5 CI | No app-code mutant gate |
| Lane 1 / PR #123 | Overlap 0 | Never touch installer/scripts/`031-*` |
| AC-2 GET filter | Keep method GET + URL client-ips | M-02/M-03 detection |
| Sibling LATE count | Exactly 1 | Expected Stage 3 diff: this file only |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Server.Tests + specs; 0 src/installer/scripts/.github | PASS |
| TDD / fail-capable; scratch RED→GREEN planned | PASS |
| TEST-ONLY → test fix (not product) | PASS |
| No fake-green / no Delay workaround / no Skip / no weaken AC-2 | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/033-panel-login-lock-e2e-race/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Server.Tests/
└── PanelLoginLockUiE2eTests.cs    # EDIT — arm collector before Goto/login (AC-1); keep asserts (AC-2)

# READ-ONLY evidence / must NOT edit under TEST-ONLY:
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/**/OperatorControllers.cs   # GET/POST panel-login-lock endpoints
installer/** / scripts/** / .github/**            # forbidden; Lane 1 overlap 0
```

**Forbidden**: `src/**`, `installer/**`, `scripts/**`, `.github/**`, committed Delay as fix, Skip, retries, weakened GET assert, manufactured `#pllRefreshBtn` GET, committed scratch delay.

**Structure decision**: Prefer the smallest AC-1 shape inside `PanelLoginLockUiE2eTests.cs`:

1. **Inline split (preferred minimal)**: for the flaky fact only — `NewPanelPageAsync` → attach `page.Request` → Goto/fill/click/wait (do not use late-attach after `LoginAsAsync`).
2. **Optional hook**: `LoginAsAsync(..., Action<IPage>? onPageCreated = null)` invoked after page create / before Goto; default null preserves other callers (**AC-3**).
3. **WaitForRequestAsync / RunAndWaitForRequestAsync**: arm GET client-ips waiter before `#loginBtn` click and await it.

Do **not** change other files. Do **not** click `#pllRefreshBtn` to manufacture a GET.

---

## Detailed design

### 1. AC-1 / AC-5 / M-01 / M-05 — Arm before trigger + RED→GREEN

**Today** (`PanelLoginLockUiE2eTests.cs:152-160`, `:199`):

```csharp
var panelCalls = new List<string>();
var page = await LoginAsAsync(manager, "manager", "1234");
page.Request += (_, req) =>
{
    if (req.Url.Contains("panel-login-lock", StringComparison.Ordinal))
    {
        panelCalls.Add($"{req.Method} {req.Url}");
    }
};
// ... UI unlock asserts ...
Assert.Contains(panelCalls, c => c.Contains("GET", StringComparison.Ordinal)
    && c.Contains("client-ips", StringComparison.Ordinal));
```

**Race**: `LoginAsAsync` clicks `#loginBtn` and waits for `#app:not(.hidden)`. Panel then runs `pllRefreshForRole` → GET client-ips. Collector attached only after return → may miss the only GET.

**Target**:

1. Create page via `NewPanelPageAsync` (or hook inside `LoginAsAsync`).
2. Attach collector (or arm `WaitForRequestAsync` for GET client-ips) **before** Goto and **before** `#loginBtn` click.
3. Complete login; proceed with existing waits/asserts unchanged.
4. Keep final Assert.Contains requiring **GET** + **client-ips**.

**Scratch RED→GREEN (not committed)**:

| Step | Action | Expect |
| --- | --- | --- |
| RED | On unfixed code: `await Task.Delay(3000)` between login return and old `page.Request +=` | 3/3 fail Assert.Contains GET+client-ips |
| GREEN | After AC-1 fix: same `Task.Delay(3000)` after login returns, before remaining steps | 3/3 pass |
| Cleanup | Remove delay | Not committed |

### 2. AC-2 / AC-3 — Preserve asserts and sibling facts

Keep verbatim (equal or stronger) semantics for:

- `IsIpLocked(lockedIp)` pre-check
- `#pllIpLocksSection` and `[data-pll-client-ip='{lockedIp}']` appear
- Titles `قفل‌های IP` / `پایان قفل`
- Unlock POST body `clientIp == lockedIp` (listener at `:173` stays before unlock click)
- Row gone or `قفل این دستگاه باز شد.`
- IP unlocked server-side; re-login from lockedIp returns 200
- Final GET + client-ips Assert.Contains

Other facts:

- `e2e_owner_sees_section_operator_does_not_…` — already attaches at `:220` before Goto `:228` — **unchanged behaviour**
- `e2e_ip_settings_defaults_and_valid_save_persist` — uses `LoginAsAsync` without collector — **identical** if hook is optional / fact inlines split

### 3. AC-4 — Sibling audit (base `17b8871e`, verified by source read)

Rule: **LATE** = `page.Request`/`page.Response` attached **after** the trigger that can produce the observed traffic. **OK** = attached (or WaitFor* task created) **before** the trigger.

#### `page.Request +=` / `page.Response +=` sites

| File:lines | Trigger after attach? | Verdict |
| --- | --- | --- |
| `PanelLoginLockUiE2eTests.cs:154` | Attached **after** `LoginAsAsync` (`:153`) which already clicked `#loginBtn` and triggered GET client-ips | **LATE — FIX (this bug)** |
| `PanelLoginLockUiE2eTests.cs:173` | Attached before unlock click `:181` | **OK** |
| `PanelLoginLockUiE2eTests.cs:220` | Attached before GotoAsync/login `:228-231` | **OK** |
| `S51_16_UsersUnlockPanelE2eTests.cs:212` | Attached before GotoAsync/login `:220-224` | **OK** |
| `OperatorPanelE2eTests.cs:902` | Attached before `#transferBtn` click `:910` | **OK** |
| `S51_13_14_PaymentAndSettingsE2eTests.cs:432` | Counts absence (must-be-0); armed before `#confirmBtn` `:438` | **OK** |
| `S51_17_KioskPasswordsPanelE2eTests.cs:179` | Response listener before save click `:186` | **OK** |

#### `WaitForRequestAsync` / `WaitForResponseAsync` sites

All sites below create the wait **task** before the click/action that produces the request/response (OperatorPanelE2eTests `:413-1142`, S51_13_14 `:435`/`:477`, S51_05 `:301`/`:345`): **OK**.

**AC-4 summary at base**: **exactly 1 LATE** site (`PanelLoginLockUiE2eTests.cs:154`). **No other file needs change.** Stage 3 must not regress OK sites.

### 4. AC-6 — Forbidden tactics

Do not add committed `Task.Delay`/sleep as the race fix; do not bump timeouts; do not Skip/Trait-exclude; do not retry; do not weaken or remove Assert.Contains GET+client-ips; do not click `#pllRefreshBtn` (or equivalent) to manufacture a GET; do not edit `src/**`.

### 5. AC-7 / AC-8 — Local + CI

1. If Playwright runnable on box: run the fixed fact ≥20× consecutively green; else rely on CI evidence.
2. One full `GameClub.Server.Tests` (via `scripts/agent/test.sh`) green / unaffected.
3. Exact-SHA 5/5 `pull_request` CI; ubuntu net10 job log/TRX shows this test executed and passed.

### 6. Mutants (Stage 3 empirical; test-proof under `t1566`)

| Mutant | How to kill / detect |
| --- | --- |
| M-01 | Move collector attach back after login + scratch delay → Assert.Contains GET+client-ips RED |
| M-02 | Drop method filter (any method) → reviewer flags as AC-2 weaken / detected |
| M-03 | Remove/negate final Assert.Contains → reviewer detection |
| M-04 | Wrong collector substring so client-ips never recorded → RED |
| M-05 | If LoginAsAsync hook added: invoke after `#loginBtn` click instead of before → scratch delay RED |

No app-code mutant gate. Regex/source-text kills alone do not satisfy behavioural mutants (M-01/M-04/M-05).

---

## Line-number anchors (base `17b8871e`)

| Symbol / region | Path:lines |
| --- | --- |
| Flaky fact | `PanelLoginLockUiE2eTests.cs:136-200` |
| `LoginAsAsync` | `:85-94` |
| `NewPanelPageAsync` | `:36-83` |
| Late collector | `:152-160` |
| Unlock listener (OK) | `:173-181` |
| Assert.Contains GET+client-ips | `:199` |
| Owner/operator early attach (OK) | `:217-231` |
| Login → pllRefreshForRole | `app.js:1017` |
| Alternate pllRefreshForRole call | `app.js:3873-3874` |
| `pllRefreshForRole` / `pllLoadList` | `app.js:5141+` |
| GET client-ips | `app.js:5533` |
| Unlock POST (no second GET) | `app.js:5473` |
| S51_16 early attach | `S51_16_UsersUnlockPanelE2eTests.cs:212` |
| OperatorPanel transfer attach | `OperatorPanelE2eTests.cs:902` |
| S51_13_14 absence counter | `S51_13_14_PaymentAndSettingsE2eTests.cs:432` |
| S51_17 Response before save | `S51_17_KioskPasswordsPanelE2eTests.cs:179` |

---

## Risks / non-goals

| Risk | Mitigation |
| --- | --- |
| "Fix" by Delay / timeout / Skip / retry | **Forbidden** — AC-6 |
| Weakening GET+client-ips assert | **Forbidden** — AC-2 |
| Manufacturing GET via `#pllRefreshBtn` | **Forbidden** — AC-6 |
| Editing product app.js / controllers | **Forbidden** unless escalate out of lane |
| Changing sibling OK listeners | **Forbidden** — AC-4 |
| Breaking LoginAsAsync callers | Optional hook default / inline split only in flaky fact — AC-3 |
| Committing scratch delay | Explicit not committed |
| Lane 1 / PR #123 overlap | Fence + analyze |
| Claiming done without ubuntu net10 execution proof | AC-8 requires TRX/log evidence |

## Implementation order (Stage 3 preview)

1. RED: scratch 3 s delay proves Assert.Contains GET+client-ips fails on late attach.
2. GREEN: AC-1 arm-before-trigger; keep AC-2 asserts; preserve AC-3 callers.
3. Confirm AC-4: only LATE site edited; no other files.
4. ≥20 local or CI; full Server.Tests; M-01..M-05; 5/5 CI with test executed.
5. Diff fence audit (`tests/GameClub.Server.Tests/**` + specs only).

**STOP** — no product/test code in Stage 1.
