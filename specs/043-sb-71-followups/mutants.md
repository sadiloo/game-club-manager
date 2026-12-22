# Locked F14 product mutants — SB #71 follow-ups (Issue #85)

**Status**: Stage 3 — locked by Plan Review (`ADJ-1..ADJ-9`).  
**Base**: `3c524361` — `RecreatePanelWebViewAsync` in `MainWindow.xaml.cs`.  
**Report**: `/cursor/stores/bot/briefs/sb-71-followups/stage2/REPORT.md` sha256 `d54aa181d322e6aa6f6cf0bf4a7f625ce617dc22ee30397dd3071d19dc7a4d6d`.

---

## Post-implement shape (targeting anchors)

```csharp
_webViewEnvironment = await CoreWebView2Environment.CreateAsync(...);
if (ShellSeams.AfterRecreateCreateEnvironmentAsync is { } afterCreate)
{
    await afterCreate();
}
if (_closed) { return; } // check A — F14-M1 / F14-M5a
_webViewEnvironment.BrowserProcessExited += OnEnvironmentBrowserProcessExited;
await PanelWebView.EnsureCoreWebView2Async(_webViewEnvironment);
if (PanelWebView.CoreWebView2 is null) { ...; return; }
if (ShellSeams.AfterRecreateEnsureCoreWebView2Async is { } afterEnsure)
{
    await afterEnsure(); // ADJ-4: after null-core check
}
if (_closed) { return; } // check B — F14-M2 / F14-M5b
WirePanelWebView(...); // AfterWirePanelWebViewForTests fires (ADJ-2)
```

Mutant regexes MUST anchor on `await afterCreate()` / `await afterEnsure()` so each apply prints `APPLY_OK id=… hash=…`.

---

## Locked required product table (zero survivors)

| ID | Mutant | Killer / needles | Required |
| --- | --- | --- | --- |
| **F14-M1** | Delete check A only | Create-seam phase: `CLOSE_ABORT_NEEDLE_F14_ENSURE_NOT_ENTERED` (ensure seam entry after Close) | **Yes** |
| **F14-M2** | Delete check B only | Ensure-seam phase: `F14_ENSURE_NO_WIRE` / `F14_ENSURE_NOT_READY` / `F14_ENSURE_NO_NAV_ASYNC` via `AfterWirePanelWebViewForTests` post-Close count + ready | **Yes** |
| **F14-M3** | Delete A and B | Create-seam phase: ensure-entered and/or create wire/ready needles | **Yes (required, not conditional)** |
| **F14-M5a** | Invert check A → `if (!_closed)` | `shell_browser_process_exit_recreates_operator_panel` + `CLOSE_ABORT_NEEDLE_F14_M5A_RECREATE` | **Yes** |
| **F14-M5b** | Invert check B → `if (!_closed)` | same PlanA test + `CLOSE_ABORT_NEEDLE_F14_M5B_RECREATE` | **Yes** |

### Out of scope

| ID | Reason |
| --- | --- |
| MI-4 | OC-2(a) — no placeholder |
| MI-6 | Test-side: `shell_running_panel_load_failing_for_tests_tracks_field` (ADJ-7) |

---

## ADJ summary affecting mutants

- **ADJ-1**: M1 killed by ensure-seam-not-entered; M3 required.
- **ADJ-2**: Post-Close wires via `AfterWirePanelWebViewForTests`, not net `_panelWebViewWireCount`.
- **ADJ-3**: Trigger = reflection invoke `RecreatePanelWebViewAsync` on STA (recorded in test).
- **ADJ-4**: Ensure seam after null-core check; precondition `CLOSE_ABORT_PRECONDITION_RECREATE_*`.
- **ADJ-9**: All five IDs in `$script:RequiredKilledIds`; F14 needles in `plannedNeedles`; F14 test in 20× loop (`expectedIntegrationPassed = 7`).
