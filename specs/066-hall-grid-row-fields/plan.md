# Implementation Plan: Hall grid row fields — r4

**Branch**: `cursor/hall-grid-row-fields` | **Spec**: [spec.md](./spec.md)  
**Review**: r3 NO-GO → [REPORT-r3.md](/cursor/stores/bot/briefs/hall-grid-row-fields/REPORT-r3.md) sha256 `055e1968f93f0b0d0bf2d47db3191a2b92f7e92d9b379295ffc8603c1cd46a79` (BL-R3-1, BL-R3-2).

**Status**: Stage 2 **r4**. **STOP before implement.** **NO PR.** **Base**: `main` `8817b74f`.

**PR-R1 gate**: Merge `cursor/batch01-pr-r1-voidasync` first; diff touches only `OperatorGridService` tile path + `OperatorGridTileRowFields.cs` (no PR-R1 methods).

**Design retained from r3**: BL-1 stored amount max; BL-2 frozen anchors; BL-3 batch Segments/Pauses; F-2..F-5.

---

## Summary — six additive fields

(Unchanged from r3 — see spec FR-001..FR-012.)

**F-1 (best-effort)**: Reuse one `BuildCharge` directory / snapshot batch per GET if practical (`DomainServices.cs:322–327`). **Not required** for merge — changing directory caching is outside the allow-list.

---

## Literal fixtures (hand oracle — BL-R3-2)

All times **Asia/Tehran** unless noted. Tests assert **`expectedActive`** / **`expectedMax`** literals below — **never** `BuildCharge`/`PrepaidPlanner` in the assertion path. Optional extra assert: grid max equals DB column (consistency only).

| ID | Task | Station / rate | Timeline | Prepaid | `now` | Expected `activeElapsedSeconds` | Expected `prepaidBookedActiveSeconds` | Hand arithmetic |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **FX-01** | T1.5 | PC `pc-normal`, **80_000/h** (`PilotSeed.PcNormalHourly`) | Start **14:00**; pause **14:10–14:20** (10 min) | None | **14:30** | **1200** | `null` | Wall 30 min = 1800 s; pause 600 s → active **1200** |
| **FX-02** | T1.6 | PC normal 80k/h | Start **14:00**; pause **14:15–∞** (open) | None | **14:25** | **900** | `null` | Active only 14:00–14:15 = **900** s; wall 1500 s |
| **FX-03a** | T1.7 | PC normal 80k/h | Start **14:00**; no pause | None | **14:01:30** | **90** | `null` | Whole seconds **90** (no minute rounding) |
| **FX-03b** | T1.7 | PC normal 80k/h | Start **14:00**; no pause | None | **14:01:01** | **61** | `null` | **61** s |
| **FX-04** | T1.9 | PC normal 80k/h | Start **14:00**; checkpoint **14:18**; stop → **`FrozenAtUtc`=14:18**; bill **`OpenedAtUtc`=14:19:30** (later) | None | grid **14:25** | **1080** | `null` | Active to freeze 18 min = **1080** s (must use **FrozenAtUtc**, not OpenedAtUtc) |
| **FX-05** | T1.10 | Console `console`, offline 1p **110k/h** | Console bill open **15:00** (`FrozenAtUtc` = `OpenedAtUtc`) | None | **15:10** | **600** | `null` | 10 min active at freeze **600** |
| **FX-06** | T1.11 | PC normal 80k/h | Start **14:00**; checkpoint **14:12**; rejected checkpoint → **Manual settle**, no bill | None | **14:20** | **720** | `null` | Anchor `LastCheckpointUtc` 14:12 → **720** s active |
| **FX-07** | T1.12 | PC normal 80k/h | Start **14:00**; **no** checkpoint; manual settle | None | **14:08** | **480** | `null` | Anchor `StartedAtUtc` → **480** s |
| **FX-08** | T1.13 | Same as FX-06 | Then **`ResolveManualSettleAsync`**, `endAt: null` | — | after resolve | same **720** on waiting tile | `null` | Bill `FrozenAtUtc` = **14:12**; manual elapsed == waiting elapsed |
| **FX-09** | T1.15 | PC normal 80k/h | Play **13:50–14:00**; pause **13:55–13:58**; bill freeze **14:00** | None | **14:30** | **540** | `null` | Active 5 min + 2 min (exclude pause 3 min) = **540** s (non-zero; needs Segments+Pauses loaded) |
| **FX-10** | T1.16 | PS5 offline 1p **110_000/h** (`GameTimerReference`) | Start **14:00**; amount **30_000**; **game-rate change 14:19** (real HTTP path **or** DB seed **1200** with comment) | Amount 30k | **14:19**, then **14:25**, **14:30** | (cur per charge at `now`) | **1200** each GET | 16 min costs 29_333 ≤ 30k; 17 min > 30k → grant ≤1020 s; active at 14:19 = 1140 s; +60 rule → **1200** stored (`SessionPrepaidRecalculator.cs:89–92`) |
| **FX-11a** | T1.17 | PS5 same as FX-10 | Before game change at **14:18** | Amount 30k | **14:18** | — | **1020** | Initial stored grant ≤16 min = **1020** s (hand bound before recalc) |
| **FX-11b** | T1.17 | After game change **14:19** | Amount 30k | **14:19** | — | **1200** | Grid max literal **1200**, ≠ FX-11a **1020** (not only `== DB`) |
| **FX-12** | T1.18 | PC normal 80k/h | Amount **30_000** booked; **internet toggle** recalc event | Amount 30k | after toggle | — | **literal post-toggle** (hand from new rate path) | Assert grid == literal; ≠ pre-toggle literal |
| **FX-13** | T1.19 | PC normal **80_000/h** | **`ForAmount`** book **14:00**; budget **30_000** | Amount 30k | **14:30** | **1800** | **1380** | 22×80k/60→29_333; 23 min too expensive; grace minute → grant **1380** s; at 14:30 active **1800** ≥ **1380**; grid max still **1380** (kills M23 if recompute would give **1860**) |
| **FX-14** | T1.22 | PC normal; **Duration** 30 min prepaid | Start **14:00**; active exactly 30 min | Duration 30 min → **1800** booked | **14:30** | **1800** | **1800** | `cur == max` |
| **FX-15** | T1.23 | Same | **1801** s active | Duration **1800** | **14:30:01** | **1801** | **1800** | `cur == max + 1` |
| **FX-16** | T1.24 | PC `pc-normal`: **100_000/h** in **00:00–08:30** band, **80_000/h** after (`PilotSeed` special band) | Amount book **08:15**; budget **40_000**; band ends **08:30** | Amount 40k | **08:45** | (cur at now) | **2100** | Hand: grant from mixed special+normal pricing at book — **21 min** equivalent at blended rates → **2100** s max (document steps in test comment; boundary **08:30** per `GameTimerReference.SpecialEnd`) |
| **FX-17** | T1.28 | Console; **Duration** 45 min prepaid | Booked **2700** s stored | Duration | playing | — | **2700** | `prepaidKind=="Duration"`; literal **2700** |

