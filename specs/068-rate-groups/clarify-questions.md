# /speckit.clarify — 068-rate-groups

**Feature dir**: `specs/068-rate-groups`  
**Spec**: [spec.md](./spec.md)

**Open questions**: see below (**CQ-068-01** … **CQ-068-06**). **Do not implement** until product locks remaining items.

---

## Resolved (not open)

### CQ-068-D-R1 — Game card matrix vs Figma D-R1 (~04-rates line 279)

**Tag**: BUSINESS (صادق via بن)  
**Status**: **Answered by Ben** (`t2655u` / `t2665u` — owner words)

**Answer (Ben, recorded verbatim for 068):**

- **Every** rate group, **including each game** (per console kind), has a **full per-count matrix**: 1–4 controllers × online/offline, plus the **existing special-hour band**, exactly like **04-rates §3.10**.
- The **D-R1** wording at **04-rates ~line 279** (game card = offline 1–3 controllers + one online row) is **superseded for 068**. Ui/Ux is correcting **04-rates**.

**Spec consequences (binding for plan / migration / tests):**

| Topic | Rule |
| --- | --- |
| Panel game editor | Sixteen editable base cells per game per console kind (not offline 1–3 + single online). |
| Migration | Expand legacy game rows into full matrix per console kind (see `plan.md` § Migration). |
| Start overlay | Quote/session path uses per-count game online rates. |
| Tests | Literals use per-count game online/offline for all four counts. |

---

## BUSINESS / TECHNICAL — OPEN

### CQ-068-01 — TimedTable: session-start rate group selector?

**Tag**: BUSINESS (صادق)

**Context**: Owner locks fixed groups for **Console + TimedTable**. **11-overlays §3.4** hides the rate-group selector for **PC** and **میز** (table). TimedTable is `StationKind.TimedTable`, not the billiard `table` group.

**Options**

- **A (Recommended)** — **TimedTable matches Console**: show session-start rate group (معمولی / آنلاین / games) on hall start dialog; no game picker mid-session unless already supported.
- **B** — TimedTable behaves like **میز**: no rate-group selector; always kind default matrix for the station’s group only.
- **C** — TimedTable shows only **معمولی** and **آنلاین** (no game titles).

**Recommendation**: **A** — aligns fixed-group + regular model with Console and inventory G3b.

---

### CQ-068-02 — Transfer between fixed-group and regular station

**Tag**: BUSINESS (صادق) / TECHNICAL (بن)

**Context**: Transfer closes a segment and opens a new one (`SessionTransfer.cs`). Money rules require a **new snapshot** on the new segment. Today transfer clears `CurrentGameTitleId`.

**Options**

- **A (Recommended)** — New segment resolves with **destination station rules only**: destination fixed link → fixed matrix (ignore prior game); destination regular → session’s **last chosen session-start rate group** is **not** carried — treat as **kind default** for mode/player count unless operator must confirm (out of scope) — *variant A1*: always **kind default** on transfer; *variant A2*: carry forward stored session-start group key if destination is regular compatible.
- **B** — **Forbid** transfer between fixed-group and regular stations (HTTP 409).
- **C** — Allow transfer; new segment copies **previous segment’s snapshot fields** (no re-resolve).

**Recommendation**: **A1** — re-resolve from destination station profile + **kind default** session group + current mode/count; clear game; simplest and matches “snapshot on change” without inventing a transfer wizard.

---

### CQ-068-03 — Game change on a fixed-group station

**Tag**: BUSINESS (صادق)

**Context**: Fixed-group stations ignore games for **pricing** (owner-locked). Panel may still expose «تغییر بازی» for consoles today.

**Options**

- **A (Recommended)** — API returns **409** `fixed_group_game_ignored` (or reuse `not_applicable`); **no** segment change; Persian message from existing catalogue if available, else brief §3.10 rationale in English-only API message until copy added.
- **B** — Allow game title update for display only; **billing unchanged** (no new snapshot).
- **C** — Hide «تغییر بازی» in panel for fixed-group stations only (wwwroot; still needs server guard).

**Recommendation**: **A + C** — server refuses; panel hides when `fixedRateGroupId` set.

---

### CQ-068-04 — Session-start group «آنلاین»: storage vs kind default

**Tag**: TECHNICAL (بن) / BUSINESS (صادق)

**Context**: §3.10: «معمولی» = kind default; «آنلاین» = kind’s online session group — each with full matrix (post D-R1). Implementation may duplicate storage.

**Options**

- **A (Recommended)** — **Separate rate table namespace** per kind for session-start «آنلاین» (same 16+4 band cells as default); admin UI may offer “copy from default” helper (non-binding).
- **B** — Single kind matrix; «آنلاین» start only forces `PlayMode.Online` and reads **online columns** from the **kind default** table (no separate storage).
- **C** — «آنلاین» is not a separate matrix — only UI lock to online + kind default.

**Recommendation**: **A** — matches owner wording that each session-start group has its **own** matrix; avoids conflating offline cells when manager tunes «آنلاین» independently.

---

### CQ-068-05 — Console kind creation in 068

**Tag**: BUSINESS (صادق)

**Context**: Inventory G1 — no API to add Xbox/Nintendo kinds today; §3.10 expects kinds from data.

**Options**

- **A (Recommended)** — **068** adds manager API + minimal UI to create `StationKind.Console` groups (name + id slug); rates attach to that id; stations pick kind in existing station form.
- **B** — **068** only supports existing seeded `ps5` + `console`; new kinds wait for a follow-up spec.
- **C** — Kinds are seed-only; manual SQL/migration for new kinds.

**Recommendation**: **A** — required for “FC27 on PS5 ≠ Xbox” without redeploying seed.

---

### CQ-068-06 — Legacy game → console kind mapping edge cases

**Tag**: TECHNICAL (بن)

**Context**: Migration duplicates each legacy game line to every console kind. If a future DB has custom console groups without rate lines, duplication targets may be unclear.

**Options**

- **A (Recommended)** — Duplicate onto **all** `station_groups` where `Kind = Console` at migration time; kinds without operators still get identical seed from legacy global game rates.
- **B** — Duplicate only onto `ps5` and `console` ids hard-coded.
- **C** — Duplicate only onto groups that already have **any** `rate_lines` row.

**Recommendation**: **A** — preserves “one global game rate” semantics across all console kinds present at upgrade.
