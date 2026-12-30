# /speckit.analyze — Kiosk postinstall password complexity (`specs/031-kiosk-postinstall-password`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `78c69df01894cc40042442b575f9de286a61e8ab9addf323f1578f46379312ea`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `cc05470f1c92c45339d929208c46e0c29b24de53`  
**Verdict:** **PASS** — ready for implement approval only (no installer/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-9** and **M-01..M-12** map cleanly to FRs, design sections, and task IDs. Classification (**REAL INSTALLER PRODUCT DEFECT** — `New-CheckpointRandomPassword` lacks class guarantees → intermittent Windows `InvalidPasswordException` → kiosk Setup exit **150**) is respected: Stage 3 fence is `installer/tools/CheckpointInstall.Common.psm1` (+ optional `kiosk-postinstall.ps1`), `installer/tests/**`, optional `installer/tools/acceptance/**`, + this specs dir, with **zero** planned edits to `src/**`, repo-root `tests/**`, or `.github/**` (Lane 2 overlap **0**). Plan references **real** symbols and line numbers verified at `cc05470f` (`Common.psm1:158-168` / export `:496`, `kiosk-postinstall.ps1:38/44/47/52/54/140-143`, `server-postinstall.ps1:140/149/300`, `checkpoint-setup-exit-codes.ps1:19`, BOM on Common/kiosk/server tools, `PowerShell51InstallerStatic` / `Test-StagedPayloadEncoding`). Forbidden tactics (regenerate-until-success, regex-as-proof, fake-green, GetInt32/ternary/`??`, password logging) are explicit across all three docs. Alphabet Length **60** (criteria commentary “59”) noted as non-blocking ground-truth correction. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open business ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Criteria says alphabet “59 / 24 L”; measured string Length is **60** (25 lower) | **Accepted** — spec/plan record measured Length; defect (no class guarantee + modulo bias) unchanged; Stage 3 uses explicit class alphabets |
| A2 | LOW | New test file name (`CheckpointRandomPassword.Tests.ps1`) is a plan suggestion | **Accepted** — behaviour locked by AC; Stage 3 may rename under `installer/tests/**` |
| A3 | LOW | RNG seam shape (scriptblock vs interface vs module variable) left to Stage 3 | **Accepted** — FR-004 / plan §2 require injectable GetBytes; default live CSPRNG |
| A4 | LOW | Optional `kiosk-postinstall.ps1` edit only if M-11/M-12 pins need it | **Accepted** — prefer Common-only product fix |
| A5 | LOW | Criteria CI log line `:38` vs base `Set-LocalUser` at `:44` | **Accepted** — spec Preflight documents staged-vs-base drift; same exposure |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 ≥1 each of 4 classes; ≥10k behavioural | US1 + FR-001 | §1 | T1.5, T2.1, T2.5, V1–V4 |
| AC-2 exact Length; min 14 throw; kiosk 32 | US1 + FR-002 | §1 | T1.5, T2.1, T3.4, V9, V12 |
| AC-3 CSPRNG + rejection + Fisher–Yates + seam | US2 + FR-003/004 | §2 | T1.2–T1.4, T2.2, T2.5, V5–V8 |
| AC-4 Windows ≥200 + B-5/B-7 | US3 + FR-005 | §3 | T1.6, T3.1–T3.2, C3 |
| AC-5 alphabet safety + Password= round-trip | US4 + FR-006 | §4 | T1.7, T2.3, T2.6, V10 |
| AC-6 no plaintext leakage | US4 + FR-007 | §5 | T1.8, T3.3, V11 |
| AC-7 PS 5.1 (no GetInt32/ternary/??) | US4 + FR-008 | §2/§6 | T1.9, T2.2, T3.6, C2 |
| AC-8 UTF-8 BOM + Test-StagedPayloadEncoding | US4 + FR-009 | §6 | T2.4, T3.6, C2 |
| AC-9 existing installer tests + exit 150 | US4 + FR-010 | §6 | T3.5, C3 |
| RED→GREEN deterministic + statistical | Goal + SC-002 | §7 | T1.3–T1.5, T2.5, T5.2 |
| M-01..M-12 product kills | FR-011 | §8 | V1–V12 |
| Fence 0 src / 0 repo tests / 0 .github / Lane 2 | Scope + FR-012 | Structure | T001, T003, C1 |
| Forbidden fixes | FR-013 | §9 + Risks | C2 |
| Business clarify = 0 | Clarifications | Clarifications applied | T002 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria) | Clarifications rationale | Summary | T000 gate only |
| Classification product defect | Goal + Scope | Summary | T5.1 |
| Min Length 14 / default 24 / kiosk 32 | Clarifications technical locks | Clarifications applied | T2.1, T3.4 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| `src/**` | **Forbidden** |
| Repo-root `tests/**` (incl. `tests/GameClub.Kiosk.Core.Tests/**`) | **Forbidden** — Lane 2 overlap 0 |
| `.github/**` | **Forbidden** — use existing installer CI wiring |
| `scripts/**` | **Forbidden** unless justified+approved (not planned) |
| `New-CheckpointRandomSecret` behaviour change | **Out of scope** |
| Regenerate-until-success / generate-then-validate substitute | **Forbidden** |
| Regex/source-text as behavioural proof | **Forbidden** |
| Fake-green / disable complexity policy / catch InvalidPassword | **Forbidden** |
| `GetInt32` / ternary / `??` / `pwsh` | **Forbidden** |
| Implementing installer/product code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = no class guarantee in `New-CheckpointRandomPassword` → exit 150 | Yes |
| `Common.psm1:158-168` body + `:496` export | Yes |
| Kiosk `:38` Length 32; `:44` Set-LocalUser; `:47` New-LocalUser; `:52`/`:54` net.exe | Yes |
| Server `:149` shared consumer; `:140` Password= parse | Yes |
| Exit 150 at `checkpoint-setup-exit-codes.ps1:19` | Yes |
| BOM on Common / kiosk-postinstall / server-postinstall | Yes |
| AC-1..AC-9 + M-01..M-12 mapped to tasks | Yes |
| Full Product Mutant Gate + 5/5 CI incl. B-5/B-7 | Yes |
| Helper/test file naming flexible but behaviour locked | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **42** (T000–T003, T1.1–T1.9, T2.1–T2.6, T3.1–T3.6, V1–V12, C1–C4, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| Deterministic fixed-byte-stream class-miss RED on old algorithm | Yes — T1.2–T1.3 |
| Statistical ≥10k RED (class miss + modulo bias) | Yes — T1.4 |
| GREEN same tests on fixed generator | Yes — T2.5 |
| Windows weak password → InvalidPasswordException (RED) | Yes — T1.6 / T3.2 |
| Windows ≥200 generated passwords → 0 InvalidPasswordException | Yes — T3.1 |
| ≥10k all four classes on product generator | Yes — T1.5 / T2.5 |
| CSPRNG + rejection + shuffle (M-05..M-08) | Yes — T2.1–T2.2 / V5–V8 |
| Alphabet safety + Password= round-trip (M-10) | Yes — T1.7 / T2.6 / V10 |
| No plaintext leakage (M-11) | Yes — T3.3 / V11 |
| PS 5.1 static + NoPwsh + BOM encoding | Yes — T3.6 |
| Exit 150 + existing installer tests | Yes — T3.5 |
| B-5 + B-7 + 5/5 PR CI on exact SHA | Yes — C3 |
| M-01..M-12 empirical kills | Yes — V1–V12 |
| Fence 0 src / 0 repo tests / 0 .github | Yes — C1 |
| No regenerate-until-success / fake-green | Yes — C2 |

## Line-number verification (base `cc05470f`)

| Reference in Stage 1 docs | Verified |
|---------------------------|----------|
| `CheckpointInstall.Common.psm1:158-168` `New-CheckpointRandomPassword` | Yes |
| Alphabet literal Length **60** (24U+25L+8D+3S); `$b % $chars.Length` at `:165` | Yes |
| `RandomNumberGenerator.Create().GetBytes` at `:162`; no dispose | Yes |
| Export `"New-CheckpointRandomPassword"` at `:496` | Yes |
| `New-CheckpointRandomSecret` at `:68-73` (out of scope) | Yes |
| `kiosk-postinstall.ps1:38` Length 32; `:44` Set-LocalUser; `:47` New-LocalUser; `:52`/`:54` net.exe | Yes |
| Test hooks `:13-18`; fingerprint `:140-143`; “Never log password” `:144` | Yes |
| Abort exits via `$script:CheckpointSetupExitFailKioskPostinstall` `:16`/`:101`/`:136` | Yes |
| `server-postinstall.ps1:140` Password= parse; `:149` generator; `:300` connection string | Yes |
| `checkpoint-setup-exit-codes.ps1:19` = 150 | Yes |
| `KioskTrustFileAcl.Tests.ps1:14` fixed `P@ssw0rd!`+hex (unchanged) | Yes |
| `PowerShell51InstallerStatic.Tests.ps1` bans `??` / `?.` / ternary AST / `-Parallel` | Yes |
| `NoPwshInstaller.Tests.ps1` bans `\bpwsh\b` under `installer/` | Yes |
| `Test-StagedPayloadEncoding.ps1` BOM-or-ASCII + PS 5.1 parse | Yes |
| BOM present on Common / kiosk-postinstall / server-postinstall (`file` → UTF-8 with BOM) | Yes |
| `Invoke-B5-KioskInstall.ps1` fingerprint + length ≥24 + second-install differ | Yes |
| `Invoke-B7-KioskUpgrade.ps1` present under acceptance | Yes |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open business questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→5 under the installer allow-list with deterministic + statistical RED→GREEN, Windows ≥200 LocalAccounts proof, M-01..M-12 kills, and exact-SHA 5/5 CI including B-5/B-7. No installer or product code in this commit. **NO PR** this stage.
)
