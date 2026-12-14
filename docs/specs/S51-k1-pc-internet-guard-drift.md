# S51-k1: PC internet Guard OFF drift repair

Status: Draft | Version: 1 | Owner: Sadegh

## Goal

When internet is OFF, periodic drift compares firewall state to desired, repairs only on mismatch, skips while ON, and logs honest pass results.

## Rules

1. **R1 Restore drift** — Given OFF and a missing/altered Checkpoint rule, when drift runs then desired rules are restored. Example: server rule deleted → repair adds stable-named Server rule for `203.0.113.10:5225`.
2. **R2 Noop** — Given actual matches desired, when drift runs then only capture runs (no mutating Net* cmdlets) and `drift_pass_end result=noop`.
3. **R3 Gate + ON skip** — Given `_on` true under `_firewallGate`, when drift interval fires then no repair runs (`InternetDriftOffPassPolicy`).
4. **R4 Profiles** — Given profile disabled while OFF, when drift runs then repair enables and blocks outbound.
5. **R5 Fail-stop** — Generated scripts use `$ErrorActionPreference = 'Stop'`; failed verify yields `result=failed`, not success.
6. **R6 Command budget** — Measure each drift step before launch; split repair into multiple steps when needed; static check uses 10 synthetic extra paths; fail closed with `command_too_long` when any single step still exceeds 32,767 after splitting.
7. **R7 Logging** — Each pass logs `drift_pass_begin` and `drift_pass_end elapsed_ms={n} result={noop|repaired|failed|command_too_long}` (tokens from Core); repaired also logs `drift_repair_ok` after re-capture verify matches desired.

## Acceptance tests

See `tests/GameClub.Kiosk.Core.Tests/InternetFirewallDriftRepairTests.cs` and `internet_off_drift_restores_deleted_rule_within_harness_interval` (Windows CI).

## Changelog

- v1: initial (S51-K1)
