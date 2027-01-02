# Implementation Plan: Hall grid row fields — r6

**Branch**: `cursor/hall-grid-row-fields` | **Spec**: [spec.md](./spec.md)  
**Review**: r5 NO-GO → [REPORT-r5.md](/cursor/stores/bot/briefs/hall-grid-row-fields/REPORT-r5.md) (BL-R5-1).

**Status**: Stage 2 **r6**. **STOP before implement.** **NO PR.** **Base**: `main` `8817b74f`.

**PR-R1 gate**: Merge `cursor/batch01-pr-r1-voidasync` first; diff touches only `OperatorGridService` tile path + `OperatorGridTileRowFields.cs` (no PR-R1 methods).

**Design unchanged** from r4 (stored max, frozen anchors, batch Segments/Pauses, M1–M27).

**F-1 (best-effort)**: Batch directory/snapshots per GET if low-risk — outside allow-list, not required.

**Reachability (pause fixtures)**: FX-01, FX-02, FX-09 use **pause rows + `Paused` status seeded in the DB** (`PauseAsync` on PC returns `pc_pause`, `DomainServices.cs:838`). Do not call the pause API on PC.

---

## Literal fixtures (hand oracle)

All times **Asia/Tehran**. Assert literals below — **never** `BuildCharge`/`PrepaidPlanner` in the expectation path.

| ID | Task | Station / rate | Timeline | Prepaid | `now` | Expected `activeElapsedSeconds` | Expected `prepaidBookedActiveSeconds` | Hand arithmetic |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **FX-01** | T1.5 | PC `pc-normal` **80_000/h**; **DB-seeded** pause | Start **14:00**; pause **14:10–14:20** (10 min) | None | **14:30** | **1200** | `null` | Wall 1800 s − pause 600 s = **1200** |
| **FX-02** | T1.6 | PC normal 80k; **DB-seeded** open pause | Start **14:00**; pause **14:15–∞** | None | **14:25** | **900** | `null` | Active 14:00–14:15 = **900** s |
| **FX-03a** | T1.7 | PC normal 80k | Start **14:00** | None | **14:01:30** | **90** | `null` | **90** s |
| **FX-03b** | T1.7 | PC normal 80k | Start **14:00** | None | **14:01:01** | **61** | `null` | **61** s |
| **FX-04** | T1.9 | PC normal 80k | Start **14:00**; accepted checkpoint **14:18**; stop at **14:19:30** → `FrozenAtUtc` = **14:18**, `OpenedAtUtc` = **14:19:30** | None | **14:25** | **1080** | `null` | 18 min active to freeze = **1080** (**1170** if `OpenedAtUtc` were used) |
| **FX-05** | T1.10 | Console `console`; test **seeds** offline 1p **110_000/h** (`PUT` console-table-rates) | Session start **14:50**; console bill open **15:00** (`FrozenAtUtc`=`OpenedAtUtc`) | None | **15:10** | **600** | `null` | 14:50→15:00 = 10 min = **600** s (rate does not affect seconds) |
| **FX-06** | T1.11 | PC normal 80k | Start **14:00**; checkpoint **14:12**; reject later → **Manual settle** | None | **14:20** | **720** | `null` | Anchor `LastCheckpointUtc` 14:12 → **720** s |
| **FX-07** | T1.12 | PC normal 80k | Start **14:00**; **no** accepted checkpoint; reject at **14:08** → Manual settle | None | **14:08** | **0** | `null` | Anchor `StartedAtUtc` only → **0** s active (reject time **14:08**; wrong start→now = **480** ≠ 0) |
| **FX-08** | T1.13 | FX-06 | `ResolveManualSettleAsync`, `endAt: null` | — | after resolve | **720** | `null` | Bill `FrozenAtUtc`=14:12 |
| **FX-09** | T1.15 | PC normal 80k; **DB-seeded** pause | Start **13:50**; pause **13:55–13:58**; accepted checkpoint **14:00** before stop → `FrozenAtUtc` = **14:00** (or bill row **DB-seeded** with `FrozenAtUtc` = 14:00) | None | **14:30** | **420** | `null` | Wall 600 s − pause 180 s = **420** |
| **FX-10** | T1.16 | PS5 offline 1p **110_000/h** | Amount **30_000**; game change **14:19** (HTTP path or seed **1200** + comment) | Amount | **14:19**, **14:25**, **14:30** | (cur at `now`) | **1200** | 16 min→29_333≤30k; active@14:19=1140; +60→**1200** |
| **FX-11a** | T1.17 | FX-10 | Before game change **14:18** | Amount | **14:18** | — | **1020** | 16 min + grace = **1020** |
| **FX-11b** | T1.17 | After game change **14:19** | Amount | **14:19** | — | **1200** | literal **1200** ≠ **1020** |
| **FX-12** | T1.18 | PC normal **online 80_000/h** → **transfer** to PC VIP **online 110_000/h** | Amount **40_000** book **20:00**; checkpoint **20:15**; test creates a **free** station in group **`pc-vip`**; **transfer 20:15** to that station | Amount 40k | **20:16** | — | **1800** → **1560** | Pre: 30×80k/60=40_000 → **1800** s. Post: after 15 min@80k (20k used), VIP repricing → stored **1560** s (20k@110k continuation + grace; ≠ **1800**) |
| **FX-13** | T1.19 | PC normal **80_000/h** | `ForAmount` book **14:00**; budget **30_000** | Amount | **14:30** | **1800** | **1380** | 22 min→29_333; +grace **1380** s; active **1800**; grid max **1380** (mutant GET-recompute would yield **1860**) |
| **FX-14** | T1.22 | PC normal; Duration 30 min | Start **14:00** | Duration **1800** booked | **14:30** | **1800** | **1800** | `cur == max` |
| **FX-15** | T1.23 | Same | — | Duration **1800** | **14:30:01** | **1801** | **1800** | `cur == max + 1` |
| **FX-16** | T1.24 | PC normal **100_000/h** (00:00–**08:30**), then **80_000/h** | Amount book **08:15**; budget **40_000** | Amount 40k | **08:45** | (cur) | **1620** | 15 min@100k=25_000; 11 min@80k=14_667; total 39_667; leftover 333; marginal 1_333>333; grace → **27 min = 1620** s |
| **FX-17** | T1.28 | Console Duration **45 min** | — | Duration | playing | — | **2700** | 45×60=**2700** |
| **FX-18** | T1.20 | PC normal; same **1380** book as FX-13 | **Paused** at **14:10** (**DB seed**); open pause | Amount **1380** stored | **14:25**, **14:30** | (cur at `now`) | **1380** | Max literal **1380** unchanged while clock advances during pause |

