# S51-K1 design note — OFF-mode firewall drift (compare-first)

**Status:** Draft (Tier L)  
**Product anchor:** MVP PC-6 kiosk internet switch — cafe PC stays locked when internet is OFF (`docs/agent/pc-internet-merge-bar-coverage.md`, brief §10 firewall bar).  
**Implementation PR:** one topic; staging branch `cursor/s51-k1-guard-drift-staging` from base `8c188639`.  
**Reference only (no cherry-pick):** `origin/cursor/pr51-r5-staging` @ `17a6aa0d` — behaviour and test ideas, not code.

## 1. Problem on `main`

The drift watchdog (`InternetPipeServer.RunDriftWatchdog`) calls `ReassertPersistedLocked` → `IInternetFirewallApplier.Apply`, which runs the **full merged OFF apply** (remove-all-rules, recreate, profile block) on every interval. That matches PR51 post-mortem defects **K1–K4**, **K7–K9**: no compare against desired set, silent failures where scripts inherit `SilentlyContinue`, success without readback, ON check outside the gate, and oversized `-EncodedCommand` when drift sync grows.

**Target:** a dedicated **OFF drift pass** that is compare-first, idempotent when aligned, fail-stop, readback-verified, gated, and honestly logged.

## 2. Desired-state model (domain in Kiosk.Core)

Introduce a **canonical desired OFF snapshot** derived from `InternetGuardConfig` (server IPs, port, DHCP rule, extra allow programs, profile block policy) — same inputs as `InternetFirewallMergedOffScriptBuilder.BuildApplyOffScript` today.

| Layer | Responsibility |
|--------|----------------|
| `InternetFirewallOffDesiredRules` | Build ordered desired rule snapshots + stable display/name conventions |
| `InternetFirewallDriftCompare` | Parse actual rules JSON; `SetsMatch`; `PlanRepair` (add/update/remove ordering: fix before remove extras; handle duplicates by stable name not enumeration order — **K3**) |
| `InternetFirewallOffProfileDrift` | Compare active profile enabled + default outbound block vs desired; plan re-enable/block |
| `InternetFirewallMergedOffScriptBuilder` | Emit **drift capture**, **drift repair**, and **single-pass sync** script bodies with `$ErrorActionPreference = 'Stop'` on every generated fragment (**K4**, **R5**) |
| `InternetFirewallDriftOffPassInterpreter` | Parse stdout/stderr markers: `drift_repair_ok`, `drift_repair_noop`, `apply_failed:*`, pass timing lines |

Guard wires compare/repair; Core holds testable logic (**Rule 2b**).

## 3. Control flow under `_firewallGate` (**R3**, **K7**)

```
RunDriftWatchdog loop
  wait interval (CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS; prod 60s)
  RunWithFirewallGate("drift", () => {
      if (_on) return;                    // skip repair while ON — fixes T20 / F-B
      RunOffDriftPassLocked(config);      // new; does NOT call full Apply
  });
```

`RunOffDriftPassLocked` uses persisted OFF config + verified state semantics already used by apply. Early reassert / reconcile paths keep using merged apply; only the periodic drift role switches to compare-first repair.

**K6:** Audit `RunImmediateReassertBeforeFirstInterval` for double inversion; add a killing unit test at the call site if still present.

## 4. OFF drift pass algorithm (**R1**, **R2**, **R4**)

**Sequence:** `capture` → `compare` → (if drift) `repair` → `verify`. No drift: end after **compare** with `drift_pass_end result=noop` — no repair, no verify, zero mutating Net* cmdlets (**R2**, clarify Q2 A).

