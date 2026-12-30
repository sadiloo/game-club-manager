# /speckit.analyze — GuardWatchdogLog concurrency (`specs/030-firewall-fifo-reassert-flake`)

**Date:** 2026-12-21  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `5aea6dccde21f7e6e7d63c9f71815ad6f407379818bb4319d6c343917431397b`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `06d4b1e1a632e369043df749d89cf8f600bf0dc8`  
**Verdict:** **PASS** — ready for implement approval only (no product/test code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **AC-1..AC-6** and **M-01..M-05** map cleanly to FRs, design sections, and task IDs. Classification (**REAL PRODUCT DEFECT** in `GuardWatchdogLog.cs` — concurrent `File.AppendAllText` + swallowed `IOException` dropping `PIPE_TIMELINE` lines) is respected: Stage 3 fence is `GuardWatchdogLog.cs` + new `GuardWatchdogLogTests.cs` (+ optional `GuardWatchdogTimelineReader.cs` share parity) + this specs dir, with **zero** planned edits to `InternetPipeServer.cs`, `WindowsPcInternetGuardPersistenceIntegrationTests.cs`, Lane 2 (`KioskRuntimeInternetApplyTests.cs` / `specs/029-*/**`), installer, Server, or Kiosk.Core. Plan references **real** symbols and line numbers verified at `06d4b1e1` (`GuardWatchdogLog.cs:14-30` / `:24`, InternalsVisibleTo `:4`+`:30-33`, persistence test `:519`/`:609-613`, reader shares `:64-68`/`:96`, CI `:192`/`:238-242`). Forbidden tactics (Sleep workarounds in tests/server, Skip, weakened asserts, regex-as-proof, unbounded retry) are explicit across all three docs. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | Criteria says “78+ call sites / 13 files”; base count is **76** sites / **12** files | **Accepted** — same defect class; docs cite measured 76/12 |
| A2 | LOW | Criteria CI alias `dotnet-test-pc-internet-firewall` vs workflow step name `pc internet firewall integration` | **Accepted** — both map to `ci-integration.ps1 -PcInternetFirewallOnly` (`ci.yml:238-242`) |
| A3 | LOW | Exact `maxAttempts` / backoff ms not numerically locked beyond covering ~80–150 ms hold | **Accepted** — AC-2 behavioural; FR-009 forbids unbounded; Stage 3 picks constants |
| A4 | LOW | Optional `ReadLinesSince` `| FileShare.Delete` may be skipped | **Accepted** — criteria marks optional; product AC-3 is on the writer |
| A5 | LOW | Duplicate InternalsVisibleTo (Include + AssemblyAttribute) | **Accepted** — both already friend the test assembly; no edit required |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 multi-thread ≥1600 lines intact | US1 + FR-001 | §1 | T1.2, T2.2, T2.7, V1 |
| AC-2 transient exclusive-lock retry | US2 + FR-002 | §2 | T1.3, T2.4, T2.7, V2 |
| AC-3 FileShare ReadWrite\|Delete | US3 + FR-003 | §3 | T1.4, T2.3, T2.7, V3 |
| AC-4 non-fatal + lock release | US2 + FR-004 | §4 | T1.5, T2.6, V5 |
| AC-5 dir create + UTF-8 no BOM + format | US3 + FR-005 | §4 | T1.5, T2.5, V4, V5 |
| AC-6 Windows CI (tickets, tests, 0 gaps, 5/5) | US4 + FR-006 | §5–6 | T3.2–T3.4, C3 |
| M-01 remove lock / unsync AppendAllText | FR-007 | §7 | V1 |
| M-02 maxAttempts=1 / no retry | FR-007 | §7 | V2 |
| M-03 share None/Read | FR-007 | §7 | V3 |
| M-04 remove CreateDirectory | FR-007 | §7 | V4 |
| M-05 rethrow or drop timestamp/newline | FR-007 | §7 | V5 |
| Fence 0 PipeServer / persistence / Lane 2 | Scope + FR-008 | Structure | T001, T003, C1 |
| Bounded retry / no Sleep workaround / no Skip / no regex proof | FR-009 + Out of Scope | Risks + Constitution | T1.6, C2 |
| Business clarify = 0 | Clarifications | Clarifications applied | T002 |
| InternalsVisibleTo already present | Preflight + FR-010 | Technical context | T003 |
| Full Product Mutant Gate + real Windows net48 | Gate Profile + RED→GREEN | §6–7 | Phase 1 note, V1–V5, C3 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| PO decisions = 0 (criteria) | Clarifications rationale | Summary | T000 gate only |
| Classification REAL PRODUCT DEFECT | Goal + Scope | Summary | T5.1 |

## Scope creep / Lane 2 fence check

| Risk | Status |
|------|--------|
| `InternetPipeServer.cs` | **Forbidden** — FIFO audited sound |
| `WindowsPcInternetGuardPersistenceIntegrationTests.cs` | **Forbidden** — assert stays strong |
| `KioskRuntimeInternetApplyTests.cs` / `specs/029-*/**` | **Forbidden** — Lane 2 overlap 0 |
| `installer/**`, `src/GameClub.Server/**`, `src/GameClub.Kiosk.Core/**` | **Forbidden** |
| Sleep/Delay to space out log writes in tests/server | **Forbidden** |
| `[Fact(Skip=…)]` / weakened asserts / regex-as-proof | **Forbidden** |
| Unbounded retry in Append | **Forbidden** — FR-009 |
| Implementing product/test code in Stage 1 | **None** — specs only |
| Push / PR this stage | Push OK / **PR forbidden** |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Defect = unsync AppendAllText + swallowed IOException → dropped PIPE_TIMELINE | Yes |
| `GuardWatchdogLog.cs:14-30` / `:24` sole AppendAllText | Yes |
| `AppendToPath` new internal core; `Append` routes to LogPath | Yes |
| InternalsVisibleTo already → Windows.IntegrationTests | Yes |
| TFM product net48; tests net48 under `#if NET48` + Trait | Yes |
| Persistence hold test `:519` / assert `:609-613` read-only | Yes |
| Reader shares `:64-68` vs optional `:96` | Yes |
| CI job `:192` + firewall step `:238-242` | Yes |
| AC-1..AC-6 + M-01..M-05 mapped to tasks | Yes |
| Full Product Mutant Gate on real Windows net48 | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **28** (T000–T003, T1.1–T1.6, T2.1–T2.7, T3.1–T3.4, V1–V5, C1–C4, T5.1–T5.3) |

## Required proof checklist (criteria AC/M + gate)

| Proof | Planned? |
|-------|----------|
| AC-1 ≥1600 concurrent lines intact | Yes — T1.2 / T2.2 / V1 |
| AC-2 transient exclusive lock retry | Yes — T1.3 / T2.4 / V2 |
| AC-3 share ReadWrite\|Delete + concurrent reader | Yes — T1.4 / T2.3 / V3 |
| AC-4 non-fatal + lock release | Yes — T1.5 / T2.6 / V5 |
| AC-5 dir + format + UTF-8 no BOM | Yes — T1.5 / T2.5 / V4 / V5 |
| AC-6 both hold tickets + GuardWatchdogLogTests + 0 seq gaps + 5/5 CI | Yes — T3.2–T3.4 / C3 |
| M-01..M-05 empirical behavioural kills on Windows net48 | Yes — V1–V5 |
| Fence 0 PipeServer / persistence / Lane 2 | Yes — C1 |
| No Sleep workaround / Skip / weaken / regex proof / unbounded retry | Yes — C2 |
| RED before GREEN on real Windows | Yes — Phase 1 → Phase 2 |

## Line-number verification (base `06d4b1e1`)

| Reference in Stage 1 docs | Verified |
|---------------------------|----------|
| `GuardWatchdogLog.cs:8-12` LogPath | Yes |
| `GuardWatchdogLog.cs:14-30` Append + catch | Yes |
| `GuardWatchdogLog.cs:24` sole `File.AppendAllText` in Guard | Yes (`rg` one hit) |
| `AppendToPath` absent on base | Yes |
| Guard `TargetFramework` net48 (`csproj:9`) | Yes |
| InternalsVisibleTo Include `:4` + AssemblyAttribute `:30-33` | Yes |
| Test `TargetFrameworks` net48;net10.0 (`csproj:4`); Guard ref `:35` | Yes |
| Persistence `[Trait("Category", "PcInternetFirewall")]` `:29` | Yes |
| `internet_pipe_mutating_apply_fifo_during_early_reassert_hold` `:519` | Yes |
| `holdReleases` / `Assert.Equal(2, …)` `:609-613` | Yes |
| `ReadAllTextWithShare` `FileShare.ReadWrite \| FileShare.Delete` `:64-68` | Yes |
| `ReadLinesSince` `FileShare.ReadWrite` only `:96` | Yes |
| CI job `windows-2022 kiosk integration` `:192` | Yes |
| Firewall step `-PcInternetFirewallOnly` `:238-242` | Yes |
| Call sites ≈76 / 12 files | Yes (`rg` count) |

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

**PASS.** Stage 1 artifacts are complete and internally consistent with **0 critical gaps/contradictions**. Next step: implement approval, then Phase 0→4 under the GuardWatchdogLog allow-list with Windows net48 RED→GREEN, M-01..M-05 kills (Full Product Mutant Gate), 0 `PIPE_TIMELINE` seq gaps, and 5/5 PR CI on the exact SHA. No product or test code in this commit. **NO PR** this stage.