---

## Full mutant table M1–M27

| ID | Mutant | Runtime killer (task) |
| --- | --- | --- |
| **M1** | Omit `groupName` | T1.1 |
| **M2** | `groupName` = `groupId` | T1.1 |
| **M3** | Omit `activeElapsedSeconds` on Playing | T1.5 (FX-01) |
| **M4** | Playing elapsed ignores pauses | T1.5 (FX-01) |
| **M5** | `activeElapsedSeconds` non-null on idle Free | T1.32 |
| **M6** | FreeUse `activeElapsedSeconds` null | T1.8 |
| **M7** | Playing `activeElapsedSeconds` null | T1.5 |
| **M8** | Paused counts wall through open pause | T1.6 (FX-02) |
| **M9** | Omit `startedAtUtc` on Playing | T1.1 |
| **M10** | FreeUse missing top-level `startedAtUtc` | T1.27 |
| **M11** | Swap prepaid numeric fields | T1.28 (FX-17) |
| **M12** | Wrong `prepaidKind` string | T1.4, T1.28 |
| **M13** | Idle omits prepaid keys | T1.29 |
| **M14** | Regress legacy tile fields | T1.30 |
| **M15** | Per-tile different `now` in one GET | T1.25 |
| **M16** | Frozen elapsed uses live `gridNow` | T1.14 |
| **M17** | Amount max recomputed at GET | T1.16 (FX-10) |
| **M18** | Max stuck before rate event | T1.17 (FX-11a/b); T1.18 (FX-12 **1800**→**1560**) |
| **M19** | Buffet omits new keys | T1.31 |
| **M20** | Buffet non-null new fields | T1.31 |
| **M21** | `prepaidKind: null` on idle | T1.29 |
| **M22** | FreeUse no-contact cap | T1.8 |
| **M23** | PC amount max from GET recompute | T1.19 (FX-13 **1380**) |
| **M24** | Waiting uses `OpenedAtUtc` | T1.9 (FX-04) |
| **M25** | Manual anchor always `StartedAtUtc` | T1.11 (FX-06 **720**) vs T1.12 (FX-07 **0**) |
| **M26** | Manual uses rejection/`gridNow` | T1.13 (FX-08); FX-07 kills **480** |
| **M27** | Waiting without loaded pauses | T1.15 (FX-09 **420**) |

---

## BL-1 .. BL-3

Unchanged (stored max; `FrozenAtUtc` / manual anchor; batch Segments/Pauses). **T1.21 (e)**: DB unchanged after GETs.

---

## TDD (Stage 3)

`scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "FullyQualifiedName~HallGridRowFields"` then `test.sh all`.
