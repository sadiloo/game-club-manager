# income-11a r6c N6 mutants

| ID | Injection | RED killed by |
|----|-----------|---------------|
| N6-stale-drop | Remove superseded-seq guard in `im11aLoad` catch | jsdom F3/N6, N6/r6c-1b, N6/r6c-1c |
| N6-blanket-bg | `showError` only when `!isBackground` (ignore `suppressError`) | jsdom N6/r6c-3 (and grid/monthly via api) |
| N6-suppress-no-catch-paint | `suppressError` kept but catch skips `onError` | jsdom N6/r6c-2 |

Log: `mutant-runs-r6c.log` (RED/GREEN ec from committed tree).