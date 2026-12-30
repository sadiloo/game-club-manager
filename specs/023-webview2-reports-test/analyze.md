# /speckit.analyze — WebView2 Reports Verification Tests (`specs/023-webview2-reports-test`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `844b951a596108698139c2efe092b2676161807293a3761c1b90357f821d010e`  
**Clarify lock:** **0 open ambiguities** (spec § Clarifications)  
**Base:** `e3cd3ffc30c1567ebc7c1eb26def7420e8990304`  
**Verdict:** **PASS** — ready for implement approval only (no test/product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Criteria **G1..G4** and **AC-1..AC-6** map cleanly to FRs, design sections, and task IDs. The Stage 3 fence is strictly `tests/GameClub.Shell.Windows.IntegrationTests/**` + this specs dir, with **zero** planned overlap with PR #113 and **zero** `src/**` / migration / CI-script edits. Plan references **real** harness names only (`WpfStaApplicationFixture`, `WpfStaApplicationCollection`, `ShellCiHttp`, `MainWindow` / `PanelWebView` / `PanelCoreWebView2ForTests` / `AfterWirePanelWebViewForTests`, `Get-CiShellIntegrationTestFilterForExecution`, `Invoke-CiPhaseInventoryGate`, phase `dotnet-test-windows-shell`, job `windows-2022 shell`). G2 is correctly scoped to **one** verified RED demo (`t1566`), not an app-code mutant matrix. Printing is explicitly out of scope. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | Exact new helper file split (`ShellCiHttp` extend vs `ShellReportsSeedHttp`) left optional | **Accepted** — plan allows either; both under allow-list |
| A2 | LOW | Private wait helpers today live inside `ShellPanelNavigationFailureTests` | **Accepted** — plan allows duplicate or factor into shared helper in same test project |
| A3 | LOW | Daily API is Gregorian while UI inputs are Jalali | **Accepted** — plan/spec call out `jalaliToGregorian` / ground-truth Gregorian query |
| A4 | LOW | `Assert-PhaseInventory` enforces Executed vs Discovered; Failed/Skipped==0 come from green test run + logged counts | **Accepted** — criteria G1 requires all three; tasks C2 check gate logs + zero failures/skips |
| A5 | LOW | Concrete seed HTTP sequence (which operator endpoints) not micro-specified | **Accepted** — criteria require live HTTP seeding + API ground truth; Stage 3 chooses minimal existing operator APIs without editing `src/**` |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| G1 exact-SHA 5/5 + shell inventory gate | Gaps + FR-008 + SC-001 | §1 + phases | C1–C3 |
| G2 one verified RED demo (`t1566`) | Gaps + FR-009 | §9 | V1–V3 |
| G3 no regex/source-text proofs | Gaps + FR-011 | Summary + §6 | Phase 2 rule / T3.4 |
| G4 no Skip / fake-green / swallowed failures | Gaps + FR-012 | §2 + §8 | T1.3, T2.*, T3.2 |
| AC-1 Manager/Operator role boundary | US1 + FR-001/002 | §4 | T2.1–T2.3 |
| AC-2 Daily DOM numeric parity | US2 + FR-003 | §5–§6 | T1.2, T2.4–T2.5, T3.1–T3.3 |
| AC-3 Monthly table + filter switch | US3 + FR-004 | §5–§6 | T2.6–T2.7 |
| AC-4 Close preview pending/gift | US4 + FR-005 | §7 | T2.8 |
| AC-5 fa/rtl + zero console/dialogs | US5 + FR-006 | §3 | T1.4, T2.9 |
| AC-6 clean teardown | US6 + FR-007 | §8 | T2.10 |
| Fence 0 `src/**` / 0 PR #113 / 0 CI edits | Scope + FR-013 | Structure forbidden | T001, T3.4, T4.2 |
| Printing out of scope | Scope + FR-014 | §10 | T4.2 |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open ambiguities | Clarifications | Clarifications applied | T002 |
| No `clarify-questions.md` | Explicit | Explicit | N/A |
| Persian labels locked | AC-1..AC-4 + ground truth | Verbatim selectors/copy | T2.* assert strings |
| Printing out of scope | Out of Scope | §10 | T4.2 |

## Scope creep / PR #113 fence check

| Risk | Status |
|------|--------|
| `src/GameClub.Billing/**` / PaymentRounding / Accounts | **Forbidden** |
| `src/GameClub.Server/wwwroot/operator/**` | **Forbidden** |
| EF migration `PcOvershootWriteOffCap` / any migrations | **Forbidden** |
| `MemberBillComposer` / Operator member services from #113 | **Forbidden** |
| `scripts/windows/ci-shell.ps1` / `.github/workflows/ci.yml` | **Forbidden** — Trait discovery only |
| Printing / Ctrl+P report flows | **Out of scope** |
| App-code mutant matrix / 20× soak | **Out of scope** (G2 single RED demo only) |
| Implementing tests/product code in Stage 1 | **None** — specs only |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Test-only fence + auto WindowsShell discovery | Yes |
| Real class/helper/trait/gate names (no inventions) | Yes |
| AC-1..AC-6 → FR-001..007 → T2.1..T2.10 | Yes |
| G1 → C1–C3; G2 → V1–V3; G3/G4 → FR-011/012 | Yes |
| `Invoke-CiPhaseInventoryGate` / filter string | Yes |
| 5 CI job display names | Yes |
| `[NEEDS CLARIFICATION]` remaining | **None** |
| Task checkbox items (excl. headers) | **28** (T000–T003, T1.1–T1.4, T2.1–T2.10, T3.1–T3.4, V1–V3, C1–C3, T4.1–T4.3) |

## Required proof checklist (criteria gates + ACs)

| Proof | Planned? |
|-------|----------|
| Manager reports panel visible + controls interactive | Yes — T2.1 |
| Operator panel hidden + HTTP 403 on report fetches | Yes — T2.2–T2.3 |
| Daily 11-column RTL numeric parity vs API/seed | Yes — T2.4–T2.5 |
| Monthly summary + 13-col day table + `جمع` + pending | Yes — T2.6 |
| Empty-month filter switch then restore | Yes — T2.7 |
| Close-preview pending + gift separation captions | Yes — T2.8 |
| fa/rtl + zero probe counters + empty `#error` | Yes — T1.4, T2.9 |
| try/finally teardown; no Shutdown/ExitShell | Yes — T2.10 |
| One G2 RED demo then GREEN | Yes — V1–V3 |
| Exact-SHA 5/5 + inventory Executed==Discovered, Failed==0, Skipped==0 | Yes — C1–C3 |
| Zero regex behavioural proofs / zero Skip | Yes — FR-011/012 / Phase 2 rule |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open ambiguities**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent. Next step: implement approval, then Phase 0→5 under the test-only fence. No `src/**` or CI-script edits in this commit. Planned Stage 3 confirms **zero overlap** with PR #113 and printing remains out of scope.
