# Research — S51-K1 Guard OFF drift

## Current behaviour (`main` @ `8c188639`)

- `InternetPipeServer.RunDriftWatchdog` waits for reconcile completion, logs `drift_watchdog_start`, then every `InternetDriftWatchdog.ResolveIntervalMs()` calls `ReassertPersistedLocked` when `!_on` **outside** a single gate decision (ON check is outside gate body today).
- `ReassertPersistedLocked` → `InternetFirewallApplier.Apply` → full merged OFF script (remove all group rules, recreate, profile block) via `-EncodedCommand` (`InternetPowerShellRunner`).
- Known gaps vs PR51 post-mortem: no compare to desired set (K1–K2), noop still mutates (K4), `BuildLocalhostCleanupScript` uses `SilentlyContinue` (K4), no drift-specific readback/honest failure (K2 P7), TOCTOU ON/OFF (K7), profile-disabled-only DefaultOutbound (K8), monolithic encoded size (K9).

## Reference branch (read-only)

`origin/cursor/pr51-r5-staging` introduces `InternetFirewallDriftRepair`, `InternetFirewallOffDesiredRules`, `InternetFirewallDriftCompare`, `BuildDriftOffPassSyncScript`, and extensive `InternetFirewallDriftRepairTests`. PR51 eventually used `-File` for drift when encoded length exceeded 32,767. **This PR must not copy commits**; behaviour informs tests and compare fields.

## Clarified decisions (بن 2026-12-03)

| Topic | Decision |
|-------|----------|
| R6 worst case | 10 synthetic paths `C:\Program Files\Example Vendor {n}\App{n}.exe` |
| R6 runtime | Pre-launch measure; split per clarify (3); else `command_too_long` |
| R2 noop | Capture script + C# compare only; end with `result=noop`; no repair, no verify; zero mutating cmdlet test |
| R6 split | Sequential `-EncodedCommand` per invoked step (capture; optionally repair then verify); no on-disk scripts |
| R7 logs | `drift_pass_begin` / `drift_pass_end elapsed_ms={n} result={noop\|repaired\|failed\|command_too_long}` |

## Windows command-line limit

`CreateProcess` effective limit **32,767** characters for full command line. Today: `powershell.exe -NoProfile -NonInteractive -EncodedCommand <base64(Unicode(script))>`. Plan step: implement `InternetPowerShellCommandBudget` (or extend runner) to measure before start; split body if needed; fail closed if single step still too long.

## Existing test anchors

- `internet_off_drift_restores_deleted_rule_within_harness_interval` — integration, expects repair within 15s / 3s interval.
- `InternetFirewallMergedOffScriptBuilderTests` — script shape for apply (extend for drift capture/repair).
- Category `PcInternetFirewall` on Core + Windows integration tests.
- AC-3 (R3): **new** tests for drift skip while ON under gate. PR51 `…skips_reconcile_when_on_apply_holds_firewall_gate` is not on `main` — leave existing `main` tests unchanged unless Rule 1 TEST proof.

## TDD / DDD placement

- **Domain/compare/plan/script emission:** `GameClub.Kiosk.Core` (Linux-tested).
- **Orchestration, runner, gate, logging:** `GameClub.Kiosk.Guard.Internet`.
- Controllers / server: **not touched** (Rule 2b).

## Out of scope confirmation

No `S51-K2` script folder ACL, no new product cap on extra programs (clarify 1C rejected), no CI harness edits (`S51-C1`).
