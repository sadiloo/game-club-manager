# SB #71 follow-ups — paperwork & dispositions (Issue #85)

**Feature**: `specs/043-sb-71-followups`  
**Base**: `3c52436136203f9127cdee5d2ecbdd189579d2e8`  
**Locked OCs**: see `spec.md` § Clarifications (`OC-1..OC-10`)

---

## N1 / F-r25-1 — NAV_ASYNC_ENTER assert location (paperwork only)

**Ruling**: The r24 pair / post-close API test intentionally no longer owns the `CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER` kill. Comment at `ShellPollerCloseRaceTests.cs` **1516–1518** records that the kill lives in `shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter` (r25), because with `pending==0` deeper `NavigatePanelAsync` guards can mask the `_closed` enter path.

**Invariant**: `CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER` still appears **exactly once** in test sources (preflight `matchCount=1` among the 27 needles). No code change for N1/F-r25-1.

---

## N3 — r21 allowed-equivalent for `NavigatePanelFromProbe-_closed` (**OC-6**)

**Ruling (keep)**: `NavigatePanelFromProbe-_closed` remains an **allowed-equivalent** survivor under r21. It is masked by the Running VisualState gate; the required pair `NavigatePanelFromProbe+RunningGate-_closed` must stay **KILLED**.

Recorded in suite at `shell-close-abort-mutant-suite.ps1` **812–816**:

```text
NavigatePanelFromProbe-_closed = ALLOWED_EQUIVALENT reason=r21-FromProbe
  deeper-guard=RunningVisualStateGate
  pair=NavigatePanelFromProbe+RunningGate-_closed must be KILLED
```

**F-r25-3**: self-test case with this row SURVIVED alone and all required rows KILLED must **exit 0** so the self-test does not contradict r21.

No promotion of the single FromProbe row unless بن re-opens OC-6.

---

## F-a / F-b — dropped (**OC-3**)

**Disposition**: **Dropped / unreferenced.** Confirmed undefined across Issue #85, review r9, QA r25, and all box briefs (`briefs/shell-blank/r25.md` only mentions the labels without definitions).

No acceptance criteria, no tasks, no code, no mutants.

---

## #84 (F-r25-4 / B-5) — closed, separate

Installer / Guard delete-pending on kiosk reinstall. **Closed** via PR #119. Not part of Issue #85. Do not reopen here.

---

## #82 — runner loss, separate

CI infra / `pc internet firewall integration` runner-loss observation. **Stays separate.** Cross-branch rule (green rerun of the same SHA before merge) still applies to any future #85 PR; #85 changes nothing in the firewall suite.

---

## F14 UI note

**OC-2 (a)**: close-checks only — **zero** visible UI copy/layout/styling change. Loading placeholder on recreate is **not** in scope. `@Ui/Ux` not needed.
