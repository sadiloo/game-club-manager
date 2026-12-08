# mutants — k-race-monotonic-offer

Runner: `specs/002-k-race-monotonic-offer/run-mutants.sh`. Logs: `mutant-logs/`.

## r5 gate verbatim (mutants.py)

| ID | Killing test / note |
|----|---------------------|
| GY2 | `R5_gate_Y2_pin` (RED) |
| GY7 | Equivalent: `>=` highest-final suppress is shadowed by sequence `CompareVerdict` on probes |
| GM1-noprev | Equivalent on `stale_v2_after_v5_transport`; observable: **GM1-noprev-observable** |
| Z2 | Equivalent on G1–G2 with sequence compare |
| Z3–Z5 | `R5_G1_offer` / `R5_G2_offer` (and dequeue siblings) |

## N4 (r4)

Equivalent: republish `guardDecided=true` matches stored guard final body.
