# Tasks: Kiosk heartbeat slow-apply residual proof gap (Issue #79 / R-1 + R-2)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/kiosk-heartbeat-slow-apply-flake`  
**Status**: Stage 1 — tasks authored; **STOP before implement.**  
**Rule**: Test-only TDD — scratch **RED** demos first (`t1566`), then GREEN test/fake fix. Fence: `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` (+ additive-only `Fakes/FakeKioskHubTransport.cs` if needed) + `specs/034-kiosk-heartbeat-slow-apply-flake/**` only. **`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 tests/GameClub.Server.Tests/**`**, **`0 specs/033-*/**`** (Lane 2 / PR #124). No Sleep/Delay polling as fix; no timeout bumps; no Skip; no retries; no Trait quarantine; do not lower ≥3; no weakened/removed asserts; no wall-clock cadence. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-7** and **M-01..M-06**. Gate: **`t1566` TEST-ONLY fast gate** + scratch RED→GREEN + exact-SHA 5/5 CI + ≥50× Windows net10.0 target.

---

## Phase 0 — Gate (before any test/fake edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/034-kiosk-heartbeat-slow-apply-flake` (or parent GO) before writing test/fake code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / Server / `033-*` / installer / scripts / `.github/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `774862ce333b92aea7bf705dea5050094ae07209a06a4c0451d0395fbec4e730` unchanged
- [ ] T003 [P] Confirm base SHA `e59d6734fbfb3c26169c5737c9b01a190e46a756` ancestry; reconfirm target fact `:262-341` still shows R-1 (no `InternetApplied` request assert) + R-2 (`HeartbeatCallCount` × handler `beat`); confirm **0** planned overlap with Lane 2

---

## Phase 1 — RED scratch demos (`t1566`)

**Purpose**: Prove historical wall-clock failure (**RED-A**) and R-1 proof gap (**RED-B** / **M-02**). Injections are **scratch-only / not committed**.

- [ ] T1.1 [P] [US3] **RED-A**: On scratch tree at `d9467322^` (or restored `WaitUntilAsync` wall-clock target fact), inject heartbeat-path stall for beats ≥2; run target fact → expect `"condition not met before deadline"`
- [ ] T1.2 [P] [US3] Show current event-driven base / later fixed test passes under the **same** stall; revert injection
- [ ] T1.3 [US1] **RED-B**: On unfixed main test, apply scratch **M-02** (`InternetApplied` always null at `KioskRuntime.cs:482`) → target fact stays **GREEN** (gap proved)
- [ ] T1.4 [P] Capture RED-A / RED-B evidence for parent / bot store as required; do **not** commit injections or mutants

**Checkpoint**: Deterministic RED-A on wall-clock shape; RED-B proves today’s test survives M-02. No GREEN yet. No committed injection.

---

## Phase 2 — GREEN target fact (AC-1..AC-5 / R-1 / R-2)

**Allow-list**: `KioskRuntimeInternetApplyTests.cs` (target fact); optionally additive `FakeKioskHubTransport.cs`.

- [ ] T2.1 [US1] Switch target fact to `HeartbeatRequestHandler` (or additive request log) and record each `request.InternetApplied` (**FR-001** / **AC-2** / **AC-3**)
- [ ] T2.2 [US2] Drive ≥3 / `enoughBeats` from **one** consistent source (handler-completed or request-captured) — stop mixing `HeartbeatCallCount` with a separate handler counter (**AC-5** / **R-2**)
- [ ] T2.3 [US3] Preserve AC-1: beat 1 delivers command (E, v1); apply enters + stays blocked; ≥3 further gate-released handler-completed beats; `LastSuccessfulHeartbeatAckUtc` not null; `TestHeartbeatInterval` stays 60 s + `ControlledDelayGate`
- [ ] T2.4 [US1] While blocked: assert every captured request has `InternetApplied == null`; `LastInternetReportForTests` null (**AC-2**)
- [ ] T2.5 [US1] After `applyBlock` release + `reportReady` drain hook: keep internal `LastInternetReportForTests` E/1/false/null asserts (**AC-4** / **R-3**)
- [ ] T2.6 [US1] Release ≥1 further gate beat; assert ≥1 captured request carries `InternetApplied` with Epoch==E, Version==1, On==false, Error==null (**AC-3** / closes **R-1**)
- [ ] T2.7 [US1] Re-run under **M-02** scratch → fixed test **RED**; restore product (**RED-B GREEN proof**)
- [ ] T2.8 [P] If any product behaviour contradicts criteria §3 (heartbeats do not continue / cannot piggyback) → **STOP**, escalate to بن for full product gate (do not claim `t1566` close)

**Checkpoint**: R-1 + R-2 closed in the target fact; event-driven waits preserved; `0 src/**` unless escalate.

---

## Phase 3 — Fake additivity + sibling isolation (AC-6) + forbidden tactics

- [ ] T3.1 [P] [US4] If `FakeKioskHubTransport` was edited: confirm additions are opt-in / unused-by-default; **zero** behaviour change for existing callers (`HeartbeatCallCount` semantics preserved)
- [ ] T3.2 [P] [US4] Confirm other **8** facts in `KioskRuntimeInternetApplyTests.cs` are **unchanged** and green (**AC-6**)
- [ ] T3.3 [P] Do not touch other Kiosk.Core test files (out-of-fence WaitUntilAsync siblings are follow-up only)
- [ ] T3.4 [P] Confirm no Sleep/Delay polling as race fix; no timeout/CTS bumps; no Skip; no retries; no Trait quarantine; ≥3 not lowered; no weakened/removed asserts (**criteria §7–§8**)

**Checkpoint**: AC-6 + forbidden-tactics clean; Lane 2 overlap still 0.

---

## Phase 4 — Mutants + local stability + CI (AC-7, M-01..M-06)

- [ ] V1 **M-01**: await apply/worker inside `OfferInternetCommand` / heartbeat path → AC-1 red → revert → green (scratch)
- [ ] V2 **M-02**: force `InternetApplied = null` at request build `:482` → AC-3 red → revert → green (scratch)
- [ ] V3 **M-03**: premature placeholder report while apply in flight → AC-2 red → revert → green (scratch)
- [ ] V4 **M-04**: early return in `PublishInternetReport` → AC-3/AC-4 red → revert → green (scratch)
- [ ] V5 **M-05**: mutate success-path Epoch/Version/On/Error → AC-3/AC-4 red → revert → green (scratch)
- [ ] V6 **M-06**: skip `OfferInternetCommand` for beat 1’s Internet ack → applyEntered/AC-1 red → revert → green (scratch)
- [ ] T4.1 [US4] Run target fact **≥50×** green on Windows **net10.0** (scratch CI allowed before GO) (**AC-7**)
- [ ] T4.2 [US4] Run full `GameClub.Kiosk.Core.Tests` (then `scripts/agent/test.sh all` once at end) green on Linux net10.0
- [ ] T4.3 [P] [US4] Windows CI path: net48 coverage via PR CI (local Linux cannot execute net48 runtime) (**AC-7**)
- [ ] C1 Diff fence: only allow-listed test/fake + `specs/034-*/**`; **0** `src/**` / installer / scripts / `.github/**` / Server / `033-*` / other Core test files
- [ ] C2 Grep: no Sleep/Delay race workaround; no Skip; no weakened asserts; no committed injection/mutant
- [ ] C3 `pull_request` CI: **5/5 green** on exact Stage 3 SHA (**AC-7**)
- [ ] C4 [P] Trailing LF / `CRLF=0` on touched text files

**Checkpoint**: Mutants killed; fence clean; 5/5 CI; ≥50×; `t1566` evidence complete.

---

## Phase 5 — Polish / close

- [ ] T5.1 [P] Reconfirm classification remains **TEST-ONLY (`t1566`)** — or document PRODUCT escalate if Stage 3 found a real product defect
- [ ] T5.2 [P] Record scratch RED→GREEN + mutant + CI + 50× evidence as parent requires (bot store / PR body in implement stage)
- [ ] T5.3 Issue #79 comment by develop/بن (not reviewer): original wall-clock race fixed in PR #120; residual R-1/R-2 proof gap fixed here
- [ ] T5.4 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all test/fake work.
- Phase 1 RED (scratch) before Phase 2 GREEN.
- Phase 3 sibling/fake audit after GREEN.
- Phase 4 after GREEN; C3 needs full PR CI; V1–V6 scratch then restore.
- **M-01..M-06** are mandatory behavioural kills (empirical).
- T5.3 is human/develop after merge evidence — not Stage 1.

## Implementation strategy

1. Gate → RED-A + RED-B (M-02) scratch demos (`t1566` evidence).
2. GREEN: request observation + single counter source; keep drain hook + field asserts + ≥3 event-driven beats.
3. Confirm siblings / additive fake; no forbidden tactics.
4. Mutants M-01..M-06 + ≥50× + suite + 5/5 CI + fence.
5. Never commit injection/mutants; never touch Lane 2 / `src/**` under TEST-ONLY; escalate if product defect appears.

## Notes

- Prefer `HeartbeatRequestHandler` observation already used by `KioskRuntimeInternetVerdictTests` — smallest R-1 fix without new fake API.
- Linux proves net10; Windows CI / scratch proves net48 + Windows 50× — do not claim net48 local runtime on Linux.
- Product lines (`KioskRuntime.cs:482`, `:485`, `:590+`, `:807-815`, `:838+`) are mutant targets only under TEST-ONLY scratch.
