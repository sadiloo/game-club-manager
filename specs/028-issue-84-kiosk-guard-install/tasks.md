# Tasks: Issue #84 — B-5 second kiosk install exit 150 (SCM delete-pending race)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/issue-84-kiosk-guard-install`  
**Status**: Stage 3 implement complete under ADJ-1..ADJ-6 (Stage 2 PLAN GO).  
**Rule**: TDD — **RED tests first** (injected Pester + B-5 log2 harness), then GREEN allow-list only. Fence: `installer/**` (listed files) + `scripts/windows/Write-InstallerAcceptanceStepDiagnostics.ps1` (diagnostics only) + optional `docs/install/**` + `specs/028-issue-84-kiosk-guard-install/**`. **0** `src/GameClub.Kiosk.Guard/**`, **0** `src/GameClub.Kiosk.Core/**`, **0** `tests/GameClub.Kiosk.Core.Tests/**`. No fixed-sleep fix; no exit rewrite; no stability 30/5 change; no regex-as-behavioural-proof. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-8** and **M-01..M-08**.

---

## Phase 0 — Gate (before any installer edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/028-issue-84-kiosk-guard-install` (or parent GO) before writing product/harness code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `installer/**` / `src/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `db5dfae39efc6d8f6543fcc2d88e4ae265a3f0a27443a4c8dde6e6a30f5b401d` unchanged
- [ ] T003 [P] Confirm base SHA `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` ancestry; confirm **0** planned overlap with Lane 2 (`src/GameClub.Kiosk.Core/**`, `tests/GameClub.Kiosk.Core.Tests/**`) and **0** Guard src edits

---

## Phase 1 — RED tests (no product green yet)

**Purpose**: Prove AC-8 / AC-6 gaps on base before helpers exist.

### US1 / US2 — Injected wait helper contracts (AC-8)

- [ ] T1.1 [P] [US1][US2] Add box-side Pester (extend `installer/tests/KioskInstallStatic.Tests.ps1` **or** new sibling under `installer/tests/`) that will call the **new** Common helper(s) with injected `-GetStatus` / `-Sleep` (mirror `:32-57` pattern for `Wait-CheckpointGuardRunning`)
- [ ] T1.2 [P] [US2] RED cases (expect fail until Phase 2): **gone → register/Gone outcome**; **pending-delete then gone → register**; **never gone → abort with reason / not Ok**; **marked-for-delete never started** (spy: no Start-Service) — **AC-8**, **M-02**, **M-03**
- [ ] T1.3 [P] [US3] RED: deadline miss must not return success / exit 0 (**M-04**); abort output must include phase + reason (**M-07**)

### US4 — B-5 second-log print (AC-6 / M-08)

- [ ] T1.4 [P] [US4] Add harness/static test proving second-install failure path prints/tails `b5-kiosk-install-second.log` before throw (**M-08**); expect RED on base (`Invoke-B5-KioskInstall.ps1:50`)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No Skip. No product green. No fixed sleeps added as “temporary fix”.

---

## Phase 2 — GREEN product helpers + uninstall (AC-1)

**Target files**: `installer/tools/CheckpointInstall.Common.psm1`, `installer/kiosk/CheckpointKiosk.iss`, optional new `installer/tools/kiosk-uninstall-guard.ps1` (or equivalent) + `[Files]` staging.

- [ ] T2.1 [US1] Implement `Wait-CheckpointGuardServiceDeleted` (final name flexible) in `CheckpointInstall.Common.psm1`: poll ≤ 60 s until Missing/1060; injectable GetStatus/Sleep; deadline → fail + logged state (**AC-1**)
- [ ] T2.2 [US1] Wire uninstall after `sc stop`/`sc delete` (`CheckpointKiosk.iss:59-61`) to run the wait (quoted powershell `-File` paths); package script in `[Files]` if new
- [ ] T2.3 [P] [US1] Export new helper from module member list; UTF-8 BOM if file gains Persian text
- [ ] T2.4 [US1] Confirm T1.1 deleted/gone cases green; M-01 kill path retained (removing wait fails AC-1 coverage)

**Checkpoint**: Uninstall path waits for full deletion; no silent deadline success.

---

## Phase 3 — GREEN postinstall register/reuse (AC-2, AC-3, AC-4) + stability pin (AC-5)

**Target**: `installer/tools/kiosk-postinstall.ps1` (+ Common helper for ready-for-register).

