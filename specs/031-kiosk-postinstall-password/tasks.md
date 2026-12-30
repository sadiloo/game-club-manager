# Tasks: Kiosk postinstall — `New-CheckpointRandomPassword` complexity defect

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/kiosk-postinstall-password`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. Fence: `installer/tools/CheckpointInstall.Common.psm1` (+ optional `installer/tools/kiosk-postinstall.ps1`), `installer/tests/**`, `installer/tools/acceptance/**` only if needed, `specs/031-kiosk-postinstall-password/**`. **0** `src/**`, **0** repo-root `tests/**`, **0** `.github/**`, **0** Lane 2 overlap. No regenerate-until-success; no regex-as-behavioural-proof; no fake-green; no password logging; no PS7-only APIs. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-9** and **M-01..M-12**.

---

## Phase 0 — Gate (before any installer edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/031-kiosk-postinstall-password` (or parent GO) before writing product/test code under `installer/**`
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `installer/**` / `src/**` / `.github/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `78c69df01894cc40042442b575f9de286a61e8ab9addf323f1578f46379312ea` unchanged
- [ ] T003 [P] Confirm base SHA `cc05470f1c92c45339d929208c46e0c29b24de53` ancestry; confirm **0** planned overlap with Lane 2; confirm ground truth lines (`Common.psm1:158-168`, `kiosk-postinstall.ps1:38/44/47/52/54`, `server-postinstall.ps1:140/149`, exit codes `:19`)

---

## Phase 1 — RED tests (no product green yet)

**Purpose**: Prove AC-1/AC-3 gaps on the base generator before rewriting it.

### US1 / US2 — Deterministic + statistical class/bias (AC-1, AC-3, §5)

- [ ] T1.1 [P] [US1][US2] Add `installer/tests/CheckpointRandomPassword.Tests.ps1` (name flexible) importing `CheckpointInstall.Common.psm1`
- [ ] T1.2 [P] [US2] Implement / reserve RNG **fixed-byte-stream seam** contract in the test file (call product seam once Stage 3 adds it; until then, host a **local copy of the old `% Length` algorithm** for RED deterministic proof so the test fails for the right reason on base)
- [ ] T1.3 [P] [US1][US2] RED deterministic: fixed byte stream → old algorithm password **fails** four-class check (no digit and/or no symbol) (**§5.1**)
- [ ] T1.4 [P] [US1][US2] RED statistical: ≥10,000 samples of old algorithm → nonzero class-miss rate + detectable modulo bias (~5/4 on first `256%N` chars) (**§5.2**, **AC-3**)
- [ ] T1.5 [P] [US1] RED skeletons (expect fail until GREEN): ≥10,000 samples of **product** `New-CheckpointRandomPassword` must all have four classes (**AC-1**); Length exact; Length &lt; 14 throws (**AC-2**)

### US3 — Windows weak-password RED (AC-4)

- [ ] T1.6 [P] [US3] Add Windows-only test (skip non-Windows) that applies a known complexity-failing password (from old algorithm / fixed stream) via `Set-LocalUser`/`New-LocalUser` and expects `InvalidPasswordException` under complexity (**§5.1 Windows leg**)

### US4 — Alphabet / leakage / static pins (AC-5..AC-9)

- [ ] T1.7 [P] [US4] Alphabet unsafe-char negative asserts (will kill **M-10**); connection-string `Password=` round-trip fixture mirroring `server-postinstall.ps1:140`
- [ ] T1.8 [P] [US4] Stream-capture leakage harness plan against kiosk-postinstall / user-setup fragment (**AC-6**, **M-11**) — may be RED-incomplete until GREEN if product path needed; do not log passwords in the test itself beyond comparison
- [ ] T1.9 [P] [US4] Confirm existing `PowerShell51InstallerStatic`, `NoPwshInstaller`, `StagedPayloadEncoding`, `PostinstallPhaseExitCodes` (150) still invoked by installer test runner — no skips

**Checkpoint**: Phase 1 tests exist; deterministic + statistical RED against old algorithm proven; product AC-1 sample test is RED on base. No Skip used to hide failures. No product green yet. No regenerate-until-success helper added.

---

## Phase 2 — GREEN generator rewrite (AC-1, AC-2, AC-3, AC-5, AC-7, AC-8)

**Target file**: `installer/tools/CheckpointInstall.Common.psm1` (`New-CheckpointRandomPassword` `:158-168`).

- [ ] T2.1 [US1][US2] Rewrite `New-CheckpointRandomPassword`: min Length 14 throw; guarantee one upper/lower/digit/symbol; fill via rejection sampling; Fisher–Yates with CSPRNG indices; exact Length (**AC-1**, **AC-2**, **AC-3**)
- [ ] T2.2 [US2] Add production-safe RNG byte seam (injectable GetBytes; default live `RandomNumberGenerator`) — **no** `GetInt32`, ternary, `??` (**AC-3**, **AC-7**, **M-08**)
- [ ] T2.3 [P] [US4] Keep alphabet printable ASCII; symbols safe (`!@#` baseline); exclude AC-5 forbidden set (**AC-5**, **M-10**)
- [ ] T2.4 [P] [US4] Preserve UTF-8 **BOM** on `CheckpointInstall.Common.psm1`; keep `Export-ModuleMember` entry for `New-CheckpointRandomPassword` (`:496`) (**AC-8**)
- [ ] T2.5 [US1][US2] Make T1.3–T1.5 GREEN on the fixed generator (deterministic + ≥10k class + length); statistical GREEN shows 0 class misses and no old-magnitude bias; positions not pinned (**§5.3**, **M-05..M-07**)
- [ ] T2.6 [P] [US4] Make T1.7 alphabet / Password= round-trip GREEN

**Checkpoint**: Shared generator meets AC-1..AC-3/AC-5 under box-side tests; PS 5.1 dialect only.

---

## Phase 3 — Windows acceptance + leakage + call-site pins (AC-4, AC-6, AC-9, M-11, M-12)

- [ ] T3.1 [US3] GREEN Windows ≥200 `New-LocalUser`/`Set-LocalUser` with freshly generated passwords; throwaway user cleaned up; 0 `InvalidPasswordException`; do **not** disable complexity policy (**AC-4**)
- [ ] T3.2 [P] [US3] Keep T1.6 weak-password RED proof available (old algorithm / fixture) so complexity failure remains demonstrable
- [ ] T3.3 [US4] GREEN stream-capture: generated plaintext absent from stdout/stderr/transcript; fingerprint-only line OK; **no** new password logging (**AC-6**, **M-11**)
- [ ] T3.4 [P] [US1] Optional: touch `kiosk-postinstall.ps1` **only if** needed for Length-32 pin / leakage harness — keep `:38` Length 32; do not lower Length (**M-12**); keep BOM
- [ ] T3.5 [P] [US4] Verify exit-150 contract unchanged (`checkpoint-setup-exit-codes.ps1:19`); existing `installer/tests/*.Tests.ps1` green (**AC-9**)
- [ ] T3.6 [P] [US4] `PowerShell51InstallerStatic` + `NoPwshInstaller` + `StagedPayloadEncoding` green (**AC-7**, **AC-8**)

**Checkpoint**: Real Windows applies succeed; no leakage; static/encoding/exit contracts green.

---

## Phase 4 — Mutants + Windows CI (AC-4/AC-9) + fence

- [ ] V1 M-01: drop guaranteed upper → AC-1 red → revert → green
- [ ] V2 M-02: drop guaranteed lower → AC-1 red → revert → green
- [ ] V3 M-03: drop guaranteed digit → AC-1 red → revert → green
- [ ] V4 M-04: drop guaranteed symbol → AC-1 red → revert → green
- [ ] V5 M-05: skip shuffle → position pin detect red → revert → green
- [ ] V6 M-06: biased shuffle (full-range / off-by-one j) → red → revert → green
- [ ] V7 M-07: modulo instead of rejection → bias detect red → revert → green
- [ ] V8 M-08: replace CSPRNG with Get-Random/System.Random → AC-3 red → revert → green
- [ ] V9 M-09: Length±1 / ignore Length → AC-2 red → revert → green
- [ ] V10 M-10: add unsafe symbol (`;`/`"`) → AC-5 red → revert → green
- [ ] V11 M-11: log/Write-Host password in kiosk-postinstall → AC-6 red → revert → green
- [ ] V12 M-12: kiosk Length below minimum / revert call site to old generator → red → revert → green
- [ ] C1 Diff fence: only allow-listed `installer/**` + `specs/031-kiosk-postinstall-password/**`; **0** `src/**`, **0** repo-root `tests/**`, **0** `.github/**`, **0** Lane 2 files
- [ ] C2 Grep touched scripts: no regenerate-until-success; no fake-green; no `GetInt32`; no ternary/`??`; no `pwsh`; no plaintext password logging; BOM preserved
- [ ] C3 Windows CI: exact Stage 3 SHA → **5/5** `pull_request` green including `windows-2022 installer` **B-5** and **B-7** (**AC-4**, **AC-9**)
- [ ] C4 [P] Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: All 12 product mutants killed; fence clean; CI B-5/B-7 + 5/5 green.

---

## Phase 5 — Polish

- [ ] T5.1 [P] Reconfirm classification remains **REAL INSTALLER PRODUCT DEFECT** — fix in shared generator, not harness-only
- [ ] T5.2 [P] Record RED→GREEN + mutant + CI evidence as parent requires (bot store / PR body in implement stage)
- [ ] T5.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all `installer/**` work.
- Phase 1 RED before Phase 2 GREEN.
- Phase 3 after generator GREEN (Windows ≥200 depends on fixed passwords).
- Phase 4 after GREEN; C3 needs Windows CI on exact SHA.
- **M-01..M-12** are mandatory product kills (empirical).

## Implementation strategy

1. Gate → RED deterministic + statistical proofs against old algorithm + AC-1 product RED.
2. Rewrite `New-CheckpointRandomPassword` + seam → GREEN class/length/bias/alphabet.
3. Windows ≥200 LocalAccounts + leakage + static/encoding/exit-150.
4. Mutants M-01..M-12 + 5/5 CI incl. B-5/B-7.
5. Never edit `src/**` / repo-root `tests/**` / `.github/**`; never fake-green; never regenerate-until-success.

## Notes

- Prefer **Common.psm1-only** product edit; `kiosk-postinstall.ps1` optional.
- `server-postinstall.ps1:149` inherits the fix; do not change server script unless a round-trip fixture somehow requires it (prefer test-only fixture).
- `New-CheckpointRandomSecret` (`:68-73`) stays out of scope.
- `KioskTrustFileAcl.Tests.ps1:14` fixed test password unchanged.
- Criteria commentary “59 chars” vs measured Length **60** — use measured alphabets; defect unchanged.
)
