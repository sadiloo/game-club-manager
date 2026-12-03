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

1. **Capture** — PowerShell JSON stdout: rules in group + profile states.
2. **Compare** — C# `SetsMatch` + `PlanRepair`; profile drift flag.
3. **Repair** (optional) — mutating script from plan; skip entirely if noop.
4. **Verify** — readback script; classify `applied` vs `apply_failed:*`.

## Pass outcomes (R7 `result=`)

| Token | Meaning |
|-------|---------|
| `noop` | Compare clean; no repair script |
| `repaired` | Repair + verify succeeded |
| `failed` | Stop error, parse error, verify fail |
| `command_too_long` | Single step cannot fit after split attempt |

## Watchdog log lines

- Existing: `drift_watchdog_start`
- New: `drift_pass_begin`, `drift_pass_end elapsed_ms={n} result={...}`