- [ ] T3.1 [US2] Implement `Wait-CheckpointGuardReadyForRegister` (name flexible): outcomes Gone / Reusable / Abort; never treats Missing as ready while service still exists (**M-03**); bounded poll; injectable seams
- [ ] T3.2 [US2] Replace `kiosk-postinstall.ps1:96-104` skip-if-exists with wait + Gone→`New-Service` / Reusable→reuse; **never** `Start-Service` while marked-for-delete (**AC-2**)
- [ ] T3.3 [US2] On **both** Gone (after New-Service) and Reusable: reapply binary path, start type Automatic, `sc failure`, `sc sdset` with **current** `$sid` (**AC-3**, **M-05**)
- [ ] T3.4 [US3] On Abort / deadline: `Write-Host` `CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-register reason=… status=… elapsed_ms=…` then `exit $script:CheckpointSetupExitFailKioskPostinstall` (**AC-4**, **M-04**, **M-07**)
- [ ] T3.5 [P] [US3] Keep `Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5` and `phase=guard-running` block unchanged (`:117-126`) (**AC-5**, **M-06**)
- [ ] T3.6 [US2][US3] Make T1.2 / T1.3 Pester cases green

**Checkpoint**: Register/reuse correct; abort red with guard-register; stability 30/5 intact.

---

## Phase 4 — B-5 observability + diagnostics (AC-6) + docs optional

- [ ] T4.1 [US4] `Invoke-B5-KioskInstall.ps1`: before any throw on install #1 / uninstall / install #2, print/tail the relevant Inno log (**include `$log2`**) (**AC-6**, **M-08**)
- [ ] T4.2 [P] [US4] Keep exit ∉ {0,3010} → throw; keep fingerprint differ assert; **do not** add sleeps between uninstall and reinstall as the fix
- [ ] T4.3 [P] [US4] Update `scripts/windows/Write-InstallerAcceptanceStepDiagnostics.ps1` (and `Invoke-AcceptanceCommon.ps1` B-5 diag block `:853-863` if needed) to also surface `b5-kiosk-install-second.log` — **diagnostics only**
- [ ] T4.4 [P] Make T1.4 green
- [ ] T4.5 [P] Optional: `installer/README.md` + `docs/install/kiosk-install.fa.md` mention `phase=guard-register` under code 150

**Checkpoint**: Second-log printed on failure; harness AC-6 green.

---

## Phase 5 — Mutants + Windows CI (AC-7) + fence

- [ ] V1 M-01: remove uninstall wait → AC-1/AC-7 red → revert → green
- [ ] V2 M-02: skip pending-delete wait → AC-2/AC-8 red → revert → green
- [ ] V3 M-03: Missing-as-ready while exists → fail → revert → green
- [ ] V4 M-04: deadline success/exit 0 → AC-4 fail → revert → green
- [ ] V5 M-05: skip SDDL/failure on reuse → AC-3 fail → revert → green
- [ ] V6 M-06: change StableSeconds 0 or raise timeout → AC-5 pin fail → revert → green
- [ ] V7 M-07: abort line missing phase/reason → AC-4 fail → revert → green
- [ ] V8 M-08: second-install failure without log2 print → AC-6 fail → revert → green (follow-up class if only this survives)
- [ ] C1 Diff fence: only allow-listed `installer/**` + diagnostics script + optional `docs/install/**` + `specs/028-*/**`; **0** Guard/Core/Core.Tests
- [ ] C2 Grep touched scripts: no fixed-sleep-as-fix; no exit-code fake-green; no `pkill -f/-P`; no Postgres; BOM on Persian `.ps1`; quoted `Start-Process` paths
- [ ] C3 Windows CI: B-5 green + B-7 still green on exact Stage 3 SHA (**AC-7**)
- [ ] C4 [P] Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: All mutants killed; fence clean; CI B-5/B-7 green.

---

## Phase 6 — Polish

- [ ] T5.1 [P] Reconfirm classification remains PROVEN INSTALLER PRODUCT DEFECT — fix in installer, not Guard src
- [ ] T5.2 [P] Record mutant + CI evidence as parent requires (bot store / PR body in implement stage)
- [ ] T5.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all installer work.
- Phase 1 RED before Phase 2/3 GREEN.
- Phase 2 uninstall wait can proceed in parallel with Phase 3 postinstall once Common helper seams exist (shared module — coordinate).
- Phase 4 after B-5 behaviour stable enough to assert log2 print.
- Phase 5 after GREEN; C3 needs Windows CI.
- **M-01..M-08** are mandatory kills (empirical).

## Implementation strategy

1. Gate → RED injected Pester (AC-8) + B-5 log2 harness (M-08).
2. Common delete/ready helpers with injectables → uninstall wiring (AC-1).
3. Postinstall wait + always-reapply config + `phase=guard-register` abort (AC-2..AC-4); leave 30/5 (AC-5).
4. B-5 + diagnostics second log (AC-6).
5. Mutants + Windows CI B-5/B-7 (AC-7).
6. Never edit Guard/Core; never fake-green; never fixed-sleep fix.

## Notes

- Existing `Invoke-B5-KioskInstall.ps1:56` `Start-Sleep -Seconds 5` after success is **not** the uninstall→reinstall fix; do not extend it to paper over SCM races.
- Prefer behavioural injected tests for new waits; retain existing KioskInstallStatic source-order pins only as AC-5/M-06 regression for the **stability** block.
