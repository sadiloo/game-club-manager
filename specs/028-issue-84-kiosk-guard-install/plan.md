# Implementation Plan: Issue #84 — B-5 second kiosk install exit 150 (SCM delete-pending race)

**Branch**: `cursor/issue-84-kiosk-guard-install` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/028-issue-84-kiosk-guard-install/spec.md` (AC-1..AC-8, M-01..M-08; **0 open business questions**). Locked criteria sha256 `db5dfae39efc6d8f6543fcc2d88e4ae265a3f0a27443a4c8dde6e6a30f5b401d`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/028-issue-84-kiosk-guard-install`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` (installer allow-list identical to criteria diagnosis SHA `edc6ee2a`).

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Fix the **proven installer product defect** where kiosk uninstall fires `sc stop` + `sc delete` without waiting (`CheckpointKiosk.iss:59-61`), leaving CheckpointGuard delete-pending, and install #2's postinstall either skips reconfigure when the service is still visible (`kiosk-postinstall.ps1:96-104`) or hits ERROR_SERVICE_MARKED_FOR_DELETE (1072) on `New-Service` / fails `Start-Service` (`:109-115`) — mapping to Setup exit **150** via `KioskWizard.inc.iss:25-33`. Stage 3 adds bounded **polling** waits (≤ 60 s uninstall; bounded register wait) with injectable seams (mirror `Wait-CheckpointGuardRunning` at `CheckpointInstall.Common.psm1:313-350`), reapplies failure actions + SDDL on every install (reuse path), aborts with `phase=guard-register`, leaves stability wait **30/5** untouched, and prints B-5's second Inno log on failure. **Zero** Guard/`Kiosk.Core` edits.

## Technical context

| Item | Value |
| --- | --- |
| Language | Inno Setup Pascal Script (`.iss`) + Windows PowerShell 5.1 (`.ps1` / `.psm1`) |
| Primary files | `CheckpointKiosk.iss`, `KioskWizard.inc.iss` (read/verify; exit 150 unchanged), `kiosk-postinstall.ps1`, `CheckpointInstall.Common.psm1`, `Invoke-B5-KioskInstall.ps1`, optionally `Invoke-AcceptanceCommon.ps1` + `Write-InstallerAcceptanceStepDiagnostics.ps1`, `installer/tests/**`, `installer/README.md`, optional `docs/install/**` |
| Storage | N/A (SCM service lifecycle) |
| Testing | Box-side Pester under `installer/tests/**` (injected status/clock); Windows CI installer acceptance B-5 + B-7 |
| Target | windows-2022 installer acceptance job (same class as failing run 49616240484 / job 152798853896) |
| Constraints | Polling + deadline only (no fixed-sleep fix); no exit rewrite; UTF-8 BOM on Persian `.ps1`; quoted `Start-Process` paths; **0** Guard/Core |
| Gate profile | Injected Pester green + Windows CI B-5/B-7 green on exact SHA + M-01..M-08 kills |
| Scale | 1–2 new Common helpers + uninstall wiring + postinstall register rewrite + B-5/diag observability + Pester cases |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked; no product copy invention beyond optional docs clarifying `phase=guard-register` |
| Classification | PROVEN INSTALLER PRODUCT DEFECT | Stage 3 edits product installer scripts; not harness-only; still improve B-5 logs (**AC-6**) |
| Uninstall bound | ≤ 60 s poll | Helper deadline default 60 s; no `Start-Sleep` fixed delay as the wait |
| Abort phase | `guard-register` | Distinct from existing `guard-running` |
| Stability | 30 / 5 locked | Do not touch `Wait-CheckpointGuardRunning` call args |
| Lane 2 | Overlap 0 | Never touch Guard/Core/Core.Tests |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence installer allow-list + diagnostics + optional docs + specs | PASS |
| TDD / fail-capable; injected Pester + CI B-5 planned | PASS |
| Product defect → installer product fix (not Guard src) | PASS |
| No fake-green / no fixed-sleep fix / no timeout bump of stability wait | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/028-issue-84-kiosk-guard-install/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
installer/kiosk/
├── CheckpointKiosk.iss              # EDIT [UninstallRun] — wait after stop/delete (AC-1)
└── KioskWizard.inc.iss              # VERIFY exit 150 map (:2, :25-33); edit only if abort wiring requires (prefer 0 change)

installer/tools/
├── CheckpointInstall.Common.psm1    # ADD wait helper(s) with -GetStatus/-Sleep (or clock) injectables (AC-1/2/8)
├── kiosk-postinstall.ps1            # EDIT register/reuse path (AC-2/3/4); KEEP Wait-CheckpointGuardRunning 30/5 (AC-5)
└── acceptance/
    ├── Invoke-B5-KioskInstall.ps1   # EDIT failure paths print log2 (AC-6); no sleep-as-fix
    └── Invoke-AcceptanceCommon.ps1  # EDIT diagnostics to include b5-kiosk-install-second.log when present (AC-6)

installer/tests/
├── KioskInstallStatic.Tests.ps1     # EXTEND: keep existing Wait-CheckpointGuardRunning cases; add/wire new helper cases OR
└── <new or sibling>.Tests.ps1       # NEW preferred if file grows — injected status/clock for AC-8 + mutant hooks

scripts/windows/
└── Write-InstallerAcceptanceStepDiagnostics.ps1  # EDIT diagnostics only: also tail/copy b5-kiosk-install-second.log

installer/README.md                  # OPTIONAL: document phase=guard-register under exit 150
docs/install/kiosk-install.fa.md     # OPTIONAL: same wording (UTF-8; keep BOM policy for any .ps1 with Persian)
```

**Forbidden**: `src/GameClub.Kiosk.Guard/**`, `src/GameClub.Kiosk.Core/**`, `tests/GameClub.Kiosk.Core.Tests/**`, exit-code fake-green, fixed sleeps / blind timeout bumps as the fix, regex/source-text as behavioural proof, `pkill -f/-P`, Postgres/`:55432`.

**Structure decision**: Put new wait logic in `CheckpointInstall.Common.psm1` next to `Wait-CheckpointGuardRunning`, export it, call from postinstall (and from an uninstall helper invoked by Inno `[UninstallRun]` or a small staged uninstall script under Guard tools — prefer one PS helper reused by both uninstall and postinstall pending-delete waits). Prefer behavioural injected tests over source-text asserts for the **new** waits (existing KioskInstallStatic source-order checks for the **stability** block may remain as regression pins for AC-5/M-06).

---

## Detailed design

### 1. AC-1 — Uninstall wait until deleted (≤ 60 s)

**Today** (`CheckpointKiosk.iss:59-61`):

```iss
[UninstallRun]
Filename: "sc.exe"; Parameters: "stop CheckpointGuard"; Flags: runhidden
Filename: "sc.exe"; Parameters: "delete CheckpointGuard"; Flags: runhidden
```

`sc stop` returns while STOP_PENDING; `sc delete` marks for deletion; Guard `OnStop` may Join up to 5 s (`Program.cs:77-84`, read-only). Nothing waits.

**Target**:

1. Keep stop + delete (order preserved).
2. After delete, run a bounded poll (default **60 s**, injectable for tests) until `Get-Service`/query reports Missing **or** `sc query` exit **1060**.
3. Poll interval short (e.g. 200–500 ms) via injectable Sleep — **not** a single `Start-Sleep 60`.
4. On deadline: log clear state (status / sc query text / elapsed_ms) and fail uninstall (non-zero) — **no silent success** (**AC-1**, **M-04** uninstall analogue).
5. Implementation sketch (Stage 3 picks exact shape):
   - Add `Wait-CheckpointGuardServiceDeleted` (name flexible) to `CheckpointInstall.Common.psm1` with `-TimeoutSeconds 60`, `-GetStatus`, `-Sleep`.
   - Stage a small `kiosk-uninstall-guard.ps1` (or invoke powershell `-File` against Common) from `[UninstallRun]` **after** sc delete, with quoted paths.
   - Ensure the uninstall script is packaged in `[Files]` if newly added.

**M-01**: Removing this wait must make AC-1/AC-7 red.

### 2. AC-2 / AC-3 — Postinstall register/reuse

**Today** (`kiosk-postinstall.ps1:96-104`):

```powershell
$svc = Get-Service CheckpointGuard -ErrorAction SilentlyContinue
if (-not $svc) {
    New-Service ...
    sc.exe failure ...
    sc.exe sdset ...
}
# then Start-Service unconditionally
```

**Target flow** (normative):

1. After trust ACL / SID env (`:77-93`), **before** start:
   - Probe service presence + whether marked for deletion (detect via query / create probe / documented SCM signal Stage 3 chooses — must be behavioural, not regex-of-source).
2. Call new helper e.g. `Wait-CheckpointGuardReadyForRegister` returning one of:
   - `Gone` → `New-Service`
   - `Reusable` (Stopped, not marked-for-delete) → skip New-Service but **still** reapply config
   - `Abort` → write `CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-register reason=… status=… elapsed_ms=…` and `exit 150`
3. **Always** (Gone after New-Service **and** Reusable):
   - Ensure binary path + start type Automatic (e.g. `sc.exe config` / equivalent)
   - `sc.exe failure CheckpointGuard reset= 86400 actions= restart/60000/restart/60000/restart/60000`
   - `sc.exe sdset CheckpointGuard $guardAcl` with **current** `$sid` (**AC-3**, **M-05**)
4. **Never** call `Start-Service` while marked-for-delete (**AC-2**, **AC-8**).
5. Then existing start + `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` (**AC-5**).

**M-02 / M-03**: Skipping wait or treating Missing as ready while still present → AC-8 red.

### 3. AC-4 / AC-5 — Abort phases + stability unchanged

- New abort path: `phase=guard-register` + reason/state/elapsed_ms + exit `$script:CheckpointSetupExitFailKioskPostinstall` (150).
- Existing block (`kiosk-postinstall.ps1:117-126`) stays `phase=guard-running` with the same wait args.
- Do **not** edit `Wait-CheckpointGuardRunning` semantics except to leave them alone (export list may gain new helpers).
- **M-04**: deadline → success/0 must fail tests.
- **M-06**: changing 30/5 must fail AC-5 pin (keep/extend KioskInstallStatic wiring asserts for the stability call).
- **M-07**: abort without phase/reason must fail.

### 4. AC-6 / M-08 — B-5 + diagnostics

**Today**: `Invoke-B5-KioskInstall.ps1:50` throws on second install without printing `$log2`; diagnostics (`Write-InstallerAcceptanceStepDiagnostics.ps1:32-42`, `Invoke-AcceptanceCommon.ps1:853-863`) only consider `b5-kiosk-install.log`.

**Target**:

1. On any non-{0,3010} from install #1, uninstall, or install #2: print/tail the corresponding `/LOG` file(s) **before** `throw`.
2. Especially for `:50`, print `b5-kiosk-install-second.log` when present.
3. Keep fingerprint differ assert (`:51-54`).
4. Do **not** add sleeps between uninstall and reinstall as a "fix".
5. Existing post-success `Start-Sleep -Seconds 5` at `:56` may remain (not the fix); do not rely on it for SCM deletion.
6. Diagnostics script + acceptance common: also candidate-path the second log (mirror first-log block).

### 5. AC-7 — Windows CI

- No workflow file edits required if B-5/B-7 already invoked by `scripts/windows/ci-installer-acceptance.ps1` / ledger — verify in Stage 3; only touch allow-listed scripts if a diagnostics gap remains.
- Proof: B-5 green + B-7 green on exact SHA.

### 6. AC-8 — Injected Pester

Mirror `KioskInstallStatic.Tests.ps1:32-57` pattern:

| Case | Injected sequence | Expect |
| --- | --- | --- |
| Gone → register | Missing immediately | Ok / Gone outcome |
| Pending-delete then gone | Marked/Present… then Missing | Ok after wait |
| Never gone | Present/Marked until timeout | Abort; exit 150 path; reason set |
| Marked-for-delete never started | Helper/postinstall harness | No Start-Service call (harness spy) |

Use injectable `-GetStatus` / `-Sleep` (and optionally `-GetUtcNow` if needed). **Forbidden**: treating source-text regex alone as proof of these behaviours.

### 7. Mutants (Stage 3 empirical)

| Mutant | How to kill |
| --- | --- |
| M-01 | Remove uninstall wait → AC-1/B-5 red |
| M-02 | Skip pending-delete wait → AC-8 / B-5 red |
| M-03 | Missing-as-ready while exists → AC-8 red |
| M-04 | Deadline returns Ok/exit 0 → AC-4/AC-8 red |
| M-05 | Skip sdset/failure on reuse → AC-3 Pester/harness red |
| M-06 | Change 30/5 → existing KioskInstallStatic + AC-5 pin red |
| M-07 | Strip phase/reason from abort → AC-4 assert red |
| M-08 | Omit log2 print → harness test red (follow-up class if sole survivor) |

---

## Line-number anchors (base `29596bb1`)

| Symbol / region | Path:lines |
| --- | --- |
| B-5 install #1 | `Invoke-B5-KioskInstall.ps1:12-14` |
| B-5 uninstall | `:41-45` |
| B-5 install #2 + throw | `:47-50` |
| B-5 fingerprint / sleep after ok | `:51-56` |
| `[UninstallRun]` stop/delete | `CheckpointKiosk.iss:59-61` |
| `[UninstallDelete]` | `:64-66` |
| `PrepareToInstall` | `:79-84` |
| Exit 150 constant | `KioskWizard.inc.iss:2` |
| Quoted `-File` | `:16` |
| Rc→150 map | `:25-33` |
| SID + trust ACL | `kiosk-postinstall.ps1:77-93` |
| Register skip branch | `:96-104` |
| Start-Service | `:109-115` |
| Stability wait + abort | `:117-126` |
| `Wait-CheckpointGuardRunning` | `CheckpointInstall.Common.psm1:313-350` |
| Exit code 150 PS | `installer/ci/checkpoint-setup-exit-codes.ps1:19` |
| B-5 diag (first log only) | `Write-InstallerAcceptanceStepDiagnostics.ps1:32-42` |
| Acceptance diag B-5 | `Invoke-AcceptanceCommon.ps1:853-863` |
| Injected wait tests (existing) | `KioskInstallStatic.Tests.ps1:32-57` |
| Guard OnStop Join 5 s (read-only) | `src/GameClub.Kiosk.Guard/Program.cs:77-84` |

---

## Risks / non-goals

| Risk | Mitigation |
| --- | --- |
| Uninstall helper not packaged → wait never runs | Stage `[Files]` + static existence check |
| Fixed sleep sneaks in as "quick fix" | AC-1/AC-2/AC-6 forbid; code review + mutant M-01 |
| Touching Guard to shorten OnStop | **Forbidden** — wait in installer instead |
| Weakening B-5 exit checks | **Forbidden** — AC-6 |
| Lane 2 Core work conflated | Fence + analyze scope check |
| Regex-only "tests" | AC-8 requires injected behavioural cases |

## Implementation order (Stage 3 preview)

1. RED: injected Pester for new helper outcomes (AC-8) + B-5 log2 harness assert (M-08) — expect fail on base.
2. GREEN: Common helpers + uninstall wiring + postinstall register/reuse + abort line.
3. Keep stability 30/5; extend AC-5 pins.
4. Diagnostics second-log.
5. Mutant kills M-01..M-08; Windows CI B-5/B-7.
6. Optional README/docs row for `phase=guard-register`.

**STOP** — no product/harness code in Stage 1.
