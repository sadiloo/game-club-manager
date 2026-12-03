# Feature Specification: S51-K1 Guard OFF-mode firewall drift repair

**Feature Branch**: `cursor/s51-k1-guard-drift-staging` (coordinator; not pushed by agent until GO push)

**Created**: 2026-12-03

**Status**: Draft

**Input**: KERNEL-SK S51-K1 — compare-first, idempotent OFF drift under `_firewallGate`, fail-stop scripts, readback, honest pass results.

**Product requirements (reference; do not duplicate money/session rules here):**

- `docs/agent/pc-internet-merge-bar-coverage.md` — firewall integration bar and existing test names.
- **To be added at implement:** `docs/specs/S51-k1-pc-internet-guard-drift.md` — numbered rules R1–R7 with worked examples for this PR only.

**Design note (Tier L):** `specs/002-s51-k1-guard-drift/design-note.md` (read first).

## User Scenarios & Testing

### User Story 1 — Tamper recovery while internet OFF (Priority: P1)

While the station is in persisted internet OFF, an operator or malware deletes or weakens firewall rules or disables the public profile. Within one drift interval the Guard restores the canonical OFF posture without a full kiosk reinstall.

**Why this priority**: Core MVP safety for PC-6.

**Independent Test**: Windows integration — delete one group rule, observe egress blocked again within harness interval (3 s CI).

**Acceptance Scenarios**:

1. **Given** OFF apply succeeded and verified state is saved, **When** one allow rule in group `Checkpoint Internet Off` is deleted, **Then** the next drift pass restores the full desired set and egress to non-server targets stays blocked (**R1**, **AC-1**).
2. **Given** all group rules are removed, **When** drift runs, **Then** every desired rule is recreated (**R1**, **AC-1**).
3. **Given** a rule’s remote address is widened to `Any`, **When** drift runs, **Then** the rule is updated to match desired (**R1**, **AC-1**).

---

### User Story 2 — Steady state without churn (Priority: P1)

When the firewall already matches desired OFF, drift must not rewrite rules every minute.

**Why this priority**: Avoids CI/load issues from K4 (full rewrite ~23 cmdlets per pass).

**Independent Test**: Core unit test + pwsh mock counting invocations / cmdlet markers.

**Acceptance Scenarios**:

1. **Given** actual rules and profiles match desired, **When** drift runs, **Then** outcome is noop and mutating cmdlets are not emitted (**R2**, **AC-2**).

---

### User Story 3 — ON must win over drift (Priority: P1)

While internet is ON (including immediately after an ON apply holding the gate), drift must not change firewall rules.

**Why this priority**: K7 TOCTOU — OFF repair must not undo ON apply.

**Independent Test**: Core or integration test with `_on` true under mocked gate sequence (**AC-3**; aligns with T20 / بن decision).

**Acceptance Scenarios**:

1. **Given** `_on` is true, **When** drift interval elapses, **Then** drift returns without mutating rules (**R3**, **AC-3**).
2. **Given** drift and ON apply contend, **When** both need the gate, **Then** ON/OFF decision and OFF repair run only inside `_firewallGate` (**R3**, **AC-3**).

---

### User Story 4 — Disabled profile repair (Priority: P2)

OFF mode requires active profiles blocked; a disabled profile must be re-enabled.

**Independent Test**: Core pwsh mock with profile JSON override (**AC-4**).

**Acceptance Scenarios**:

1. **Given** OFF and profile `Public` disabled, **When** drift runs, **Then** profile is enabled and default outbound is Block (**R4**, **AC-4**).

---

### User Story 5 — Honest failure reporting (Priority: P1)

If PowerShell or readback fails, the pass is a failure, not success.

**Independent Test**: Inject failing cmdlet in mock seam (**AC-5**).

**Acceptance Scenarios**:

1. **Given** repair script throws, **When** drift completes, **Then** outcome is `apply_failed:*` and watchdog logs failure (**R5**, **AC-5**).
2. **Given** every generated script, **When** inspected, **Then** it sets `$ErrorActionPreference = 'Stop'` before net cmdlets (**R5**, **AC-5**).

---

### Edge Cases

