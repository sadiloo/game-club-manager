# Red→green log — S51-04 cp-layer

Branch: `cursor/s51-04-cp-layer`  
Base: `b0ca79486371414fdad8d62db85c0a9405adc390` (plan) / ancestor `3d7a9b76a60b51191b36cf05450a957956fbcc45`

## Protocol

Strict TDD: failing behavioural tests first, then product code. Mutants: inject → killer fails → revert.

## Helpers (C10/C11)

| Step | Command | Result |
| --- | --- | --- |
| RED | `node tests/.../s51-04-helpers-selftest.mjs` before helpers | missing exports / wrong leap |
| GREEN | same after `cp-layer.js` helpers + LEAP_B64 bitset | `s51-04-helpers-selftest: ok` |

## Layer chrome (C1–C9, C15)

| Step | Command | Result |
| --- | --- | --- |
| RED | `s51-04-cp-layer-selftest.mjs` before controller | fail open/API |
| GREEN | after `cp-layer.js` + `index.html` CSS | `s51-04-cp-layer-selftest: ok` |

## Flows (C12–C14)

| Step | Command | Result |
| --- | --- | --- |
| RED | `s51-04-flows-selftest.mjs` before app.js wiring | prompt/no confirms |
| GREEN | after F4/OQ-15/pairing/`showError` wiring | `s51-04-flows-selftest: ok` |

## Chromium history / layout

| Step | Command | Result |
| --- | --- | --- |
| GREEN | `FullyQualifiedName~S51_04_CpLayerHistoryE2eTests` | 8/8 passed |
| GREEN | updated `OperatorPanelE2eTests` F4 sheet pick | 2/2 passed |

## Notes

- B1: popstate matches leave-from-active (`token !== active.historyId`), not boolean-only `ignoreNextPop`.
- B2: `enqueueOrRun` / `drainQueue` wait on `pendingDrop`.
- B3: `closedTokens` + replaceState on Forward.
- B4: layer `runWithBusy` owns timeout; AbortError maps to TIMEOUT_MSG; `__pendingActionTimeoutMs` hook (N7).
- N1: `.NET` Persian leap bitset (1511 leap, 1510 non-leap).
