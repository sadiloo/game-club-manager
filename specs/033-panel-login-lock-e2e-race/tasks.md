# Tasks: PanelLoginLockUiE2eTests late `page.Request` attachment race

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/panel-login-lock-e2e-race`  
**Status**: Stage 3 implement complete (ADJ-1..ADJ-4). Local proof in bot `stage3-verification.md`. **NO PR** this push (parent opens PR).  
**Rule**: Test-only TDD — scratch **RED** delay first (`t1566`), then GREEN arm-before-trigger fix. Fence: `tests/GameClub.Server.Tests/**` + `specs/033-panel-login-lock-e2e-race/**` only. **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**. Expected Stage 3 diff: `PanelLoginLockUiE2eTests.cs` only. No committed Delay as fix; no timeout bumps; no Skip; no retries; no weakened/removed GET+client-ips assert; no manufactured `#pllRefreshBtn` GET. Cover **AC-1..AC-8** and **M-01..M-05b**. Gate: **`t1566` TEST-ONLY fast gate** + scratch RED→GREEN + exact-SHA 5/5 CI (CI pending parent PR).

---

## Phase 0 — Gate (before any test edit)

- [x] T000 Confirm explicit `APPROVED: implement specs/033-panel-login-lock-e2e-race` (or parent GO) before writing test code
- [x] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / `installer/**` / `scripts/**` / `.github/**` edits from Stage 1
- [x] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `1c781533bb9b0450d51644da15ea644ce4ff8e81683c031992deeb4c7b99dbc5` unchanged
- [x] T003 [P] Confirm base SHA `17b8871e8ca93a9184fab010a9020a4799b4c41d` ancestry; reconfirm AC-4 audit (exactly 1 LATE at `:154`; all other Request/Response/WaitFor* sites OK); confirm **0** planned overlap with Lane 1 PR #123

---

## Phase 1 — RED scratch demo (`t1566`)

**Purpose**: Prove the late-listener race deterministically. Injection is **scratch-only / not committed**.

- [x] T1.1 [P] [US1] On unfixed `PanelLoginLockUiE2eTests.cs`, insert scratch `await Task.Delay(3000)` between `LoginAsAsync` return (`:153`) and the old `page.Request +=` attachment (`:154`)
- [x] T1.2 [US1] Run `e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again` **3×** → expect RED at Assert.Contains GET+client-ips (`:199`); capture failure message
- [x] T1.3 [P] Capture RED evidence (commands, run counts, failure message) for parent / bot store; do **not** commit the delay

**Checkpoint**: Deterministic RED 3/3 on pre-fix fact. No GREEN yet. No committed delay.

---

## Phase 2 — GREEN arm-before-trigger (AC-1..AC-3)

**Allow-list**: `PanelLoginLockUiE2eTests.cs` only.

- [x] T2.1 [US1] Arm panel-login-lock collector (or `WaitForRequestAsync` / `RunAndWaitForRequestAsync` for GET client-ips) **before** Goto and **before** `#loginBtn` click — inline split via `NewPanelPageAsync`, or optional `LoginAsAsync` hook invoked before Goto (**AC-1**)
- [x] T2.2 [US2] Keep every existing assertion with equal or stronger semantics, including final Assert.Contains requiring method **GET** and URL **client-ips** (**AC-2** / **ADJ-1**)
- [x] T2.3 [P] [US2] Ensure unlock listener (`:173`) remains attached before unlock click; owner/operator early attach and ip-settings `LoginAsAsync` callers keep identical behaviour when no listener needed (**AC-3** / **ADJ-3**: `LoginAsAsync` byte-identical)
- [x] T2.4 [US1] Re-run under same scratch delay placed after login returns (before remaining steps) → GREEN 3/3; remove delay (still not committed) (**AC-5** / **RED→GREEN** / **ADJ-2**)
- [x] T2.5 [P] [US1] If after correct arming the panel never issues GET client-ips → **STOP**, escalate to full gate / بن; do **not** patch `src/**` in this lane — GET observed under fix; no escalate

**Checkpoint**: Fact green under scratch delay; asserts strong; other facts unchanged; `0 src/**`.

---

## Phase 3 — Sibling audit apply (AC-4) + forbidden tactics (AC-6)

- [x] T3.1 [US2] Re-walk `rg 'page\.(Request|Response)\s*\+=' tests/GameClub.Server.Tests/**` and WaitForRequest/Response sites vs plan audit table; confirm still **exactly 1 LATE** (fixed) and all others OK
- [x] T3.2 [P] [US2] Do not edit `S51_16_UsersUnlockPanelE2eTests.cs`, `OperatorPanelE2eTests.cs`, `S51_13_14_PaymentAndSettingsE2eTests.cs`, `S51_17_KioskPasswordsPanelE2eTests.cs`, or S51_05 WaitFor* sites
- [x] T3.3 [P] Confirm no committed Delay/sleep as race fix; no timeout bumps; no Skip/Trait exclusion; no retries; no weakened/removed asserts; no `#pllRefreshBtn` manufactured GET (**AC-6**)

**Checkpoint**: AC-4 table honored; AC-6 clean; expected diff `PanelLoginLockUiE2eTests.cs` + specs only.

---

## Phase 4 — Local stability + mutants + CI (AC-7, AC-8, M-01..M-05)

- [x] T4.1 [US3] Run fixed fact **≥20×** consecutive green locally if Playwright runnable; else document reliance on CI (**AC-7** / **ADJ-4**) — **20/20** local
- [x] T4.2 [US3] Run full `PanelLoginLockUiE2eTests` class green (**ADJ-4**); full `GameClub.Server.Tests` suite deferred to exact-SHA PR CI (**AC-7** / **AC-8**)
- [x] V1 M-01: move listener back after login + scratch delay → RED at GET client-ips Assert.Contains 3/3 → restore → green
- [x] V2 M-02: drop method filter on GET client-ips assert (any method) → detect as AC-2 weaken via diff check (GET kept) → restore N/A
- [x] V3 M-03: remove/negate final Assert.Contains → detect via diff check (assert present) → restore N/A
- [x] V4 M-04: wrong collector substring so client-ips not recorded → RED 1/1 → restore → green
- [x] V5 M-05 / M-05b: **N/A** — inline split chosen (no LoginAsAsync hook; no WaitForRequestAsync shape)
- [x] C1 Diff fence: only `tests/GameClub.Server.Tests/**` + `specs/033-*/**`; **0** `src/**` / `installer/**` / `scripts/**` / `.github/**`; **0** Lane 1 overlap
- [x] C2 Grep: no committed Delay race workaround; no Skip; no weakened GET+client-ips; no `#pllRefreshBtn` manufacture; no committed scratch delay; `Task.Delay` count == 2
- [ ] C3 `pull_request` CI: **5/5 green** on exact Stage 3 SHA; ubuntu net10 job log/TRX shows this test executed and passed (**AC-8**) — pending parent opens PR
- [x] C4 [P] Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: Mutants killed; fence clean; local proof complete; 5/5 CI pending parent PR.

---

## Phase 5 — Polish

- [x] T5.1 [P] Reconfirm classification remains **TEST-ONLY (`t1566`)** — or document escalate if product GET missing
- [x] T5.2 [P] Record scratch RED→GREEN + mutant + CI evidence as parent requires (bot store `stage3-verification.md`)
- [x] T5.3 No implement PR from Stage 3 coding agent; parent opens PR after verifying pushed SHA

---

## Dependencies & execution order

- Phase 0 blocks all test work.
- Phase 1 RED (scratch) before Phase 2 GREEN.
- Phase 3 audit after GREEN (confirm no missed LATE / no sibling edits).
- Phase 4 after GREEN; C3 needs full PR CI; V1–V5 scratch then restore.
- **M-01..M-05b** are mandatory kills/detections for the chosen shape.

## Implementation strategy

1. Gate → scratch 3 s delay RED on late attach (`t1566` evidence).
2. GREEN: arm collector before Goto/login; keep AC-2 asserts; preserve AC-3 callers.
3. Confirm sibling audit; no forbidden tactics; single-file expected diff.
4. ≥20 local or CI + suite + mutants + 5/5 CI with ubuntu net10 execution proof + fence.
5. Never commit delay; never touch src/installer/scripts/.github/Lane 1; never weaken GET+client-ips; escalate if GET absent.

## Notes

- Prefer inline `NewPanelPageAsync` → attach → login for the flaky fact if that is the smallest AC-1 fix; optional `LoginAsAsync` hook is fine if default-null preserves AC-3.
- Linux CI proves Playwright E2E on net10; do not claim Windows-only paths for this test.
- Product `app.js` lines (`:1017`, `:5141`, `:5473`, `:5533`) are read-only evidence under TEST-ONLY.