- Duplicate rules with same display name but extra GUID-named row — remove extras, keep desired stable names (**K3**).
- Foreign rules outside group — must not be removed (**compare scope**).
- Extra allow programs on CI harness paths — command line must remain under Windows limit (**R6**, **K9**).
- Reconcile still running — drift thread waits for reconcile finished (existing wait); no change to start policy unless spec clarifies.
- K10 minors (CmpFix TCP LocalPort, C#/PS field list drift, remove-then-new gap, `$` in display name) — fix only if touched by drift compare fields; else list under NOTICED.

## Requirements

### Functional Requirements (kernel R1–R7)

| ID | Requirement |
|----|-------------|
| **R1** | With internet OFF, one drift pass MUST restore any deleted, altered, widened, or duplicated rule of the desired set, and all of them if all were deleted. |
| **R2** | A pass where nothing drifted MUST NOT write (compare-first, idempotent). |
| **R3** | The ON/OFF check and OFF repair MUST run under `_firewallGate`; while ON the drift pass MUST NOT change rules. |
| **R4** | A disabled firewall profile MUST be re-enabled (and brought to blocked outbound) in OFF mode when drifted. |
| **R5** | Every generated script MUST run with `$ErrorActionPreference = 'Stop'`, read back after writing, and the pass MUST report failure when any step or readback fails. |
| **R6** | Drift PowerShell invocation MUST fit the measured length budget for the documented maximum number of extra allow programs (see design note §5). |
| **R7** | Each drift pass MUST log elapsed time and result. |

### Acceptance Criteria (named tests)

Each AC maps 1:1 to R*. Tests are **new or updated** in this PR; names are contractual for AC-M.

| AC | Requirement | Named test(s) (minimum) |
|----|-------------|-------------------------|
| **AC-1** | R1 | `drift_repair_detects_deleted_dhcp_rule_and_plans_add`; `drift_repair_detects_widened_remote_address_and_plans_update_before_any_remove`; `internet_off_drift_restores_deleted_rule_within_harness_interval` (Windows) |
| **AC-2** | R2 | `drift_repair_plans_no_operations_when_rules_match_desired_set`; `drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean` (Core pwsh mock) |
| **AC-3** | R3 | **New tests only:** `drift_watchdog_dispatch_skips_pass_when_on_without_powershell`; `drift_watchdog_dispatch_runs_pass_when_off_under_gate`. Optional Windows ON skip: waived (Core dispatch). |
| **AC-4** | R4 | `drift_off_pass_repairs_disabled_public_profile` |
| **AC-5** | R5 | `drift_off_pass_reports_failure_when_verify_capture_errors`; `drift_off_pass_fails_repair_when_drift_repair_ok_marker_missing_from_repair_output`; `drift_generated_fragments_set_error_action_stop` |
| **AC-6** | R6 | `drift_off_pass_encoded_command_stays_under_windows_limit_at_max_extra_programs` (count documented in plan) |
| **AC-7** | R7 | `drift_off_pass_logs_elapsed_and_result_on_watchdog` |

**AC-M (mutations):** For each fix, a deliberate revert MUST make the named AC test fail. Minimum mutants: compare-before-repair removed; `_on` check moved outside gate; `SilentlyContinue` in drift script; success without `drift_repair_ok` readback; **K6** `RunImmediateReassertBeforeFirstInterval` call-site inversion.

### Key Entities

- **Desired rule snapshot** — logical OFF allow rule (server TCP, DHCP, extras) with comparable fields (action, protocol, ports, addresses, enabled, profile, group, stable name).
- **Drift repair operation** — Add | Update | Remove with ordering constraints.
- **Drift pass outcome** — watchdog `result=noop` \| `repaired` \| `failed` \| `command_too_long` (per § Clarifications); runtime strings may include `apply_failed:*` on failure.

## Success Criteria

- **SC-001**: All AC-1..AC-7 tests exist and pass on CI (Windows firewall tests CI-only).
- **SC-002**: Base gate counts unchanged: Server.Tests 692 list-tests; Billing 222; Kiosk.Core base + new; PackageRemoval 59; Shell 105.
- **SC-003**: `internet_off_drift_restores_deleted_rule_within_harness_interval` passes on windows-2022 without full apply on every tick.
- **SC-004**: Red-green evidence per implementation task in `red-green-log.md` (Rule 2a).

## Assumptions

1. Persisted OFF state and `InternetGuardConfig` on disk remain the source for desired rules (same as merged apply today).
2. Drift interval remains env-configurable; production default 60 s (`InternetDriftWatchdog.ProductionDriftIntervalMs`).
3. PR51 branch is behavioural reference only; all code is written fresh from this spec.
4. PostgreSQL on port 55432 is unavailable in the Linux agent VM; Server.Tests execution gates run on CI / coordinator environment.
5. `.specify/memory/constitution.md` is still the generic Spec Kit template — project governance is `AGENTS.md` + KERNEL-SK for this round.

## Clarifications

*(Process / coordinator — not product rules.)*

- **Q1 (orphan scaffold):** Remove the untracked orphan `specs/001-s51-k1-guard-drift/` scaffold (it was never committed).
- **Q3 (product doc path):** `docs/specs/S51-k1-pc-internet-guard-drift.md` is fine as the product doc path; it is added in the implement commit.

*(بن, technical, 2026-12-03 16:05)*

1) B. Fixed synthetic worst case: 10 paths on the PR51 template `C:\Program Files\Example Vendor {n}\App{n}.exe`. Also required at runtime: before every launch, the runner measures the encoded command length. If it would exceed 32,767, it follows answer 3 (split). If a single step still can't fit, the pass fails closed with a logged `drift_pass_end result=command_too_long`, never a silent truncation and never a crash. Test that path with an oversized synthetic list. C is rejected because it would create a new product cap, which is business.

2) A. Single capture script, with the C# side doing the compare. Zero mutating Net* cmdlets when clean, plus a test that proves zero mutating cmdlets on a noop pass. The capture stays fail-stop and its output parse is validated.

3) A. Sequential -EncodedCommand invocations in one pass (capture, then optional repair, then verify), each under the limit, with no script files and one R7 pass result. STOP and report only if one single step can't fit at the Q1 worst case; don't defer to K2 on your own.

4) A. Keep drift_watchdog_start and add drift_pass_begin / drift_pass_end elapsed_ms={n} result={noop|repaired|failed|command_too_long}.

## Out of Scope

Script-folder ACL (S51-K2), kiosk heartbeat (S51-K3), CI harness changes (S51-C1), Billing/Server/Shell/installer, forbidden paths in KERNEL-SK §4.