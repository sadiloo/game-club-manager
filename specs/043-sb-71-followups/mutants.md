# Proposed F14 product mutants — SB #71 follow-ups (Issue #85)

**Status**: Stage 2 proposal for **review lock** before Stage 3 `implement`.  
**Base**: `3c524361` — `RecreatePanelWebViewAsync` at `MainWindow.xaml.cs` **1560–1638**.  
**Scope**: App-code mutants only for **F14/DEV-29** close-checks (**OC-2** option **(a)**). Placeholder mutant **out of scope**.  
**Kill proof**: Behavioural runtime asserts / existing open-window recreate test — **not** source-text regex alone.

After Stage 3 implements the two `_closed` returns + seams, mutants delete/invert those returns in the suite’s mutated source.

---

## Target product shape (post-implement, for mutant targeting)

Inside `RecreatePanelWebViewAsync` (illustrative; exact formatting locked at implement):

```csharp
_webViewEnvironment = await CoreWebView2Environment.CreateAsync(userDataFolder: ShellPaths.WebView2UserData);
if (ShellSeams.AfterRecreateCreateEnvironmentAsync is { } afterCreate)
{
    await afterCreate();
}
if (_closed)
{
    return; // <-- F14 check A (post-CreateAsync, before BrowserProcessExited +=)
}
_webViewEnvironment.BrowserProcessExited += OnEnvironmentBrowserProcessExited;
await PanelWebView.EnsureCoreWebView2Async(_webViewEnvironment);
if (ShellSeams.AfterRecreateEnsureCoreWebView2Async is { } afterEnsure)
{
    await afterEnsure();
}
if (_closed)
{
    return; // <-- F14 check B (post-Ensure, before Wire)
}
WirePanelWebView(...);
// ... ready / visibility / navigate branches ...
```

---

## Mutant table (proposed)

| ID | Criteria MI | Exact mutant intent | Observable kill | Required? |
| --- | --- | --- | --- | --- |
| **F14-M1** | MI-1 | Remove check **A** only (`if (_closed) return;` after CreateAsync seam) | Close while `AfterRecreateCreateEnvironmentAsync` held → after release, environment re-subscribes `BrowserProcessExited` and/or proceeds into Ensure path side effects that check A was meant to stop | **Yes** |
| **F14-M2** | MI-2 | Remove check **B** only | Close while `AfterRecreateEnsureCoreWebView2Async` held → after release, `PanelWebViewWireCountForTests` increases and/or `WebViewReadyForTests == true` and/or `_panelNavigated` reset / Visibility change / `navigate-panel-async-enter` or HttpProbe post-close | **Yes** |
| **F14-M3** | MI-3 | Remove **both** A and B | Same suite as M1+M2 combined; add **only if** review/QA shows M1 or M2 masked when the other remains | **Conditional** |
| **F14-M5** | MI-5 | Invert **one** check to `if (!_closed) return;` (prefer check B) | Window stays open → recreate aborts → `shell_browser_process_exit_recreates_operator_panel` fails (ready/panel URL never recovers) | **Yes** |

### Explicitly out of scope

| ID | Reason |
| --- | --- |
| **MI-4** (skip placeholder on recreate) | **OC-2**(a) — no placeholder change |
| **MI-6** (constant read-only observable) | Test/observable mutant, not product; catch with a test-side check under N2 if desired |

---

## Behavioural test contract (kills M1/M2/M3)

**Test** (proposed name): `shell_recreate_panel_webview_aborts_when_closed_during_awaits`  
**File**: `ShellPlanAIntegrationTests.cs` or new `Wpf/ShellRecreateCloseAbortTests.cs`  
**Hook**: deterministic seams (**OC-10**), not `ShellBrowserProcessExitHarness` timing kill.

**Asserts after Close-during-await + release (AC-8)**:
- `PanelWebViewWireCountForTests` unchanged vs post-unwire / pre-Wire baseline for that recreate attempt
- `WebViewReadyForTests == false`
- zero post-close HttpProbe entries (operator **and** panel)
- log delta has no `navigate-panel-async-enter`

**Arrange**: FakeShellSeams Install; Running + answers; arm the appropriate seam with a TaskCompletionSource gate; trigger recreate (recovery path or test-accessible recreate); Close on STA while gate held; release; bounded wait.

**M1-specific**: hold **create** seam; prove check A absence allows BrowserProcessExited re-subscribe / Ensure progression that clean build blocks.  
**M2-specific**: hold **ensure** seam; prove Wire/ready/nav side effects.

---

## Open-window control (kills M5)

**Test**: existing `shell_browser_process_exit_recreates_operator_panel` (`ShellPlanAIntegrationTests.cs` **761**)  
**Mutant F14-M5**: inverted `_closed` check aborts recreate while open → test fails.

---

## Suite integration notes

- Add mutant ids to `shell-close-abort-mutant-suite.ps1` kill table / `$requiredKilled` when F14 rows are required (or document a dedicated F14 required list that the end-of-table decision includes).
- If F14 rows join `$requiredKilled`, update **F-r25-3** self-test fixtures so “all required KILLED” still includes them as KILLED in the control table.
- Needles: prefer behavioural OBS ids already listed in AC-8; do not add UI-copy needles.

---

## Review lock checklist

Before Stage 3 implement, review confirms:

1. [ ] F14-M1 / F14-M2 / F14-M5 required as above  
2. [ ] F14-M3 required or deferred-until-masking  
3. [ ] Exact seam property names (`AfterRecreateCreateEnvironmentAsync`, `AfterRecreateEnsureCoreWebView2Async`) accepted or renamed once  
4. [ ] Whether F14 test joins the 20× stability loop filter list  
5. [ ] Whether F14 mutant ids are appended to `$requiredKilled` vs a separate required set consumed by the same decision function  
