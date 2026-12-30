# Implementation Plan: Issue #81 — PlanA offline-waiter empty/non-JSON guard

**Branch**: `cursor/shell-recovery-81` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/027-shell-recovery-81/spec.md` (AC-1..AC-7, M-01..M-05; **0 open business questions**). Locked criteria sha256 `8092e4a4e4dde179ed1ca52ef9f20225c80e4e2ff794cf0c7c6c5da741937618`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/027-shell-recovery-81`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `edc6ee2aa8d3c09b070c354d4539f8dbb46451c1`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Harden **test-only** helper `ShellPlanAIntegrationTests.WaitForPanelUnavailableOfflineAsync` (`Wpf/ShellPlanAIntegrationTests.cs:1801-1823`) so empty / whitespace / `"null"` / non-JSON `ExecuteScript` samples are "not yet" (mirror `ShellPanelNavigationFailureTests.TryReadOfflineSampleObjectAsync` at `:1377-1410`). Optionally add `Wpf/PanelWebViewScriptSample.cs` with `ForceEmptyResults(N)` for the **t1566** RED demo and AC-2. Strengthen test5 recovery (`shell_running_panel_transient_probe_ok_then_fail_avoids_offline_flash_loop`, `:1321-1452`) to require **both** `nav-completed-panel-ok` log delta **and** `/operator/`+`complete` inside the existing 60 s bound (**AC-3**) — never log-alone. Leave flap phase (`:1375-1415`) untouched. **Zero** `src/**`. Verify M-04 `PanelNavigationHttpOutcomeTests` stays green.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Shell.Windows.IntegrationTests` **net48** (WPF + WebView2) |
| Primary types | Edit `ShellPlanAIntegrationTests` private waiter (+ optional private `TryRead…` helper); optional NEW `PanelWebViewScriptSample`; verify-only `PanelNavigationHttpOutcomeTests` |
| Storage | N/A (test harness) |
| Testing | xUnit 2.9.2; `[Collection("windows-shell-sta")]`; `[Trait("Category", "WindowsShell")]`; filter via existing `ci-shell.ps1` |
| Target | Windows CI job that runs `scripts/windows/ci-shell.ps1` (CheckpointServer on `127.0.0.1:5000`) |
| Constraints | Test-only fence; 0 sleeps / timeout increases / Skip; AC-3 dual evidence; 0 PR #117 overlap |
| Gate profile | **`t1566` test-only fast gate** — 0 `src/**` → exact-SHA CI green + 1 ForceEmpty RED demo + M-04 green |
| Scale | One helper + one test5 recovery assert tighten; sibling PlanA facts unchanged |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / UI / copy | **0 open** | Assert existing `پنل در دسترس نیست`; no product copy edits |
| Classification | TEST SEAM / HARNESS GAP — 0 product defect | **0 `src/**`** tasks |
| RED proof | `t1566` ForceEmpty vs unguarded parse | Optional `PanelWebViewScriptSample`; capture RED then GREEN |
| CI discovery | Existing WindowsShell filter | No `ci-shell.ps1` / `.github/**` edits |
| PR #117 | Forbidden overlap | Never touch Server OperatorUsers paths |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Windows IntegrationTests + specs only | PASS |
| TDD / fail-capable; ForceEmpty RED demo planned | PASS |
| 0 product defect → 0 `src/**` | PASS |
| No Skip / no timeout increases / no log-only recovery | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/027-shell-recovery-81/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Shell.Windows.IntegrationTests/
├── Wpf/
│   ├── ShellPlanAIntegrationTests.cs
│   │     # EDIT WaitForPanelUnavailableOfflineAsync (:1801-1823) — AC-1 guard
│   │     # EDIT test5 recovery loop (:1343-1366) — require log + pathname (AC-3)
│   │     # KEEP flap phase (:1375-1415) + flash asserts (:1435-1439) unchanged (AC-5)
│   │     # KEEP UnquoteWebViewScriptString (:2141-2156)
│   └── PanelWebViewScriptSample.cs          # OPTIONAL NEW — ForceEmptyResults(N) for AC-2 / t1566
└── Seams/
    └── FakeShellSeams.cs                    # READ-ONLY reference (OperatorPageOk :54-72); no required edit

# Verify-only (0 edits):
tests/GameClub.Shell.Tests/PanelNavigationHttpOutcomeTests.cs   # M-04
scripts/windows/ci-shell.ps1                                   # AC-4 reference (:110-160); 0 edits
```

**Forbidden**: `src/**` (incl. `src/GameClub.Shell/**`), `GameClub.Server/**`, migrations, `.github/**`, PR #117 paths (`OperatorAuthService`, OperatorUsers Manager tests), `tests/GameClub.Shell.Tests/**` edits (verify-only), sleeps, timeout increases, Skip, log-only recovery.

**Structure decision**: Prefer duplicating the proven `TryReadOfflineSampleObjectAsync` pattern from `ShellPanelNavigationFailureTests` into PlanA (private static) over sharing across files unless a tiny shared helper under `Wpf/` stays clearly test-only. Do **not** move parsing into `src/`.

---

## Detailed design

### 1. AC-1 — Guard PlanA offline waiter

Current (base `edc6ee2a`):

```csharp
// ShellPlanAIntegrationTests.cs:1801-1823
var sample = UnquoteWebViewScriptString(await wv.CoreWebView2.ExecuteScriptAsync(...));
using var doc = JsonDocument.Parse(sample); // throws on ""
```

Target behaviour (match FailureTests `:1377-1410` semantics):

1. After unquote, if `string.IsNullOrWhiteSpace(sample)` → continue poll.
2. If trimmed sample does not start with `{` → continue.
3. `JsonDocument.Parse` inside try; on `JsonException` → continue (dispose if needed).
4. If root is not `JsonValueKind.Object` → continue.
5. Success only when `protocol=="data:"` && `offline=="1"` && title contains `پنل در دسترس نیست`.
6. Preserve existing `Task.Delay(300)` poll interval and caller timeout; on deadline still throw `InvalidOperationException("panel-unavailable offline page did not appear")`.

**Do not** treat empty as offline-observed (**M-02**).

### 2. AC-2 / t1566 — `ForceEmptyResults` RED demo

Optional new `Wpf/PanelWebViewScriptSample.cs` (test project only):

- `ForceEmptyResults(int n)` — next `n` script evaluations return `""` (≈ 2.4 s for N=8 at 300 ms).
- Wire through a narrow test seam around `ExecuteScriptAsync` **or** intercept at the PlanA helper's sample read — choose the minimal approach that does not touch `src/**`.
- Reset in `finally` so later facts are clean.

RED sequence (Stage 3 evidence):

1. Temporarily keep/restore unguarded parse **or** run against pre-fix HEAD.
2. Arm `ForceEmptyResults(8)` before offline wait → expect `JsonReaderException`.
3. Apply AC-1 guard → same arming → offline observed; test continues.
4. Record evidence under specs or bot store as parent requires.

### 3. AC-3 — Strengthen test5 recovery (no timeout change)

Today (`:1343-1366`) recovery sets `recovered` on pathname/`complete` only, then asserts `Assert.True(recovered, …)` — **no** `nav-completed-panel-ok` check in that loop.

Stage 3 MUST:

1. Write a recovery log baseline **before** flipping `OperatorPageOk = true` (same pattern as sibling `:1122-1125` / `:1199-1202`).
2. Inside the existing 60 s `recoverDeadline` loop, require **both**:
   - log delta contains `nav-completed-panel-ok`, **and**
   - `location.pathname` starts with `/operator/` and ends with `|complete`.
3. **Forbidden**: `recovered = true` when only the log is present (FIX `d9f70cab` weakening / **M-03**).

Keep flap phase after recovery (**AC-5**) byte-for-byte behaviourally identical.

### 4. AC-4 — Real panel origin (no script edits)

`ci-shell.ps1:110-160` already:

- sets `CHECKPOINT_SERVER_URL` / `ASPNETCORE_URLS` to `http://127.0.0.1:5000`;
- `dotnet publish` Server win-x64;
- creates/configures `CheckpointServer` service;
- waits for `http://127.0.0.1:5000/api/local/server-status` 200.

Stage 3: **0 edits** to this script. Document that FakeHttp `OperatorPageOk` only flips the probe seam (`FakeShellSeams.cs:54-72`); real WebView2 still needs `:5000`.

### 5. AC-6 / M-04 / M-05 — Product guards (verify only)

| Guard | Action |
| --- | --- |
| AC-6 | 0 `src` change; rely on existing OnNavCompleted + HTTP outcome |
| M-04 | Run `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj --filter "FullyQualifiedName~PanelNavigationHttpOutcomeTests"` (Linux net10.0) → green |
| M-05 | Sibling PlanA recovers_exactly_once + FailureTests suite remain discovered/green on Windows CI |

### 6. AC-7 / hygiene

- No new `Thread.Sleep`; no larger `Task.Delay` intervals; no longer timeouts on offline/recovery waits.
- No `Skip=`; no whole-test retry wrappers; no empty `catch` beyond AC-1 sample parse.
- Diff fence check before push of implement commits.

### 7. Mutant intents (Stage 3)

| ID | Mutant | Expected kill |
| --- | --- | --- |
| M-01 | Restore unguarded `JsonDocument.Parse` | ForceEmpty RED (`JsonReaderException`) |
| M-02 | Empty sample → return (offline observed) | offline-not-observed or flap failure |
| M-03 | Log-only recovery | Review reject vs AC-3 (lean bar: review-only) |
| M-04 | `IsConfirmedPanelHttpRecovery` true for http 0 / fail | Existing `PanelNavigationHttpOutcomeTests` (already present) |
| M-05 | panel-ok without `ShouldRecoverFromPanelNavigation` | Sibling recovers_exactly_once / nav-failure suite on Windows CI |

---

## Phases (Stage 3 preview)

1. **Gate** — implement approval; reconfirm criteria hash + fence.
2. **RED** — ForceEmpty against unguarded waiter (`t1566` evidence).
3. **GREEN** — AC-1 guard (+ optional sample helper file); AC-3 dual-evidence recovery; flap untouched.
4. **Verify** — M-04 unit green; WindowsShell / exact-SHA CI; fence diff; no Skip/timeout/sleep regressions.
5. **Mutants** — M-01 RED demo recorded; M-02 behavioural; M-03 review; M-04/M-05 existing suites.

## Complexity tracking

| Decision | Why simple is enough |
| --- | --- |
| Duplicate TryRead helper in PlanA vs shared file | Single consumer today; FailureTests already correct — duplicate is fine |
| Optional PanelWebViewScriptSample | Only needed for deterministic ForceEmpty RED; do not invent product seams |
| No src coordinator / no policy rewrite | Criteria: 0 product defect |

## Risks

| Risk | Mitigation |
| --- | --- |
| ForceEmpty seam too broad leaks into later tests | Reset in `finally`; arm only around offline wait |
| AC-3 dual check flakes on lagging pathname | Keep 60 s bound; poll both signals each iteration — **do not** fall back to log-only |
| Accidental `src` edit | Fence checklist in tasks; `git diff` allow-list gate |
| PR #117 collision | Disjoint paths (Server OperatorUsers vs Shell Windows tests) |
