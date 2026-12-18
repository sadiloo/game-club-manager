# ASSUMPTIONS — 006 r7

1. **Identity record format**: OS `Process.StartTime.ToFileTimeUtc()` as a decimal `long` string in the start-record file (no DST ambiguity). Scripts use `(Get-Process -Id $PID).StartTime.ToFileTimeUtc()` / `$c.StartTime.ToFileTimeUtc()` / `$child.StartTime.ToFileTimeUtc()` via `PsParentStartExpr` / `PsPassThruStartExpr` / `PsChildStartExpr`.
2. **Unknown identity**: missing file, empty file, or unparseable text ⇒ `ReadRecordedStart` returns null ⇒ `IsSameProcess` is **false** (GREEN). Never kill; never report as still running.
3. **Wiring**: `WindowsProcessIdentity` (`ReadRecordedStart`, `TryGetOsStart`, `IsSameProcess`) owns the decision. Cleanup helpers take start-record paths as **required** parameters (null throws). No PID-only fallback.
4. **RED stub**: moved r6 logic (3 s FILETIME tolerance without `Math.Abs`; missing record = PID-only true). Declared in RED commit message.
5. **Deliberate wrong records**: derived from real OS start ± fixed FILETIME offset (e.g. +10_000_000 = 1 s; −5 h for T017), never from a wall clock.
6. **SOURCE asserts**: observed while processes are still alive (parallel waiter) so OS start remains readable; M10d fabricates record `0` to kill them.
7. **Residual TOCTOU** between identity check and `taskkill` is documented (FU / ASSUMPTIONS), not solved.
8. **Rule 2b**: not applicable (test harness / identity helper only; no server/service product code).
