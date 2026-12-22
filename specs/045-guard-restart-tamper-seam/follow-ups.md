# Guard restart tamper seam — follow-ups (Issue #80)

**Feature**: `specs/045-guard-restart-tamper-seam`  
**Base**: `ce9e46f6f63f338188e2023117d8f8f323252737`  
**Locked OCs**: see `spec.md` § Clarifications (`OC-1..OC-6`; **OC-2 = A**)

---

## OC-6 — Pre-existing delays out of scope

**Ruling (leave)**: Do **not** replace these in the Issue #80 / `045` Stage 3 PR:

1. `Task.Delay(500)` after guard1 stop / orphan internet PS kill at `WindowsPcInternetGuardPersistenceIntegrationTests.cs` **`:182`**
2. 500 ms poll interval used while waiting for egress blocked / restart markers around **`:250`**

**Rationale**: Criteria and بن lock (**OC-6 = A**) treat them as pre-existing and not the DEV-28 cause. DEV-28 failed at the tamper `:192` PowerShell exit-1 path (AC-1), not at these delays.

**Follow-up intent** (separate change, not this PR): replace with event waits (process-exit / timeline markers / observed egress) if a future flake attributes failures to those sleeps/polls.

No promotion into this PR unless بن re-opens OC-6.

---

## Out of scope (do not pull in)

| Item | Disposition |
| --- | --- |
| Unmerged r2 `FirewallTamperRaceGate` (`d0b767de`) | Discarded (**OC-4 = A**) — do not revive |
| Unmerged r2 `tolerateNonZeroExit: true` retry (`d9f70cab`) | Discarded (**OC-4 = A**) — do not revive |
| `src/GameClub.Kiosk.Guard/**` seam / FULL mutants MI-1..MI-4 | Only if lean evidence is overturned and بن upgrades gate |
| Lane 1 PR #135 / `specs/044-scratch-ci-hardening/**` / workflows / scripts | Zero overlap |
| UI / Persian copy | None |
| **FU-1** `StopOrphanedInternetPowerShell` misses `-EncodedCommand` | Later change; file outside allow-list unless added |
| **FU-2** empty stderr on `WindowsIntegrationRunPowerShell` non-zero exit | Diagnostics follow-up |

---

## AC-1 archive note

Primary DEV-28 evidence lives in GitHub Actions artifact `16868140062` (run `49509528141`). Stage 2 downloaded it to `/tmp/dev28-artifact` for analysis; **do not commit** those files. Verbatim excerpts are already in `spec.md` / `plan.md`.
