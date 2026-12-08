# Contract — drift pass logging (R7)

## Pass sequence (orchestration)

1. `capture` (PowerShell) → `compare` (C#).
2. If no drift: `drift_pass_end` with `result=noop` — **no repair, no verify**.
3. If drift: `repair` (PowerShell) → `verify` (readback PowerShell) → `drift_pass_end` with `result=repaired` or `failed`.

## watchdog.log tokens

| Event | When | Example |
|-------|------|---------|
| `drift_watchdog_start` | Once per Guard run after reconcile wait | unchanged |
| `drift_pass_begin` | Start each drift pass (under gate, OFF repair path entered) | `drift_pass_begin` |
| `drift_pass_end` | End each drift pass | `drift_pass_end elapsed_ms=42 result=noop` |

## `result` enumeration (بن clarify 4)

- `noop`
- `repaired`
- `failed`
- `command_too_long`

## Failure honesty (R5)

`result=noop` requires a clean compare after capture only (no verify step ran).

After a repair step, a pass MUST NOT emit `result=repaired` when verify/readback failed; use `failed` or a specific `apply_failed` reason in a companion `drift_repair_failed` line if needed.
