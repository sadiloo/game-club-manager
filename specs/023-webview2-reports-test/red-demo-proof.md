# G2 RED Demo Proof — WebView2 Reports Verification (`t1566`)

- **Date:** 2026-12-20
- **Branch:** `cursor/webview2-reports-test`
- **Oracle under test:** `tests/GameClub.Shell.Windows.IntegrationTests/Shell/ShellWebView2ReportsOracle.cs`
  (`AssertSummaryParity`, `AssertBreakdownParity`, `AssertAllTablesRtlNoMojibake`, `ZeroAmounts`)
- **Harness:** `specs/023-webview2-reports-test/red-demo/` (net10.0 console linking the same oracle file)
- **Platform note:** WebView2/WPF was **not** executed on Linux. This RED demo proves the **exact shared assertion/oracle logic** used by the WindowsShell WebView2 tests (AC-2 / R2-4 / R2-5).

## Mutations

1. Summary: DOM cell for header `نقد` → `seeded.ReceivedCashToman - 1`
2. Breakdown: destination-card DOM total → `seeded.ReceivedCardToCardToman - 1`
3. RTL: table `dir` → `ltr` (expects `rtl`)
4. ZeroAmounts: empty-month seed echo (GREEN only)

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
RED_DEMO_OK label=summary — reverting mutation and proving GREEN
ORACLE_RESULT=GREEN
RED_MUTATION label=destinationCards seeded=20000 dom=19999
BREAKDOWN_ORACLE_RESULT=RED
System.InvalidOperationException
ORACLE_SEED_DOM_MISMATCH destinationCards: seeded=20000 dom=19999
RED_DEMO_OK label=breakdown — reverting mutation and proving GREEN
BREAKDOWN_ORACLE_RESULT=GREEN
RED_MUTATION label=table.dir expected=rtl dom=ltr
RTL_ORACLE_RESULT=RED
System.InvalidOperationException
ORACLE_TABLE_NOT_RTL title=ستون‌های درآمد
RED_DEMO_OK label=rtl — reverting mutation and proving GREEN
RTL_ORACLE_RESULT=GREEN
ZERO_AMOUNTS_ORACLE_RESULT=GREEN
RED_THEN_GREEN_PROOF_COMPLETE
NOTE: WebView2/WPF was not executed on Linux; this proves the shared oracle assertion used by the WindowsShell tests.
```

Exit code: **0** (RED observed for each mutation, GREEN re-proven; ZeroAmounts GREEN).

## What this proves

- Broken DOM numeric / RTL contracts fail loudly (not silent green).
- Matching seed+API with correct DOM cells / `dir=rtl` returns GREEN.
- Empty-month `ZeroAmounts` parity holds.
- No app-code mutants and no 20× soak loops were used (`src/**` untouched).
