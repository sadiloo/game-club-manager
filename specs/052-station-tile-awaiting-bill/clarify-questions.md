# /speckit.clarify — 052-station-tile-awaiting-bill

**Feature dir**: `specs/052-station-tile-awaiting-bill`  
**Spec**: `spec.md` § Clarifications — **RESOLVED** (Q1=B, Q2=A, Q3=C, Q4=B, Q5=A, Q6=A, Q7=A, Q8=A).  
**Round**: clarify complete (**2026-12-22 18:33 Tehran**). This file remains the question roster; answers are normative in `spec.md`.  
**Base inspected**: `main` `b39e40ce3a81ffae540abd689343bddbec568fa1`.

Issue #24 / Lane A. Locked `@Ui/Ux` strip / `cpPick` / Persian copy live in `spec.md`.

**0 open clarify questions.** Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## BUSINESS

### Q1. Which hidden sessions belong on the waiting-bill strip? — **ANSWERED: B**

**Tag**: BUSINESS (صادق)

**Answer (2026-12-22 18:33 Tehran)**: **B** — Strip set = other `AwaitingPayment` **and** `BillOpen` sessions on the station (both map to `Waiting for payment` and have a pending bill `#bill` can open). Unresolved `ManualSettle` stays out (remains in the manual-settle queue until resolved, after which it becomes `AwaitingPayment` and appears on the strip if hidden).

**Options** (historical)

- **A)** `AwaitingPayment` only.
- **B)** `AwaitingPayment` **and** `BillOpen`. Unresolved `ManualSettle` stays out. ← **SELECTED**
- **C)** Also unresolved `ManualSettle`.

---

### Q2. No live `Open` session, but `>= 2` waiting bills: what does the strip show? — **ANSWERED: A**

**Tag**: BUSINESS (صادق + `@Ui/Ux`)

**Answer (2026-12-22 18:33 Tehran)**: **A** — Strip lists only **remaining** waiting bills that are **not** the primary displayed session (`remaining = total - 1`, no duplicate). If `remaining === 1`, singular label and direct `#bill` open; if `remaining >= 2`, `cpPick` listing those remaining bills.

**Options** (historical)

- **A)** Remaining non-primary bills only. ← **SELECTED**
- **B)** All waiting bills including primary.
- **C)** Hide strip when primary is already `Waiting for payment`.

---

### Q3. Primary session is `Paused`: does the strip appear? — **ANSWERED: C**

**Tag**: BUSINESS (صادق)

**Answer (2026-12-22 18:33 Tehran)**: **C** — Show the strip whenever the waiting-bill set (`Q1=B`) minus the primary displayed session is non-empty (covers `Playing`, `Paused`, and any other non-waiting primary, plus Q2=A when primary is itself one waiting bill and another exists).

**Options** (historical)

- **A)** Treat `Paused` like `Open`.
- **B)** Strip only when primary is `Playing`.
- **C)** Strip whenever remaining waiting-bill set is non-empty. ← **SELECTED**

---

## TECHNICAL

### Q4. Which timestamp drives oldest-first order and row `HH:mm`? — **ANSWERED: B**

**Tag**: TECHNICAL (بن + `@Ui/Ux`)

**Answer (2026-12-22 18:33 Tehran)**: **B** — `PlaySession.StartedAtUtc` drives oldest-first ordering and row `HH:mm` (Tehran time, Persian digits) in `جلسهٔ ⁨{زمان}⁩`. Fallback chain: `StartedAtUtc` → `FrozenAtUtc` → `صورتحساب ⁨{i}⁩` (Q7 A).

**Options** (historical)

- **A)** `PendingBill.FrozenAtUtc`.
- **B)** `PlaySession.StartedAtUtc`, with fallback chain above. ← **SELECTED**
- **C)** `PendingBill.OpenedAtUtc`.

---

### Q5. Which amount is `{مبلغ}` on a `cpPick` row? — **ANSWERED: A**

**Tag**: TECHNICAL (بن)

**Answer (2026-12-22 18:33 Tehran)**: **A** — Stored `PendingBill.CollectibleToman` for `{مبلغ}` (`{مبلغ} تومان`, Persian digits + `٬`), matching the waiting tile on the grid.

**Options** (historical)

- **A)** Stored `PendingBill.CollectibleToman`. ← **SELECTED**
- **B)** Recomputed collectible like `GET …/bill`.
- **C)** Stored `UnroundedPayableToman`.

---

### Q6. Oldest-first tie-break when the Q4 timestamps are equal? — **ANSWERED: A**

**Tag**: TECHNICAL (بن)

**Answer (2026-12-22 18:33 Tehran)**: **A** — Tie-break when `StartedAtUtc` timestamps are equal: `SessionId` ascending (stable GUID order).

**Options** (historical)

- **A)** `SessionId` ascending. ← **SELECTED**
- **B)** `StartedAtUtc` then `SessionId`.
- **C)** `OpenedAtUtc` then `SessionId`.

---

## PERSIAN UI COPY

### Q7. Fallback row title `صورتحساب ⁨{i}⁩`: what is `{i}`? — **ANSWERED: A**

**Tag**: PERSIAN UI COPY (`@Ui/Ux`)

**Answer (2026-12-22 18:33 Tehran)**: **A** — `{i}` in fallback `صورتحساب ⁨{i}⁩` is 1-based index in the oldest-first list (`۱` for oldest row, `۲`, …), Persian digits, wrapped in FSI/PDI.

**Options** (historical)

- **A)** 1-based oldest-first. ← **SELECTED**
- **B)** 0-based oldest-first.
- **C)** `@Ui/Ux` names another rule.

---

### Q8. Waiting bill disappeared between grid poll and strip / `cpPick` click: which operator copy? — **ANSWERED: A**

**Tag**: PERSIAN UI COPY (`@Ui/Ux`)

**Answer (2026-12-22 18:33 Tehran)**: **A** — No new copy. Keep existing `api()` / `#error` mapping on failed `GET …/bill`, then immediately call `refreshGrid()` so the strip updates.

**Options** (historical)

- **A)** Existing `api()` / `#error` mapping, then `refreshGrid()`. ← **SELECTED**
- **B)** Refresh grid only.
- **C)** `@Ui/Ux` supplies one locked sentence.

---

## Stop condition

**0 open clarify questions.** Stage 2 `plan.md` / `tasks.md` / `analyze.md` follow. **STOP before implement.**
