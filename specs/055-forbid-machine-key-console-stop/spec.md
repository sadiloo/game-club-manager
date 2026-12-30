# Feature Specification: Forbid machine-key console stop (Issue #23)

**Feature Branch**: `cursor/forbid-machine-key-console-stop` (git); SpecKit dir `specs/055-forbid-machine-key-console-stop`

**Created**: 2026-12-23

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1–Q6 locked** (2026-12-23 05:47 Tehran, `ask-52jntg` via بن / صادق `t2172s7955`). **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / migration code this push**. Only `develop` writes `APPROVED: implement specs/055-forbid-machine-key-console-stop`.

**Input**: GitHub Issue **#23** (`[PR5 r2] Mistaken machine-key console stop cannot be cancelled back to playing`) — Lane B. Owner ruling `t2172s7955` resolves OQ1 by **forbidding** machine-key console stop rather than making it cancellable.

**Base commit (branch root)**: `b9936997f807d2758b4b6577957e952829f4564f` (`main`, Merge PR #144).

**Product source**: `docs/specs/S3-operator-panel.md` in-scope item 4 (console bill screen: opening = end of play; cancel continues the session). README Domain: consoles pause; PC time stops only on logout. This feature dir references those rules and does not restate billing math.

**Classification (planned Stage 3)**: backend authorization guard. Behavioural tests. **Zero** EF migrations. TDD RED→GREEN. DDD (guard in `SessionService.StopFromMachineKeyAsync`, thin controller). Zero invented Persian copy. `PackageRemoval*` untouched.

**Parallel Lane B fence (MANDATORY — zero overlap with Lane A Issue #9)**:

- **OFF** `openapi.json`
- **OFF** `wwwroot/**`
- **OFF** operator auth/logout (`OperatorAuthService`, operator login/logout)
- **OFF** `OperatorBillService.cs`
- **OFF** `KioskControllers.cs`
- **ZERO** migrations
- `PackageRemoval*` untouched. Zero invented Persian copy.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/055-forbid-machine-key-console-stop/**`

### Stage 3 allow-list (planned; **not implemented this Stage 1 push**)

See `plan.md`. Summary: `SessionService.StopFromMachineKeyAsync` guard only; `ApiControllers.cs` preferably untouched; new Server.Tests; invert/migrate listed existing tests; this feature dir.

### Strictly forbidden (Stage 3)

- `src/GameClub.Server/openapi.json`
- `src/GameClub.Server/wwwroot/**`
- Operator auth / logout
- `src/GameClub.Server/Operator/OperatorBillService.cs`
- `src/GameClub.Server/Controllers/KioskControllers.cs`
- Any EF migration
- Shared `StopAsync` console branch (would break operator `force-logout`)
- `PackageRemoval*`
- Invented Persian UI copy; source-regex proofs; new `Skip=`; weakened money asserts
- Opening / closing / merging a PR in Stage 1

---

## Goal

On live `main` (`b9936997`), machine-key `POST /api/sessions/{id}/stop` on a Console session creates a non-cancellable `console_stop` pending bill (`AwaitingPayment`) via `CreateMachineStopPendingBillAsync`. Issue #23: that mistaken stop cannot be cancelled back to playing. After Stage 3 (post-GO):

1. Machine-key stop of a Console session is refused with HTTP 403 `machine_console_stop_forbidden`.
2. Refusal has zero side effects (session, segments, pending bill, audit).
3. Console play still ends only from the operator panel (`POST /api/operator/sessions/{id}/bill/open`, cancellable via `bill/cancel`).
4. PC machine-key stop, operator `bill/open` / `bill/cancel` / `bill/confirm`, operator `force-logout`, and kiosk close paths stay unchanged.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `b9936997f807d2758b4b6577957e952829f4564f` |
| Stage 0 criteria sha256 | **PASS** — `f539b371607cdd944309f4b0c36465964e9e2aa71a841f86e49daf7539bbb6b1` |
| Feature dir | **PASS** — `specs/055-forbid-machine-key-console-stop` |
| Git branch | **PASS** — `cursor/forbid-machine-key-console-stop` |
| Goal already met on base? | **NO** — `StopFromMachineKeyAsync` still calls shared `StopAsync`; Console stop returns 200 + `console_stop` bill |
| Clarify | **PASS** — **0 open**; Q1–Q6 locked 2026-12-23 05:47 Tehran (`ask-52jntg` via بن / صادق `t2172s7955`) |
| Lane B fence vs #9 | **PASS** — planned Stage 3 allow-list has **0** overlap with `openapi.json` / `wwwroot/**` / operator auth/logout / `OperatorBillService.cs` / `KioskControllers.cs` / migrations |

### Observed `main` (`b9936997`) ground truth (read-only)

| Claim | Confirmed on `b9936997` |
| --- | --- |
| Route | `SessionsController.Stop` (`ApiControllers.cs:118–123`) → `SessionService.StopFromMachineKeyAsync` (`DomainServices.cs:858–862`) |
| Machine-key entry | Sets ambient `"machine-key"` then `StopAsync(id, ct)` |
| Auth | `ApiKeyMiddleware` header `X-Api-Key`. `/api/sessions/*` is not exempt. Mixed key+cookie still reaches `Stop` |
| Lock helper | `ExecuteWithSessionWriteLockAsync`: missing id → `404 not_found`; `Closed` → `409 closed`; then `StopAsync` body |
| `StopAsync` state | `ManualSettle` → `409 manual_settle`; `AwaitingPayment`/`BillOpen` → `409 awaiting_payment` |
| Console branch | `Kind != Pc` → `CreateMachineStopPendingBillAsync` (`OperatorBillService.cs:913`, Source `console_stop`) → `AwaitingPayment` + audit `session.stop {reason:"stop"}` |
| Operator console end | `POST /api/operator/sessions/{id}/bill/open` → `OpenConsoleBillAsync` (`OperatorBillService.cs:565`); requires `StationKind.Console`; cancellable via `bill/cancel`. Does **not** call `StopAsync` |
| Other `StopAsync` callers | operator `force-logout` (`KioskControllers.cs:179`); kiosk grace (`KioskServices.cs:681`); kiosk logout (`:970`); kiosk operator-lock (`KioskOperatorLockService.cs:36`) |
| Sweep | `DeadPcMonitor` is PC-only and does not call `StopAsync` |
| Error envelope | `ApiException` → `ApiExceptionMiddleware.WriteJsonErrorAsync` `{ error, code, message }` (`ApiMiddleware.cs:175–198`). `/api/sessions/*` is **not** `/api/operator/*`, so `MapOperatorMessage` returns the thrown English `message` |
| OpenAPI | `openapi.json:143–163` lists only `200` for `/api/sessions/{id}/stop`. Not an `/api/operator/*` path |
| `StationKind` | `Pc = 0`, `Console = 1`, `TimedTable = 2` (`Catalog.cs:3–8`). Stage 0 said only Pc and Console; live enum also has `TimedTable`. Seeded `TimedTable` is virtual `buffet-only`. Product lock is **console** sessions |

`StopAsync` PC branch stays: `CreatePcPendingBillAsync(..., "pc_stop", "logout")` + `session.stop` + `internet.auto_on`.

---

## User scenarios

### US1 — Machine-key cannot stop an Open console (P1)

A client with `X-Api-Key` posts `POST /api/sessions/{id}/stop` for an Open PS5 session. The server returns 403 `{ error, code, message }` with `code = machine_console_stop_forbidden`. Play continues.

**Independent test**: start PS5-1 at 14:00, stop at 15:00 with machine key; assert 403, session still `Open`, no pending bill, no `session.stop` audit; then operator `bill/open` still succeeds and bills 110,000.

### US2 — Paused console is also refused (P1)

Same refusal for a `Paused` Console session (**Q2**).

**Independent test**: PS5 1 player, start 14:00, pause 14:30, machine-key stop at 15:20 → 403; session remains `Paused`; live amount stays 55,000.

### US3 — Zero side effects; operator bill still works (P1)

Refusal writes no audit row (**Q3**). After refusal, operator `bill/open` ends play and `bill/cancel` restores playing.

**Independent test**: refuse stop; snapshot `Status`, `EndedAtUtc`, open segment `EndUtc`; confirm unchanged; `bill/open` then `bill/cancel` returns the session to `Open`.

### US4 — PC machine-key stop unchanged (P1)

PC `POST /api/sessions/{id}/stop` still returns 200, `AwaitingPayment`, pending bill, `session.stop {reason:"stop"}` and `internet.auto_on` with `ActorKind="machine-key"`.

**Independent test**: keep existing #14 PC tests green.

### US5 — Operator panel console end unchanged (P1)

`bill/open` → `bill/cancel` / `bill/confirm` unchanged (**S3** item 4).

**Independent test**: existing operator console bill tests stay green.

### US6 — Operator force-logout on console unchanged (P1)

`POST /api/operator/sessions/{id}/force-logout` still calls shared `StopAsync` and may close a Console session (**Q4**). Guard must **not** live in shared `StopAsync`.

**Independent test**: operator force-logout of an Open Console session still succeeds (204) and creates the existing stop bill.

### US7 — Mixed key + operator cookie still refused (P1)

A request with both `X-Api-Key` and a valid operator cookie on `/api/sessions/{id}/stop` for a Console is still 403 (**Q5**). The route is the machine-key entry.

**Independent test**: operator client plus `X-Api-Key` posts console stop → 403.

### US8 — Check order (P1)

Unknown id → `404 not_found`. Then Console guard `403` **before** any `409` state check (`closed`, `manual_settle`, `awaiting_payment`) (**Q6**).

**Independent test**: unknown GUID → 404; Closed / BillOpen / AwaitingPayment / ManualSettle Console → 403, not 409.

### US9 — Existing tests keep money oracles (P1)

Every existing test that used machine-key console stop as **setup** moves to operator `bill/open` without weakening money/invoice assertions (**AC-10**). Tests that **assert** console machine-key stop invert to the 403 outcome.

---

## Functional requirements

- **FR-001 (product decision, Q1)**: Machine-key `POST /api/sessions/{id}/stop` on a Console session MUST return HTTP **403** with JSON `{ error, code, message }` and `code` / `error` = `machine_console_stop_forbidden`. Console play MUST remain stoppable from the operator panel only.
- **FR-002 (Q2)**: The same refusal MUST apply to **Paused** Console sessions.
- **FR-003 (Q3, AC-2)**: A refused attempt MUST have **zero** side effects: `Status`, `EndedAtUtc`, and open segments (`EndUtc` null) unchanged; no `PendingBill` row; **no** audit log row.
- **FR-004 (AC-4)**: Machine-key stop of **PC** sessions MUST stay 200 / `AwaitingPayment` / pending bill / `session.stop` + `internet.auto_on` with `ActorKind="machine-key"`.
- **FR-005 (AC-5)**: Operator `bill/open` / `bill/cancel` / `bill/confirm` MUST stay unchanged. After a refused machine-key console stop, `bill/open` MUST still succeed for Open/Paused consoles.
- **FR-006 (Q4, AC-6)**: Operator `force-logout` on Console MUST stay allowed. Shared `StopAsync` MUST stay unguarded.
- **FR-007 (Q5, AC-7)**: Mixed `X-Api-Key` + operator cookie on `/api/sessions/{id}/stop` for a Console MUST still be 403 `machine_console_stop_forbidden`.
- **FR-008 (Q6, AC-8)**: Order MUST be: `404 not_found` first, then Console guard `403 machine_console_stop_forbidden`, **before** any `409` state check.
- **FR-009 (AC-9)**: Kiosk logout, kiosk grace, kiosk operator-lock, and `DeadPcMonitor` MUST stay unchanged.
- **FR-010 (AC-10)**: Existing tests that used machine-key console stop as setup MUST migrate to `bill/open` without weakening money/invoice assertions. No `Skip=`. No deleted tests without replacement.
- **FR-011 (AC-11)**: Guard MUST live in `SessionService.StopFromMachineKeyAsync`. `SessionsController.Stop` MUST stay a thin delegate. TDD: RED on base for AC-1..AC-3.
- **FR-012 (AC-12)**: Mutants MUST be killed by behavioural tests. Zero source-regex killers.
- **FR-013**: Lane B fence MUST hold: **zero** edits to `openapi.json`, `wwwroot/**`, operator auth/logout, `OperatorBillService.cs`, `KioskControllers.cs`; **zero** migrations.
- **FR-014**: `/api/sessions/{id}/stop` is not an operator path. The 403 `message` MUST be the English `ApiException` message (no invented Persian). Exact English wording is a technical default: `"Console sessions cannot be stopped with the machine key."` Tests MUST assert status + `code`/`error`; message MUST be non-empty English.
- **FR-015**: Guard keys on `StationKind.Console` (product lock is console sessions). `TimedTable` (seeded virtual `buffet-only`) is out of this issue’s product change and MUST keep today’s machine-key stop path.

### Worked examples

1. **Open PS5 1p 14:00–15:00**: machine-key stop → **403** `machine_console_stop_forbidden`; session still `Open`; no bill. Operator `bill/open` at 15:00 → collect **110,000**.
2. **Paused PS5 1p**: start 14:00, pause 14:30, machine-key stop 15:20 → **403**; still `Paused`; live **55,000**.
3. **Unknown id**: `POST /api/sessions/{random}/stop` → **404** `not_found`.
4. **Console already BillOpen**: machine-key stop → **403**, not `409 awaiting_payment` (**Q6**).
5. **PC Normal 14:00–15:00**: machine-key stop → **200**, collect **80,000**, `ActorKind="machine-key"`.
6. **Mixed cookie + key on PS5**: **403**.
7. **Operator force-logout on PS5**: still allowed (**Q4**).

---

## Edge cases

- `Closed` Console on the machine-key path: **403** (guard before `409 closed`) (**Q6**).
- `AwaitingPayment` / `BillOpen` / `ManualSettle` Console: **403**, not the existing 409 (**Q6**).
- PC `Closed` / `AwaitingPayment`: existing 409 unchanged.
- `session_busy` from `FOR UPDATE NOWAIT` may still occur before the row is loaded; that lock is unchanged.
- Refusal MUST NOT call `BeginScope("machine-key")` in a way that writes audit; prefer guard **before** ambient scope and **before** `StopAsync`.
- `bill/open` requires operator auth; machine-key client alone cannot open a console bill. Setup migrations use `CreateOperatorClientAsync()`.
- `bill/open` sets `BillOpen` / Source `console_bill`. Machine-key console stop today sets `AwaitingPayment` / Source `console_stop`. Migrated setup tests MUST keep money asserts; status may become `BillOpen` where the test only needed a frozen console bill.
- Stop response field `pending` is machine-stop specific. Migrated tests MUST read money from the `bill/open` body (`unroundedPayableToman`, `roundingToman`, `collectibleToman`).
- `openapi.json` stays listing only `200` (Lane B fence; Stage 0 Q7 recommend no).
- Guard MUST NOT be `Kind != Pc` (that would also refuse `TimedTable`).

---

## Out of scope

- Lane A Issue #9 / operator logout / expiry / `wwwroot/**` / `openapi.json`
- Making the old `console_stop` bill cancellable (superseded by `t2172s7955`)
- Changing `CreateMachineStopPendingBillAsync` or `OpenConsoleBillAsync`
- Operator `force-logout` behaviour (**Q4**)
- PC machine-key stop (**AC-4**)
- Kiosk close paths (**AC-9**)
- `TimedTable` / buffet-only session policy (**FR-015**)
- Persian copy / UI
- `PackageRemoval*`
- Stage 1 implementation or PR
- Closing Issue #23 (process; not this Stage 1 push)

---

## Clarifications

**LOCKED** 2026-12-23 05:47 Tehran, `ask-52jntg` via بن / صادق `t2172s7955`. **0 open questions.**

- **Final Product Decision (`t2172s7955`, صادق):** Stopping a console session via the machine-key path (`POST /api/sessions/{id}/stop`) is forbidden and must only be possible from the operator panel.
- **Q1:** HTTP `403 Forbidden`, code `machine_console_stop_forbidden`, standard `{error, code, message}` error envelope.
- **Q2:** Yes — `Paused` console sessions are also forbidden via the machine-key path.
- **Q3:** Zero side effects — write NO audit log row for a rejected attempt.
- **Q4:** Operator `force-logout` on consoles remains allowed and untouched.
- **Q5:** A request carrying both `X-Api-Key` and an operator cookie on `/api/sessions/{id}/stop` for a console must still be rejected (`403 machine_console_stop_forbidden`).
- **Q6:** Check order: `404 not_found` first, then console guard (`403 machine_console_stop_forbidden`) BEFORE the `409` state check.

Stage 0 **Q7** (document 4xx in `openapi.json`) is resolved by the Lane B fence: **OFF** `openapi.json`. Stage 0 **Q8** (close Issue #23) is process, not a product ambiguity for this spec.

---

## Success criteria

- **SC-001**: Open and Paused Console machine-key stop → 403 `machine_console_stop_forbidden` with `{error, code, message}`.
- **SC-002**: Refusal leaves session/segments/bills/audit unchanged; operator `bill/open` still works.
- **SC-003**: PC machine-key stop and #14 actor tests stay green.
- **SC-004**: Operator `bill/open` path and console `force-logout` stay green.
- **SC-005**: Mixed key+cookie console stop is 403; 404 precedes 403; 403 precedes 409.
- **SC-006**: Setup tests migrated to `bill/open` with original money asserts; behaviour tests inverted; no Skip/delete.
- **SC-007**: Guard in `StopFromMachineKeyAsync`; thin controller; TDD RED→GREEN; behavioural mutants; fence holds.
