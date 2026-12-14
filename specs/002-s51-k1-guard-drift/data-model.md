# Data model — S51-K1 OFF drift (logical)

## InternetGuardConfig (existing)

| Field | Use in drift |
|-------|----------------|
| `ServerIps[]` | Desired server allow rule remote addresses |
| `ServerPort` | Desired server allow rule remote port |
| `ExtraAllowPrograms[]` | Desired per-program allow rules |
| (implicit) DHCP rule | From `InternetFirewallDhcpAllowRule` |

## InternetFirewallOffRuleSnapshot (new, Core)

Comparable fields (aligned with apply readback / PR51 reference, K10-aware):

- `Name` (stable rule id / checkpoint name where applicable)
- `DisplayName`, `Group` (`Checkpoint Internet Off`)
- `Direction`, `Action`, `Enabled`, `Profile`
- `Protocol`, `LocalPort`, `RemotePort`, `RemoteAddress`, `Program`

**Identity:** Match desired rules primarily by stable role (Server, DHCP, extra program path) not raw GUID-only names; handle legacy GUID rows via update/remove plan (K3).

## Profile snapshot (new or embedded)

Per active profile (`Domain`, `Private`, `Public`):

- `Enabled` (bool)
- `DefaultOutboundAction` (expect `Block` when OFF desired)
- (Optional K10) compare only fields used by `InternetFirewallOffVerification`

## InternetFirewallDriftRepairOp (new, Core)

| Field | Description |
|-------|-------------|
| `Kind` | `Add` \| `Update` \| `Remove` |
| `Rule` | Target desired snapshot for add/update |
| `LegacyRuleNameToRemove` | Optional, for stable-name migration |

**Ordering:** Updates before removes of extras; never remove non-checkpoint group rules.

## Drift pass phases (Guard)

**Sequence:** `capture` → `compare` → (if drift) `repair` → `verify`. If compare is clean, the pass **ends after compare** (clarify Q2 A): no repair, **no verify/readback**, `result=noop`, zero mutating Net* cmdlets.

1. **Capture** — PowerShell JSON stdout: rules in group + profile states (fail-stop; output parsed in C#).
2. **Compare** — C# only: `SetsMatch`, `PlanRepair`, profile drift flag. **No verify/readback script on this path.**
3. **Repair** — only when step 2 reports drift; mutating script from plan.
4. **Verify** — readback script **only after step 3**; classify success vs `apply_failed:*`.

## Pass outcomes (R7 `result=`)

| Token | Meaning |
|-------|---------|
| `noop` | Compare clean after capture; no repair, no verify; zero mutating Net* cmdlets |
| `repaired` | Drift detected; repair + verify succeeded |
| `failed` | Capture/compare parse error, repair stop error, or verify/readback fail (after a repair step) |
| `command_too_long` | Single step cannot fit after split attempt |

## Watchdog log lines

- Existing: `drift_watchdog_start`
- New: `drift_pass_begin`, `drift_pass_end elapsed_ms={n} result={...}`
