# Contract — drift pass logging (R7)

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

A pass MUST NOT emit `result=repaired` or `noop` when verify/readback failed; use `failed` or specific `apply_failed` reason in companion `drift_repair_failed` line if needed.