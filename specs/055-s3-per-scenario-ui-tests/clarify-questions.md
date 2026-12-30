# /speckit.clarify — 055-s3-per-scenario-ui-tests (**RESOLVED**)

**Feature dir**: `specs/055-s3-per-scenario-ui-tests`  
**Spec**: `spec.md` § Clarifications — **answers locked** (Q1=A and Q2=A = بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`).  
**Round**: clarify complete. This file remains the question roster; do **not** edit options to “pick” winners here. Answers are recorded verbatim in `spec.md`.

**0 open clarify questions.** Stage 1 continues through `plan` → `tasks` → `analyze`. **STOP before implement.**

Live inspection of `main` @ `21dc1fe9b23ace90b8f89ce6ca2ca2e3c0aae22a` (`wwwroot/operator/index.html`, `app.js`, `cp-layer.js`, `OperatorControllers.cs`) raised **no** new business/product/Persian-copy ambiguity beyond locked Q1/Q2. Technical live-UI nuances are recorded in `spec.md` and `plan.md` as Stage 3 driving instructions, not as open product questions. None of those nuances requires a `src/**` fix for this test-only lane.

---

## BUSINESS

### Q1. Handling of `S3-03` and `S3-10` already in `OperatorPanelE2eTests.cs`

**Tag**: BUSINESS

**Answer (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`):**

**Q1 = A (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`):** Place all 15 scenarios (`S3-01..S3-15`, including `S3-13` options A + B + future-end rejection, and `S3-14` both Operator read-only/hidden-void and Manager void/empty-reason rejection) together in new `tests/GameClub.Server.Tests/S3OperatorPanelBrowserE2eTests.cs`; leave `OperatorPanelE2eTests.cs` untouched.

**Options** (historical, Stage 0)

- **A)** Include all 15 scenarios (`S3-01..S3-15`) self-contained in one cohesive class, leave `OperatorPanelE2eTests.cs` untouched ← **LOCKED**
- **B)** Add only the 13 missing/partial scenarios and cross-reference `OperatorPanelE2eTests` for `S3-03` / `S3-10`

### Q2. `Pr5OperatorPanelUiFlowTests` in `Pr5ReviewRound1BlockingTests.cs`

**Tag**: BUSINESS

**Answer (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`):**

**Q2 = A (بن, 2026-12-23 10:08 Tehran, `ask-wz66tq`):** Leave `Pr5OperatorPanelUiFlowTests` untouched for minimal diff.

**Options** (historical, Stage 0)

- **A)** Leave untouched (minimal diff, zero churn) ← **LOCKED**
- **B)** Remove the string-presence test once `S3OperatorPanelBrowserE2eTests` is green

---

## TECHNICAL

No open technical clarify questions. Live driving notes (SS-14 picker always shown for console Free tiles; ASCII tile/`#billDetail` amounts; `#surchargeBtn` posts with no modal; `#billDetail` does not paint `stopReason`; test-host `OperatorSessionLifetime=3650.00:00:00`) are specified in `spec.md` § Live UI / backend nuances.

---

## PERSIAN UI COPY

No new Persian copy is introduced. Tests assert existing live strings already on `main` (`صورتحساب تا چک‌پوینت`, `Bill to end time`, `باطل شد.`, `دلیل باطل را وارد کنید.`, `لغو صورتحساب`, `تأیید`, `بدون بازی خاص`). Zero invented Persian.

---

## Stop condition

**0 open clarify questions.** Stage 1 `plan` / `tasks` / `analyze` follow. **STOP before implement.**
