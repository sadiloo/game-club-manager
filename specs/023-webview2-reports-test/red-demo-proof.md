# G2 RED Demo Proof — WebView2 Reports Verification (`t1566`)

- **Date:** 2026-12-20
- **Branch:** `cursor/webview2-reports-test`
- **Oracle under test:** `tests/GameClub.Shell.Windows.IntegrationTests/Shell/ShellWebView2ReportsOracle.cs` (`AssertSummaryParity` / `EnsureExactParity`)
- **Harness:** `specs/023-webview2-reports-test/red-demo/` (net10.0 console linking the same oracle file)
- **Platform note:** WebView2/WPF was **not** executed on Linux. This RED demo proves the **exact shared assertion/oracle logic** used by the WindowsShell WebView2 tests when a rendered DOM numeric cell breaks contract (AC-2).

## Mutation

Perturb the DOM cell for header `نقد` (cash) to `seeded.ReceivedCashToman - 1` while API + seed remain correct.

## Command

```bash
dotnet build specs/023-webview2-reports-test/red-demo/red-demo.csproj -c Release -warnaserror
dotnet run --project specs/023-webview2-reports-test/red-demo/red-demo.csproj -c Release --no-build
```

## Output (verbatim)

```
RED_MUTATION label=نقد seeded=55000 dom=54,999
ORACLE_RESULT=RED
System.InvalidOperationException
ORACLE_SEED_DOM_MISMATCH نقد: seeded=55000 dom=54999
RED_DEMO_OK — reverting mutation and proving GREEN
ORACLE_RESULT=GREEN
RED_THEN_GREEN_PROOF_COMPLETE
NOTE: WebView2/WPF was not executed on Linux; this proves the shared oracle assertion used by the WindowsShell tests.
```

Exit code: **0** (RED observed, mutation reverted, GREEN re-proven in-process).

## What this proves

- A broken DOM numeric contract fails with `ORACLE_SEED_DOM_MISMATCH` (not silent green).
- Matching seed+API with correct DOM cells returns GREEN.
- No app-code mutants and no 20× soak loops were used (`src/**` untouched).
