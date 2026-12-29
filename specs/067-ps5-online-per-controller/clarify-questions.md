# /speckit.clarify — 067 PS5 online per-controller base rates

**Feature dir**: `specs/067-ps5-online-per-controller`  
**Spec**: `spec.md`  
**Round**: initial — **answers not recorded**. Stage 1 stops after this push. **Do not answer below in implement code until locked.**

---

## BUSINESS

### Q1. After migration copies PS5 online `PlayerCount = null` rows to counts 1–4, what happens to the original null row?

**Tag**: BUSINESS (صادق)

**Context**: Migration must not change any billed amount until a manager edits a cell. Tariff lookup today uses `PlayerCount = null` for PS5 online (`Catalog.cs:194–199`, `rate_lines` storage in `ConsoleTableRateAdminService.cs:128–140`). If both null and per-count rows exist, precedence must be deterministic.

**Options**:

- **A)** **Delete** the null row after successful copy (resolver only sees 1–4; migrated hourly values are identical so behaviour unchanged).
- **B)** **Keep** the null row as a legacy fallback; per-count rows win when present (define explicit precedence in billing).
- **C)** **Reject** null rows at load/resolve time once any per-count online row exists for that group/mode/band.

---

### Q2. Should future console groups (new `StationKind.Console` ids beyond `ps5` / `console`) automatically get full 16-cell online per-controller behaviour without a separate id allow-list?

**Tag**: BUSINESS (صادق)

**Context**: Ben: policy by **kind**, not fixed ids. Today only `ps5`, `console`, `table` appear in `ConsoleTableRateAdminService.AllowedGroupIds` (`17–22`). `table` is `TimedTable`, not `Console`.

**Options**:

- **A)** **Yes** — any group with `StationKind.Console` in `station_groups` gets full online per-count admin + billing; only `table` stays on the TimedTable + id exception path.
- **B)** **No** — only `ps5`, `console`, and `table` ids (explicit allow-list) until owner expands.
- **C)** **Console kind only for billing**, but admin PUT allow-list stays the three ids until a follow-up spec adds new groups.

---

### Q3. When a manager sets **different** hourly rates per PS5 online controller count after migration, do in-flight **Open** sessions keep their snapshot rates or pick up live edits?

**Tag**: BUSINESS (صادق)

**Context**: UX spec states rate changes do not affect sessions already started (D-R1 / section 3.9). Server already snapshots at session start (`RateCardSnapshotEntity`).

**Options**:

- **A)** **Snapshot only** — matches UX; live `rate_lines` changes affect only new sessions (current architecture).
- **B)** **Live card for new segments** on open sessions (would diverge from UX).
- **C)** **Owner defines per feature** — document exception for online per-count only.

---

## TECHNICAL

### Q4. Migration scope: owner message mentions weekday and special-day tables. On `8817b74f` only `rate_lines` persists branch rates; weekday/special-day layers are in-memory and `SpecialDayCalendar.Empty` in production server paths. What should migration touch?

**Tag**: TECHNICAL (صادق / Ben)

**Context**: `RateConfigService` builds cards from `rate_lines` only (`181–244`). No `weekday_rates` / `special_day_rates` tables in `AppDbContext`.

**Options**:

- **A)** **Migrate `rate_lines` only** (base + `IsSpecialBand` band rows); document that weekday/special-day DB does not exist yet.
- **B)** **Also migrate** any future/branch-local tables if present — implementer must probe schema at implement time and include in migration if found.
- **C)** **Expand scope** in a separate spec to persist weekday/special-day before 067 ships.

---

### Q5. If legacy null and new per-count rows could coexist briefly (e.g. failed Down), which row wins for PS5 online billing?

**Tag**: TECHNICAL (Ben)

**Depends on**: Q1 if option B or ambiguous rollout.

**Options**:

- **A)** **Exact `PlayerCount` match only** — null row never matches segmented play with players 1–4 (fail closed / `tariff_not_found`).
- **B)** **Null row is wildcard** for online PS5 when no exact count match (preserves old behaviour during coexistence).
- **C)** **Prefer per-count** when any per-count row exists; else fall back to null (transition helper, removed after Q1 locked).
