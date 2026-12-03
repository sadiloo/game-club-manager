# Implementation Plan: S51-K1 Guard OFF-mode firewall drift repair

**Branch**: `cursor/s51-k1-guard-drift-staging` | **Date**: 2026-12-03 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification `specs/002-s51-k1-guard-drift/spec.md` + design note + clarify (بن 2026-12-03 16:05).

## Summary

Replace periodic full OFF **apply** on the drift watchdog with a **compare-first drift pass**: **capture** (fail-stop PowerShell) → **compare** (C# only) → **if drift:** **repair** → **verify** (readback); **if no drift:** end after compare with `result=noop` and zero mutating Net* cmdlets (no verify step). Under `_firewallGate` with ON skip inside the gate. Measure encoded command length at runtime; split into sequential `-EncodedCommand` steps when needed; fail closed with `command_too_long` if a single step cannot fit at the synthetic worst case (10 PR51-template paths). Log `drift_pass_begin` / `drift_pass_end` with elapsed ms and result.

## Technical Context

**Language/Version**: C# — Kiosk.Core `net10.0` + `net48`; Kiosk.Guard `net48` Windows service.

**Primary Dependencies**: Existing solution only (no new NuGet packages).

**Storage**: N/A (firewall + existing `InternetGuardConfig` / verified state files).

**Testing**: xunit VSTest; pwsh mock seam in Core; Windows integration `Category=PcInternetFirewall` (CI only).

**Target Platform**: Windows firewall (`NetSecurity` cmdlets) via `powershell.exe`; Core logic on Linux CI.

**Project Type**: Guard Windows service + shared Core library.

**Performance Goals**: Noop pass must avoid mutating cmdlets (R2); fit drift work in existing interval budgets (CI harness 3s interval tests).

**Constraints**: Command line ≤ 32,767 per invocation; `$ErrorActionPreference = 'Stop'` on generated scripts; no script-on-disk (K2 out); monotonic pass timing (avoid new `Environment.TickCount` deadlines in new code).

**Scale/Scope**: ~15–25 source files touched; ~30–50 new/updated unit tests; 3–6 Windows integration tests.

## Constitution Check

| Gate | Status |
|------|--------|
| Spec Kit constitution | Placeholder template — **project `AGENTS.md` + KERNEL-SK govern** |
| Rule 2a TDD | **Required** — red-green-log per task at implement |
| Rule 2b DDD | Compare/plan/script in **Core**; gate/orchestration in **Guard** |
| Rule 1 red tests | PRODUCT unless Rule 1 proof for TEST defect |
| One EF migration | N/A |
| Allowed paths only | Locked to KERNEL §4 |

No constitution violations requiring complexity table.

## Project Structure

### Documentation (this feature)

```text
specs/002-s51-k1-guard-drift/
├── design-note.md
├── spec.md
├── clarify-questions.md
├── plan.md              # this file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── drift-pass-logging.md
└── tasks.md             # Phase P5 (NOT in this commit)
```

### Source Code

```text
src/GameClub.Kiosk.Core/Guard/
├── InternetFirewallOffDesiredRules.cs      (new)
├── InternetFirewallDriftCompare.cs         (new)
├── InternetFirewallCheckpointRuleNames.cs  (new, if needed)
├── InternetFirewallMergedOffScriptBuilder.cs (extend: capture/repair/verify scripts)
├── InternetFirewallOffDriftCapture*.cs     (new types as needed)

src/GameClub.Kiosk.Guard/Internet/
├── InternetPipeServer.cs                   (gate + drift pass wiring)
├── InternetFirewallDriftRepair.cs          (new)
├── InternetFirewallMergedApplyRunner.cs    (drift path must not duplicate apply)
├── InternetPowerShellRunner.cs             (length measure + split launcher)

tests/GameClub.Kiosk.Core.Tests/
├── InternetFirewallDriftRepairTests.cs     (new — AC-1,2,5,6,7 core)
├── InternetFirewallMergedOffScriptBuilderTests.cs (extend)

tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/
├── WindowsPcInternetGuardPersistenceIntegrationTests.cs (extend)
├── WindowsPcInternetFirewallIntegrationTests.cs (extend if needed)

docs/specs/
└── S51-k1-pc-internet-guard-drift.md       (implement commit)
```

**Structure Decision**: Two-layer split — testable Core domain + Guard runtime (existing PC internet pattern).

## Implementation Phases (for tasks.md)

### Phase A — Core domain (no Guard wiring)

1. **Desired rules builder** — `InternetFirewallOffDesiredRules.Build(group, ips, port, extras)` with stable names.
2. **Compare + plan** — `SetsMatch`, `PlanRepair` (deleted, altered, widened, duplicate, all-deleted, foreign rules ignored).
3. **Profile compare** — disabled profile / non-Block outbound → plan repair.
4. **Tests (red first)** — AC-1 scenarios as unit tests citing R1.

### Phase B — Script emission (Core)

1. **Capture script** — fail-stop, JSON rules + profiles; sole PowerShell step on the noop path.
2. **Repair script** — from ops list; stable-name update ordering (K3); emitted only when compare reports drift.
3. **Verify script** — readback aligned with `InternetFirewallOffReadbackModel`; **only after a mutating repair step**, never on a clean pass.
4. **Tests** — `drift_generated_fragments_set_error_action_stop`; noop emits **zero** mutating cmdlet names (AC-2, AC-5).

### Phase C — PowerShell runner budget (Guard, testable from Core via abstraction)

1. **Measure** encoded length before `Process.Start`.
2. **Split** per **invoked** step when over limit (clarify 3): noop passes invoke capture only; drifted passes may invoke repair and verify separately.
3. **`command_too_long`** when single step still exceeds at worst-case synthetic config (clarify 1).
4. **Tests** — `drift_off_pass_encoded_command_stays_under_windows_limit_at_max_extra_programs` (10 paths); oversized list → `command_too_long`.

### Phase D — Drift pass orchestration (Guard)

1. **`InternetFirewallDriftRepair`** — orchestrate **capture → compare → (if drift) repair → verify**; on match log `drift_pass_end result=noop` without repair or verify invocations; single R7 outcome per interval.
2. **Wire `RunDriftWatchdog`** — `RunWithFirewallGate("drift", () => { if (_on) return; ... })` (R3, K7).
3. **Logging** — `drift_pass_begin` / `drift_pass_end` per contract (AC-7).
4. **Stop calling full `Apply` on drift** — use drift repair only for periodic pass; keep apply for pipe apply/reconcile paths.

### Phase E — Windows integration + docs

1. Green `internet_off_drift_restores_deleted_rule_within_harness_interval` via drift pass (change product code, not unrelated asserts — Rule 1 if any existing test red).
2. Add 2–5 tests: profile disabled, ON skip under gate, noop no rewrite (if not covered in Core).
3. **AC-3 (NEW tests only):** add `drift_pass_skips_repair_while_on_under_firewall_gate` (Core and/or Windows). The PR51 test `…skips_reconcile_when_on_apply_holds_firewall_gate` is **not on `main`** — do not add or modify it. **Do not change assertions** in any existing test on `main`; if a red test seems wrong, Rule 1 proof is required (app output proven correct, red from the test) or it is a **PRODUCT** defect.
4. **`docs/specs/S51-k1-pc-internet-guard-drift.md`** — product rules R1–R7 + worked example.
5. **Mutant table** in tasks + verify AC-M killers (K6 call-site if present).

### Phase F — Verification gates

- Build net48 + net10 warn-as-error.
- Kiosk.Core full + new tests; Billing 222; Shell 105; Server list-tests 692; PackageRemoval 59 on CI.
- `red-green-log.md` complete.

## R1–R7 → deliverables

| Req | Deliverable | Primary tests |
|-----|-------------|---------------|
| R1 | Compare + minimal repair | AC-1 named tests + integration deleted rule |
| R2 | No repair script when match | AC-2 + zero-mutate cmdlet test |
| R3 | Gate + `if (_on) return` | AC-3 |
| R4 | Profile enabled + block | AC-4 |
| R5 | Stop, readback, honest fail | AC-5 |
| R6 | Measure + split + 10-path AC | AC-6 + command_too_long |
| R7 | begin/end log lines | AC-7 |

## Measurement plan (R6)

1. **AC-6 static:** Build capture, repair, and verify script bodies (repair/verify used only on drift paths) for **10×** `C:\Program Files\Example Vendor {n}\App{n}.exe`, 2 server IPs, port 5225; assert each **invoked** step encoded command line &lt; 32,767.
2. **Runtime:** Before every `InternetPowerShellRunner` launch for drift, compute length; if over, split per Phase C; if one step still over → log `drift_pass_end result=command_too_long`, return failure (no truncate, no crash).
3. **STOP condition:** If Phase A–C cannot fit **one** step at Q1 worst case after split design, **STOP and report** (do not open S51-K2 without coordinator).

## AC-M (mutation testing outline)

| Mutant | Target test must fail |
|--------|------------------------|
| Skip compare; always repair | `drift_repair_plans_no_operations_when_rules_match_desired_set` |
| `_on` check outside gate | `drift_watchdog_dispatch_skips_pass_when_on_without_powershell` |
| `SilentlyContinue` in drift capture | `drift_capture_script_catch_does_not_fail_open_on_all_exceptions` |
| Success without verify (after repair) | `drift_off_pass_fails_repair_when_drift_repair_ok_marker_missing_from_repair_output` |
| B6sneaky `-or $true` in capture catch | `drift_capture_b6sneaky_fail_open_mutant_fails_contract` |
| K6 double-invert early reassert | dedicated call-site test if mutant survives |

## Risks & mitigations

| Risk | Mitigation |
|------|------------|
| K9 regression oversized command | Pre-launch measure + split + command_too_long |
| K10 C#/PS field drift | Single desired model in C#; PS emits JSON for parse only |
| Interval budget on CI 3s | Noop must stay lightweight; repair only when drifted |
| PR51 accidental copy | Write from spec; use reference only for test ideas |

## Complexity Tracking

*(empty — no justified violations)*

## Phase 0 / Phase 1 artifacts

- [research.md](./research.md) — completed
- [data-model.md](./data-model.md) — completed
- [quickstart.md](./quickstart.md) — completed
- [contracts/drift-pass-logging.md](./contracts/drift-pass-logging.md) — completed

## Next step (after plan approval)

**P5 complete:** [tasks.md](./tasks.md), [analyze.md](./analyze.md). Wait `APPROVED: implement specs/002-s51-k1-guard-drift` before product code.