---

## Full mutant table M1–M27

| ID | Mutant | Runtime killer (task) |
| --- | --- | --- |
| **M1** | Omit `groupName` | T1.1 |
| **M2** | `groupName` = `groupId` | T1.1 (seed `Name` ≠ `id`) |
| **M3** | Omit `activeElapsedSeconds` on Playing | T1.5 (FX-01) |
| **M4** | Playing elapsed ignores pauses | T1.5 (FX-01 wall 1800 vs 1200) |
| **M5** | `activeElapsedSeconds` non-null on idle Free | T1.32 Free |
| **M6** | FreeUse `activeElapsedSeconds` null | T1.8 (FX FreeUse row) |
| **M7** | Playing `activeElapsedSeconds` null | T1.5 |
| **M8** | Paused counts wall through open pause | T1.6 (FX-02) |
| **M9** | Omit `startedAtUtc` on Playing | T1.1 |
| **M10** | FreeUse missing top-level `startedAtUtc` | T1.27 |
| **M11** | Swap `prepaidBookedActiveSeconds` and `prepaidAmountBudgetToman` | T1.28 (distinct literals) |
| **M12** | Wrong `prepaidKind` string | T1.4, T1.28 (`"Duration"`) |
| **M13** | Idle omits prepaid keys | T1.29 |
| **M14** | Regress `amountToman` / legacy fields | T1.30 |
| **M15** | Per-tile different `now` in one GET | T1.25 (clock advances each read) |
| **M16** | Frozen waiting/manual elapsed uses live `gridNow` | T1.14 |
| **M17** | Amount max recomputed at GET `now` | T1.16 (FX-10 @ 14:25/14:30 still **1200**) |
| **M18** | Max stuck at pre-rate-change stored value | T1.17 (FX-11a vs FX-11b literals) |
| **M19** | Buffet tile omits new keys | T1.31 |
| **M20** | Buffet non-null elapsed/prepaid | T1.31 |
| **M21** | `prepaidKind: null` instead of `"None"` on idle | T1.29 |
| **M22** | FreeUse applies no-contact duration cap | T1.8 (`noContact` true; wall literal) |
| **M23** | PC amount max from `ForAmountFromSegments` at GET | T1.19 (FX-13 @ 14:30 → **1380**, not **1860**) |
| **M24** | Waiting elapsed uses `OpenedAtUtc` | T1.9 (FX-04) |
| **M25** | Manual anchor always `StartedAtUtc` | T1.11 (FX-06 vs FX-07) |
| **M26** | Manual uses rejection instant / `gridNow` | T1.13 (FX-08 bill freeze) |
| **M27** | Waiting elapsed from session without Segments/Pauses | T1.15 (FX-09) |

---

## BL-1 .. BL-3 (unchanged r3 design)

See r3; **BL-1** stored max only; **BL-2** `FrozenAtUtc` / manual anchor; **BL-3** batch Segments+Pauses; no open segment on frozen tiles; no `RecalcAmountPrepaid` on grid path.

**T1.21 (e)**: after T1.16–T1.20 GETs, DB `PrepaidBookedActiveSeconds`, `PrepaidEndAlertSent`, `RowVersion` unchanged.

---

## TDD (Stage 3)

`scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~HallGridRowFields"` then `test.sh all`.
