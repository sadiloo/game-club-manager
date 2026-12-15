# Clarify questions — S51-K1 (`specs/002-s51-k1-guard-drift`)

Coordinator / owner: pick **one option per question**. Do not combine unless the option explicitly allows it. Answers are copied verbatim into `spec.md` § Clarifications.

---

## 1. R6 length budget — documented max `ExtraAllowPrograms` and path template

What worst case must AC-6 (`drift_off_pass_encoded_command_stays_under_windows_limit_at_max_extra_programs`) prove against?

- **A)** **CI-shaped worst case:** max count = however many paths `CHECKPOINT_INTERNET_EXTRA_ALLOW` supplies on windows-2022 (dynamic runner EXEs/siblings), longest real path wins.  
  *Trade-off:* Matches CI prod-like harness; count not fixed in spec; measurement re-run when CI env changes.

- **B)** **Fixed synthetic worst case:** max count **10**, each path exactly  
  `C:\Program Files\Example Vendor {n}\App{n}.exe` (same template as PR51 reference tests).  
  *Trade-off:* Stable, reproducible AC-6 on Linux; cafe PCs with more than 10 extras or longer paths are out of the named test (still must not break at runtime).

- **C)** **Installer/config cap:** max count and path length taken from a new documented product limit (e.g. cap on `--extraAllowPrograms` entries and max path chars in `internet-guard` config).  
  *Trade-off:* Binds R6 to a product rule you must state in `docs/specs/S51-k1-pc-internet-guard-drift.md`; requires agreeing the cap before plan.

---

## 2. Noop drift pass — how heavy may “compare only” be?

When actual rules and profiles already match desired (R2 noop), what may the drift pass run?

- **A)** **Single capture script only** — read rules + profiles, emit JSON, C# compares; **zero** mutating Net* cmdlets when clean.  
  *Trade-off:* Smallest scripts and best R6 headroom; capture must still be fail-stop + parseable.

- **B)** **Capture + classify in one script** — same reads, plus embedded compare markers in PowerShell; still no mutating cmdlets when clean.  
  *Trade-off:* Duplicates compare logic across C# and PS (K10 risk) unless markers are trivial.

- **C)** **Reuse full post-repair readback script** from merged OFF apply as the noop check (read-only path).  
  *Trade-off:* Field parity with apply verify; heavier cmdlet traffic every interval even when noop.

---

## 3. Borderline R6 — if one monolithic drift `-EncodedCommand` is over 32,767 at the Q1 worst case

What is acceptable before escalating S51-K2 (on-disk `-File` runner)?

- **A)** **Multiple sequential `-EncodedCommand` invocations in one drift pass** (capture → optional repair → verify), each under limit; no script files.  
  *Trade-off:* Stays in S51-K1 scope; longer pass wall time; must still report single pass result (R7).

- **B)** **Shrink script only** — reduce emitted compare/repair text until one command fits; no multi-invocation.  
  *Trade-off:* Simplest runner; may drop readable compare steps or force minimal repair grammar.

- **C)** **STOP and defer to S51-K2** — use `-File` runner and script-directory ACL.  
  *Trade-off:* Defers delivery; PR51-style fix; contradicts “prefer no script folder” unless measurement fails.

---

## 4. Drift watchdog log vocabulary

Which pattern should R7 use for pass logging in `watchdog.log`?

- **A)** **Extend existing tokens** — keep `drift_watchdog_start`; add `drift_pass_begin` / `drift_pass_end elapsed_ms={n} result={outcome}`.  
  *Trade-off:* Clear per-pass timing; new strings for timeline tests to assert.

- **B)** **Minimal delta** — only append on non-noop or failure (`drift_repair_failed`, `drift_repair_applied`, `drift_repair_noop`); no explicit begin/end pair.  
  *Trade-off:* Less log noise; elapsed ms may live only in stderr/PHASES unless added elsewhere.

- **C)** **GUARD_TIMELINE / PIPE_TIMELINE parity** — drift pass events use `PIPE_TIMELINE` with `role=drift` and result in the event name.  
  *Trade-off:* Unified timeline parsing; mixes drift with pipe gate events in one stream.
