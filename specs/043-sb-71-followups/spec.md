# Feature Specification: SB #71 follow-ups (Issue #85)

**Feature Branch**: `cursor/sb-71-followups` (git); SpecKit dir `specs/043-sb-71-followups`

**Created**: 2026-12-22

**Status**: Stage 3 — **IMPLEMENT** under **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-9`)**. Locked F14 mutants `F14-M1/M2/M3/M5a/M5b`. **NO PR** this turn.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/briefs/sb-71-followups/criteria.md`, sha256 `67445724a4b094f6f84a11756a9aa8a87736fe29fcd9604463a9887536480c70`) — Issue #85 Lane 2; FULL gate (`F14/DEV-29` touches `src/GameClub.Shell/MainWindow.xaml.cs`).

**Base commit (Stage 1 branch root)**: `3c52436136203f9127cdee5d2ecbdd189579d2e8` (`main`, merge of PR #133).

**Classification (Stage 2)**: **FULL gate.** Shell behaviour (WPF + WebView2), product mutants for F14 close-checks, and the 20× stability loop are proved on real Windows CI (`shell-blank-race-checks` windows job + `windows-2022 shell`). Ubuntu/pwsh may only run preflight and extracted end-of-table self-tests that do not need WebView2. **Zero** UI copy, layout, styling, or page-design changes (`OC-2` option **(a)**). `@Ui/Ux` not needed.

**Parallel Lane 1**: PR #132 / Issue money-path work — **zero** file overlap (`src/GameClub.Server/**`, `tests/GameClub.Server.Tests/**`, `specs/009-*`, `specs/041-*`).

**Scope fence (Stage 3 implement — enforce verbatim; Stage 2 this run edits ONLY `specs/043-sb-71-followups/**`)**:

- **Allowed (only)**:
  - `src/GameClub.Shell/MainWindow.xaml.cs`
  - `src/GameClub.Shell/Shell/ShellSeams.cs` (deterministic F14 recreate seam)
  - `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPollerCloseRaceTests.cs`
  - `tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPlanAIntegrationTests.cs` (or a new recreate test file under the same Wpf folder)
  - `tests/GameClub.Shell.Windows.IntegrationTests/Seams/FakeShellSeams.cs` (if needed to reset the new seam)
  - `scripts/windows/shell-close-abort-mutant-suite.ps1`
  - `scripts/windows/shell-close-abort-stability-loop.ps1` (only if the new F14 test joins the 20× loop)
  - `.github/workflows/shell-blank-race-checks.yml`
  - `scripts/windows/shell-blank-race-pr-paths-guard.ps1`
  - `specs/043-sb-71-followups/**`
- **Forbidden**:
  - Any PR #132 files (`src/GameClub.Server/**`, `tests/GameClub.Server.Tests/**`, `specs/009-*`, `specs/041-*`)
  - `installer/**`, `src/GameClub.Kiosk*/**` (#84 / #82 areas)
  - `.github/workflows/ci.yml`, `.github/workflows/scratch-ci.yml` (**OC-8**: script-side fix only)
  - Any other folder outside the allow-list

**Stage 3 Gate Profile (FULL)**:
- Exact-SHA Windows CI green for `shell-blank-race-checks` (static + windows archive proof / mutant suite / 20× loop) and `windows-2022 shell`
- Required close-abort mutant rows **KILLED**; 27 needles `matchCount=1`; 20× loop 20/20 net48 + net10
- F14 product mutants **KILLED** by the recreate close-check behavioural test
- Verified RED demos **R-1..R-7** + clean control; fence clean vs allow-list

---

## Goal

Close Issue #85 non-blocking SB #71 follow-ups: add `_closed` re-checks in `RecreatePanelWebViewAsync` after its awaits (**F14/DEV-29**, option **(a)**), widen race-checks PR paths (**F16**), harden reflection readers (**N4**), drop STA-hostile `ConfigureAwait(false)` in the await helper (**N5**), count panel probes from Close (**F-r25-2**), add a load-failing precondition before post-close `NavigatePanelAsync` (**N2**), extract and CI-self-test the real end-of-table decision (**F-r25-3**), fix `-PreflightOnly` null `$LASTEXITCODE` with explicit `exit 0`, and record paperwork for **N1/F-r25-1** and the **N3/r21** allowed-equivalent ruling — without UI changes, without touching Lane 1, and without opening a PR in Stage 2.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `3c52436136203f9127cdee5d2ecbdd189579d2e8` |
| Criteria hash | **PASS** — sha256 `67445724a4b094f6f84a11756a9aa8a87736fe29fcd9604463a9887536480c70` |
| Feature dir | **PASS** — `specs/043-sb-71-followups` (next free after 042 on main; 041 is Lane 1) |
| Git branch | **PASS** — `cursor/sb-71-followups` |
| Goal already met on base? | **NO** — gaps G-F14..G-Preflight still open (see Gaps) |
| Lane 1 overlap | **PASS** — allow-list has **0** PR #132 files |
| Business clarify | **PASS** — **0** open (`OC-1..OC-10` pre-locked; see Clarifications) |
| UI copy/design | **PASS** — zero user-visible changes (`OC-2` (a)) |

### Observed `main` (`3c524361`) ground truth (read-only)

| Claim | Confirmed on `3c524361` |
| --- | --- |
| `RecreatePanelWebViewAsync` | `MainWindow.xaml.cs` **1560–1638**: `_closed` checked only at entry **1562–1565**; `CreateAsync` **1610**; re-subscribe `BrowserProcessExited` **1611**; `EnsureCoreWebView2Async` **1612**; Wire **1619**; `_webViewReady = true` **1620**; `_panelNavigated = false` **1621**; Visibility **1622–1623**; branches **1625–1637** (`NavigatePanelAsync` **1632**). **No** `_closed` re-check after either await; **no** loading placeholder on recreate |
| Initial Ensure path (contrast) | `EnsureWebViewCoreAsync` **239–319**: `AfterEnsureCoreWebView2Async` seam **247–250**; `_closed` after Ensure **252–255**; placeholder **271**; `_closed` after placeholder **277–280**; `_webViewReady = true` **282** |
| Existing recreate test | `ShellPlanAIntegrationTests.shell_browser_process_exit_recreates_operator_panel` **761** |
| `ShellSeams` recreate seam | **Absent.** Only `AfterEnsureCoreWebView2Async` (**293**) and `AfterShowInitialLoadingPlaceholderAsync` (**299**) — used on initial path only |
| `NavigatePanelAsync` | **1920–1956**: `_closed` **1922**; `!_webViewReady` **1927**; `_offlineShown` **1932**; poller not Running **1937**; `!_runningPanelLoadFailing && _panelNavigated && IsActiveOnPanelOrigin()` **1942**; `if (_runningPanelLoadFailing)` **1947**; enter log **1954** |
| Load-failing setter | `SetRunningPanelLoadFailingForTests` **361** (setter only; **no** read-only observable) |
| r25 post-close nav test | `shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter` **1606–1704**; Close **1669–1671**; `MarkClosed()` **1687** (after Close + post-close preconditions); `NavigatePanelAsync` **1689**; `NAV_ASYNC_ENTER` **1695–1698**; OBS **1699–1702** (operator counter only) |
| N1 comment | `ShellPollerCloseRaceTests.cs` **1516–1518** — NAV_ASYNC_ENTER kill lives in the r25 test |
| Readers | `ReadMainWindowClosed` **1812–1816** (`field is not null && …`); `ReadPanelNavigated` **1818–1822** (same vacuity); `ReadPollerDisposed` **1824–1834** (same for `_disposed`) |
| `AwaitCompletedOrTimeoutAsync` | **1398–1425**: `ConfigureAwait(false)` at **1400**, **1406**, **1411**, **1417**, **1423** |
| Holding seam | `HoldingCountingHttpProbeSeam` **1965–2011**: counts `TryGetOperatorOk` **1993–2007**; `TryGetPanelOk` **2009–2010** pass-through uncounted |
| Probe product paths | `ProbePanelHttp` → `TryGetOperatorOk` **1027–1029**; recovery `ProbePanelRecoveryHttp` → `TryGetPanelOk` **1039–1041** |
| Mutant suite PreflightOnly | `shell-close-abort-mutant-suite.ps1` **504–507**: prints `PREFLIGHT_ONLY…` then `return` (**no** `exit 0`) |
| SelfTest today | `-SelfTest` ValidateSet **"" / MissingNeedle / BrokenBuild** (**8–9**); dispatch **455–462** |
| End-of-table decision | **803–861**: `$requiredKilled` **804–811**; allowed-equivalent `NavigatePanelFromProbe-_closed` **812–816**; required-killed fail **832–835**; unexpected-survived **845–855**; `exit 1` **856–858**; `exit 0` **860–861** |
| Race-checks paths | `.github/workflows/shell-blank-race-checks.yml` **3–24**: `pull_request` only; missing `ShellSeams.cs`, `FakeShellSeams.cs`, `WpfStaApplicationFixture.cs`, unit close-abort tests, etc. |
| Paths guard | `shell-blank-race-pr-paths-guard.ps1` **18–27** required list |
| Stability loop filters | `shell-close-abort-stability-loop.ps1` **28–33** (six integration filters + unit `ShellEnsureWebViewClosedAbortTests`) |
| FakeShellSeams seam reset | `RestoreProduction` / `ResetHarnessStatics` / `Install` null `AfterEnsureCoreWebView2Async` + `AfterShowInitialLoadingPlaceholderAsync` (**91–92**, **112–113**, **142–143**) |
| #84 / #82 | #84 closed (PR #119); #82 separate CI infra — **not in #85** |

---

## Clarifications

### Locked technical decisions (`OC-1..OC-10`) — verbatim

Recorded here as the locked answers for Issue #85 open choices (criteria §6). **Do not re-open** in Stage 3.

- **OC-1:** Keep `F14/DEV-29` inside `#85` (one PR, FULL gate).
- **OC-2:** `F14` uses option **(a)** — close-checks only (no loading placeholder change, zero visible UI change).
- **OC-3:** `F-a` and `F-b` are **dropped** (confirmed undefined across Issue #85, r9, QA r25, and all box briefs); record as dropped/unreferenced in `spec.md`.
- **OC-4:** `F16` widens `pull_request` paths only (do NOT add `push` to `main` trigger).
- **OC-5:** `N4` fixes all three readers (`ReadPanelNavigated`, `ReadMainWindowClosed`, `ReadPollerDisposed`) so missing reflection fields throw named precondition failures.
- **OC-6:** `N3` keeps the r21 allowed-equivalent ruling for `NavigatePanelFromProbe-_closed` (record in `specs/043-sb-71-followups/`).
- **OC-7:** `N5` removes `ConfigureAwait(false)` from `AwaitCompletedOrTimeoutAsync` (`:1400/:1406/:1411/:1417/:1423`).
- **OC-8:** Fix `-PreflightOnly` with explicit `exit 0` in `scripts/windows/shell-close-abort-mutant-suite.ps1` (do not touch `scratch-ci.yml`).
- **OC-9:** Run `F-r25-3` self-test in the **ubuntu static job** of `.github/workflows/shell-blank-race-checks.yml` by extracting the real end-of-table decision function (survivor -> exit 1, all required killed -> exit 0, allowed-equivalent -> exit 0).
- **OC-10:** `F14` test hook uses a **deterministic seam** awaited after the recreate awaits (like `AfterEnsureCoreWebView2Async`), not a timing-dependent process kill.

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: `OC-1..OC-10` are pre-locked in the Stage 2 brief and recorded verbatim above. Criteria **AC-1..AC-14**, RED intents **R-1..R-7**, mutant intents **MI-1..MI-6**, file fence, FULL gate, and zero UI copy are fully specified. **F-a / F-b** are explicitly dropped (**OC-3**). No new business/product ambiguity surfaced during specify (no pricing, Persian UI, operator policy, or API contract choice). No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced. Proceed to `/speckit.plan`.

### Dropped / out-of-scope (explicit)

| ID | Disposition |
| --- | --- |
| **F-a, F-b** | **Dropped / unreferenced** (**OC-3**). Undefined in Issue #85, r9, QA r25, and all box briefs. No AC, no tasks, no code. |
| **#84 (F-r25-4 / B-5)** | **Closed** separately by PR #119. Not in #85. |
| **#82 (runner loss)** | **Stays separate** (CI infra). Its green-rerun-same-SHA rule still applies to any future #85 PR. |

---

## Gaps addressed

| ID | Defect (criteria item) | Spec response |
| --- | --- | --- |
| **G-F14** | `RecreatePanelWebViewAsync` has no `_closed` re-check after CreateAsync / EnsureCoreWebView2Async | **AC-8**, **AC-9**, **OC-1**, **OC-2**(a), **OC-10** |
| **G-F16** | Race-checks `pull_request` paths omit Shell seams / related test files; no push-to-main | **AC-10**, **OC-4** |
| **G-N1 / F-r25-1** | NAV_ASYNC_ENTER assert moved by design; paperwork | **AC-12** (paperwork only) |
| **G-N2 / F-r25-5** | No `_runningPanelLoadFailing == false` precondition before post-close `NavigatePanelAsync` | **AC-1** |
| **G-N3** | r21 allowed-equivalent ruling must stay recorded | **AC-12**, **OC-6** |
| **G-N4** | Three reflection readers return false/vacuous when field missing | **AC-2**, **OC-5** |
| **G-N5** | `ConfigureAwait(false)` in STA await helper | **AC-11**, **OC-7** |
| **G-F-r25-2** | Holding seam counts only operator probes; `MarkClosed` after Close preconditions | **AC-3**, **AC-4**, **AC-5** |
| **G-F-r25-3** | No CI self-test of end-of-table survivor → exit 1 | **AC-6**, **OC-9** |
| **G-Preflight** | `-PreflightOnly` success leaves `$LASTEXITCODE` null | **AC-7**, **OC-8** |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Recreate closes mid-await without wiring (Priority: P1)

As Shell on Windows, when the operator closes the window while `RecreatePanelWebViewAsync` is awaiting environment create or EnsureCoreWebView2, recreate MUST stop after the await returns: no Wire, no `_webViewReady = true`, no `_panelNavigated` reset, no Visibility flip, no `BrowserProcessExited` re-subscribe after a mid-CreateAsync close, no HTTP probe, no `navigate-panel-async-enter`. When the window stays open, browser-process recovery still recreates and loads `/operator/`.

**Why this priority**: Only app-code FULL-gate item (**F14/DEV-29**, **OC-1**); blank/post-close recreate is the SB #71 residual product risk.

**Independent Test**: Deterministic seam gate (**OC-10**) + behavioural asserts (**AC-8**); existing `shell_browser_process_exit_recreates_operator_panel` (**AC-9**); F14 product mutants killed.

**Acceptance Scenarios**:

1. **Given** recreate held after `CreateAsync` on the new seam, **When** Close runs then the seam releases, **Then** no BrowserProcessExited re-subscribe / no further recreate side effects (**AC-8** / MI-1 kill).
2. **Given** recreate held after `EnsureCoreWebView2Async` on the new seam, **When** Close runs then the seam releases, **Then** Wire count unchanged, `WebViewReadyForTests == false`, zero post-close probes, no `navigate-panel-async-enter` (**AC-8** / MI-2 kill).
3. **Given** window stays open, **When** browser process exits, **Then** recreate still loads `/operator/` (**AC-9**).

---

### User Story 2 — Post-close NavigatePanelAsync race hardening (Priority: P2)

As the close-abort suite, the r25 held-probe test MUST precondition `_runningPanelLoadFailing == false` via a new read-only observable, count operator **and** panel probes starting at `Close()`, and keep the NAV_ASYNC_ENTER kill + OBS assert green on clean and under `NavigatePanelAsync-_closed`.

**Why this priority**: Closes N2 / F-r25-2 / F-r25-5 vacuity holes without product behaviour change beyond observables/seam counting.

**Independent Test**: Update `shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter`; mutant row still KILLED.

**Acceptance Scenarios**:

1. **Given** held first probe + Close, **When** immediately before post-close `NavigatePanelAsync`, **Then** load-failing precondition id `CLOSE_ABORT_PRECONDITION_NAV_ASYNC_NOT_LOAD_FAILING` passes on clean (**AC-1**).
2. **Given** Close, **When** a panel or operator probe enters before the old MarkClosed point, **Then** the post-close counter rises (**AC-3**, **AC-4**).
3. **Given** clean build + 20× loop, **When** counting starts at Close including panel probes, **Then** no false red (**AC-5**).

---

### User Story 3 — Reflection readers fail loud (Priority: P2)

As the close-abort tests, if `_panelNavigated`, `_closed`, or poller `_disposed` cannot be found by reflection, the three readers MUST fail with named precondition ids instead of returning false / vacuous pass (**OC-5**).

**Independent Test**: Test-only call against a type without the field observes the named failure; with fields present, existing preconditions behave as before (**AC-2**).

**Acceptance Scenarios**:

1. **Given** missing `_panelNavigated` field, **When** `ReadPanelNavigated` runs, **Then** named precondition failure (not `false`).
2. **Given** missing `_closed` / `_disposed`, **When** sibling readers run, **Then** same loud failure pattern.

---

### User Story 4 — Mutant-suite decision self-test + PreflightOnly exit (Priority: P2)

As CI on ubuntu static race-checks, the suite’s **real** end-of-table decision MUST be extractable and self-tested: required SURVIVED → exit 1; all required KILLED → exit 0; allowed-equivalent `NavigatePanelFromProbe-_closed` SURVIVED alone → exit 0 (**OC-9**, **OC-6**). Separately, `-PreflightOnly` success MUST leave `$LASTEXITCODE = 0` via explicit `exit 0` (**OC-8**).

**Independent Test**: Ubuntu static job self-test cases; local/pwsh PreflightOnly `$LASTEXITCODE` check.

**Acceptance Scenarios**:

1. **Given** table with required row SURVIVED, **When** decision runs, **Then** exit 1 + `check=required-killed` or `unexpected-survived` (**AC-6**).
2. **Given** all required KILLED, **When** decision runs, **Then** exit 0.
3. **Given** only allowed-equivalent SURVIVED, **When** decision runs, **Then** exit 0.
4. **Given** good tree PreflightOnly, **When** script returns, **Then** `$LASTEXITCODE = 0` and `NEEDLE PREFLIGHT PASS count=27` (**AC-7**).

---

### User Story 5 — Race-checks path widen (Priority: P3)

As CI, a PR that changes only `src/GameClub.Shell/Shell/ShellSeams.cs` (or other previously omitted Shell/test paths) MUST trigger `shell-blank-race-checks`. Guard requires the widened globs. No `push` to `main` trigger (**OC-4**).

**Independent Test**: Guard fails if widened globs removed; path list includes `src/GameClub.Shell/**` and `tests/GameClub.Shell*/**` (**AC-10**).

**Acceptance Scenarios**:

1. **Given** PR touching only `ShellSeams.cs`, **When** paths filter evaluated, **Then** workflow triggers.
2. **Given** guard required list without widened globs, **When** guard runs, **Then** exit 1.

---

### User Story 6 — Paperwork + N5 STA helper (Priority: P3)

As maintainers, record N1/F-r25-1 moved assert and N3/r21 allowed-equivalent ruling in this feature’s follow-ups log (**AC-12**, **OC-6**). Remove `ConfigureAwait(false)` from `AwaitCompletedOrTimeoutAsync` so callers stay on the STA dispatcher (**AC-11**, **OC-7**).

**Independent Test**: Existing tests that use the helper still pass on Windows CI; follow-ups.md present.

**Acceptance Scenarios**:

1. **Given** helper without ConfigureAwait(false), **When** existing close-abort tests run, **Then** Windows CI green (**AC-11**).
2. **Given** follow-ups.md, **When** reviewed, **Then** N1 move + r21 ruling recorded; `CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER` still once in preflight (**AC-12**).

---

### Edge Cases

- Close during CreateAsync **before** BrowserProcessExited re-subscribe vs during EnsureCoreWebView2Async **after** re-subscribe — both must abort further side effects (**AC-8**).
- Allowed-equivalent survivor alone must **not** fail F-r25-3 self-test (**OC-6** / **AC-6** third case).
- Inverted `_closed` re-check (`if (!_closed) return;`) must fail open-window recreate regression (**MI-5** / **AC-9**).
- Read-only load-failing observable returning a constant must be caught by a test-side check (**MI-6**).
- Counting panel probes from Close must not invent post-close entries on clean (**AC-5**).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `RecreatePanelWebViewAsync` MUST re-check `_closed` after `CoreWebView2Environment.CreateAsync` returns and **before** re-subscribing `BrowserProcessExited` (**AC-8**, **OC-2**(a)).
- **FR-002**: `RecreatePanelWebViewAsync` MUST re-check `_closed` after `EnsureCoreWebView2Async` returns and **before** Wire / ready / navigate side effects (**AC-8**).
- **FR-003**: F14 MUST NOT add or change the loading placeholder on recreate (**OC-2**(a) — zero visible UI).
- **FR-004**: A deterministic `ShellSeams` async gate MUST be awaited after each recreate await (pattern of `AfterEnsureCoreWebView2Async`), reset by `FakeShellSeams`, and used by the F14 behavioural test (**OC-10**).
- **FR-005**: New internal read-only observable for `_runningPanelLoadFailing` MUST exist; product code MUST NOT read it; the r25 test MUST assert `false` with id `CLOSE_ABORT_PRECONDITION_NAV_ASYNC_NOT_LOAD_FAILING` before post-close `NavigatePanelAsync` (**AC-1**).
- **FR-006**: `HoldingCountingHttpProbeSeam` MUST count `TryGetPanelOk` post-close entries and MUST start counting at `window.Close()` (mark closed immediately after Close) (**AC-3**, **AC-4**).
- **FR-007**: `ReadPanelNavigated`, `ReadMainWindowClosed`, and `ReadPollerDisposed` MUST throw named precondition failures when the reflected field is missing (**AC-2**, **OC-5**).
- **FR-008**: `AwaitCompletedOrTimeoutAsync` (both overloads + `TryAwaitSignalAsync`) MUST NOT use `ConfigureAwait(false)` at the five cited sites (**AC-11**, **OC-7**).
- **FR-009**: Mutant suite MUST expose the real end-of-table decision as a callable function; ubuntu static job MUST run three self-test cases (survivor→1, all-killed→0, allowed-equivalent→0) (**AC-6**, **OC-9**).
- **FR-010**: `-PreflightOnly` success path MUST `exit 0` after the PREFLIGHT_ONLY message; do not edit `scratch-ci.yml` (**AC-7**, **OC-8**).
- **FR-011**: `shell-blank-race-checks.yml` `pull_request.paths` MUST widen to cover `src/GameClub.Shell/**` and `tests/GameClub.Shell*/**` (or equivalent explicit entries covering the F16 omitted files); guard MUST require the widened entries; **no** `push`/`main` trigger (**AC-10**, **OC-4**).
- **FR-012**: Spec follow-ups/red-green log MUST record N1 moved NAV_ASYNC_ENTER assert and N3/r21 allowed-equivalent ruling; F-a/F-b dropped (**AC-12**, **OC-3**, **OC-6**).
- **FR-013**: PR/Stage-3 diff MUST touch only allow-listed files; zero Lane 1 / installer / Kiosk / `ci.yml` (**AC-14**).
- **FR-014**: Full Shell unit + Windows integration suites MUST stay green; required mutant rows KILLED; 27 needles once; 20× 20/20; `-warnaserror` clean (**AC-13**).

### Key Entities

- **Close-abort kill table row**: Mutant id + Result (`KILLED` / `SURVIVED` / …); required vs allowed-equivalent.
- **HoldingCountingHttpProbeSeam**: Test-owned HttpProbe with post-close operator+panel counters.
- **Recreate close seam**: Test-owned `Func<Task>?` on `ShellSeams`, held while Close runs on STA.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: F14 close-during-recreate behavioural test passes on Windows CI; MI-1/MI-2/(MI-3)/MI-5 product mutants KILLED (**AC-8**, **AC-9**).
- **SC-002**: r25 test preconditions + OBS pass; `NavigatePanelAsync-_closed` remains KILLED on NAV_ASYNC_ENTER (**AC-1**, **AC-3–AC-5**).
- **SC-003**: N4 missing-field demonstration fails loud; present-field paths unchanged (**AC-2**).
- **SC-004**: F-r25-3 ubuntu self-test: survivor exit 1; all-killed exit 0; allowed-equivalent exit 0 (**AC-6**).
- **SC-005**: `-PreflightOnly` success → `$LASTEXITCODE = 0`; bad needles → 1 (**AC-7**).
- **SC-006**: Widened paths + guard pass; no push-to-main (**AC-10**).
- **SC-007**: Race-checks + shell Windows CI green; 27 needles; 20× 20/20; fence clean (**AC-13**, **AC-14**).

## Assumptions

- Base remains `3c524361`; Stage 3 rebases only if `main` moves and the brief updates.
- FULL gate Windows runners remain available for Shell WPF/WebView2.
- Review locks the proposed F14 mutant table in `mutants.md` before Stage 3 implement.
- Scratch CI (if used in Stage 3 for RED demos) follows scratch-workflow discipline; branches deleted after capture.
- Issue #82 green-rerun-same-SHA rule applies to the future #85 PR but needs no code in this topic.
