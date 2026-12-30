# Fix round r2 — TESTS ONLY (صادق 04:49 Tehran, plain Auto)

## Scope
- B1: jsdom-rendered `#showErrorCodeToggle` label `textContent.trim()` === «نمایش کد خطا»; no helper sibling before `#mgrFreeIdleRow`.
- B2: real-path `index.html` + full `app.js` with stubbed `fetch`; never hand-set `showErrorCodeOn`.

## RED demos
- X-JS-DEFAULT-ON: `before state load, #error must be message-only (default OFF), got: … (کد: station_busy)` — `/tmp/s51-r2-red-default-on.log`
- M-LABEL-WRONG: `checkbox label textContent must be exactly «نمایش کد خطا», got: "نمایش کد"` — `/tmp/s51-r2-red-label.log`

## GREEN
- `s51-show-error-code-selftest: ok` — `/tmp/s51-r2-green2.log`

## Mutants
Extended `run-mutants.sh` with r2 X-* mutants + prior JS survivors.