1. **Build desired** rules + profile expectations from config (C#).
2. **Capture** actual (active store group rules + profiles) via one fail-stop PowerShell script + JSON stdout.
3. **Compare** in C# only (not “non-empty group” heuristics); **no verify/readback on this path.**
4. If match → **no further PowerShell**; log pass end `result=noop` (**R2**).
5. If drift (deleted, altered, widened, duplicate, all deleted, disabled profile) → **repair** (minimal mutating script from `PlanRepair` + profile fixes), then **verify** (readback); classify failure if any step or readback fails (**R1**, **R4**, **R5**).
6. Log **elapsed ms** and **result** per pass (**R7**).

Failed steps or failed readback → pass outcome **failure**; watchdog must not log success (**K2** P7).

## 5. PowerShell invocation budget (**R6**, **K9**)

Windows `CreateProcess` command-line limit: **32,767** characters. Today `InternetPowerShellRunner` always uses `-EncodedCommand`.

**Plan-phase measurement (mandatory before implement):**

1. Add a Core unit test that builds the **worst-case drift sync script** for documented max `ExtraAllowPrograms` path length (CI harness uses real runner EXEs via `CHECKPOINT_INTERNET_EXTRA_ALLOW`; document max count + path template).
2. Compute `len("powershell.exe -NoProfile -NonInteractive -EncodedCommand " + base64(Unicode(script)))`.
3. If under limit with margin (≥2 KiB): keep **inline EncodedCommand** for drift (preferred; **no script folder** → not S51-K2).
4. If over limit: split into **multiple sequential EncodedCommand invocations per step** (capture; optionally repair then verify on drift only), each under limit, still **without** on-disk script files. Only if one step still cannot fit: fail closed `command_too_long` or **STOP** and report (do not open S51-K2 unilaterally).

PR51 needed `-File` at ~32,886 chars for monolithic sync; compare-first should shrink the common path (noop = capture/compare only). Measurement decides; do not assume.

## 6. Script composition rules (**R5**, **K4**)

- Every generated drift/apply fragment starts with `$ErrorActionPreference = 'Stop'`.
- `BuildLocalhostCleanupScript` must not run in drift pass with `SilentlyContinue` unless localhost cleanup is explicitly out of scope for drift (prefer narrow drift-only scripts).
- Readback after any mutating step; classifier uses same fields as OFF apply (`InternetFirewallOffReadbackModel`).
- No hard-coded `LOCALHOST_CLEANUP ok` without verification.

## 7. Testing strategy

| Kind | Location | Role |
|------|----------|------|
| Compare/plan unit tests | `tests/GameClub.Kiosk.Core.Tests/InternetFirewallDriftRepairTests.cs` (new) | R1–R3, K1–K3 scenarios with worked IPs |
| Script builder tests | extend `InternetFirewallMergedOffScriptBuilderTests` | Stop, ordering, noop script size |
| Pwsh mock seam | inject `PowerShellRunOverride` on reconciler | R5 failure paths without Windows |
| Windows integration | `WindowsPcInternetGuardPersistenceIntegrationTests` + firewall suite | 3–6 tests: deleted rule, profile disabled, ON skip under gate, noop no rewrite |
| Mutants (**AC-M**) | table in tasks | revert compare-before-repair, `if (_on) return` placement, ErrorAction, readback gate, K6 call-site |

**AC-3 (R3):** Core tests `drift_watchdog_dispatch_skips_pass_when_on_without_powershell` and `drift_watchdog_dispatch_runs_pass_when_off_under_gate`. PR51 `…skips_reconcile_when_on_apply_holds_firewall_gate` is **not on `main`** — do not modify existing `main` tests.

Windows tests: CI only, category `PcInternetFirewall`.

## 8. Planned touch list (allowed paths only)

**Core**

- `src/GameClub.Kiosk.Core/Guard/InternetFirewallOffDesiredRules.cs` (new)
- `src/GameClub.Kiosk.Core/Guard/InternetFirewallDriftCompare.cs` (new)
- `src/GameClub.Kiosk.Core/Guard/InternetFirewallCheckpointRuleNames.cs` (new, if needed)
- `src/GameClub.Kiosk.Core/Guard/InternetFirewallMergedOffScriptBuilder.cs` (drift script APIs)
- `src/GameClub.Kiosk.Core/Guard/InternetDriftWatchdogStartPolicy.cs` / timeline types (if needed for logging)

**Guard**

- `src/GameClub.Kiosk.Guard/Internet/InternetPipeServer.cs` (drift gate + call drift pass)
- `src/GameClub.Kiosk.Guard/Internet/InternetFirewallDriftRepair.cs` (new)
- `src/GameClub.Kiosk.Guard/Internet/InternetFirewallMergedApplyRunner.cs` (no drift logic duplication)

**Tests**

- `tests/GameClub.Kiosk.Core.Tests/InternetFirewallDriftRepairTests.cs` (new)
- `tests/GameClub.Kiosk.Core.Tests/*` (AC-1..AC-7 named tests)
- `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/WindowsPcInternet*.cs` (firewall only)

**Docs (same commit as implement)**

- `docs/specs/S51-k1-pc-internet-guard-drift.md` (product rules snippet + test names; references brief §10)

**No overlap** with kiosk-pw slice A allow-list (verified at P1).

## 9. Out of scope (this PR)

Script-folder ACL (S51-K2), heartbeat (S51-K3), CI harness (S51-C1), Billing/Server/Shell, `Environment.TickCount` deadline refactors except new drift-pass deadlines using `Stopwatch`/monotonic (**K11** nit only where touched).

## 10. Resolved design decisions (clarify 2026-12-03)

- R6 worst case: **10** synthetic paths on PR51 template; runtime measure + split; `command_too_long` if one step cannot fit.
- Noop pass: capture + C# compare only; verify **only after repair**.
- R7 log tokens: `drift_pass_begin` / `drift_pass_end` (see contracts).
