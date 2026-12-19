# Tasks: S51-16 Operator panel «کاربران» (users unlock / Track P)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + clarify Q1–Q4 + T1–T7 + PC-1–PC-6 locked (**بن** / **Ui/Ux**, 2026-12-19 22:21 Tehran, `ask-rbsw2v`)  
**Branch**: `cursor/s51-16-panel-users-unlock`  
**Status**: Stage 3 implemented locally — 22/22 mutants killed; **no push / no PR** until GO.  
**Rule**: TDD — **RED tests first**, then GREEN `app.js` + `index.html` CSS only. **Zero** `cp-layer.js` (**T5 A**). **Zero** C# product / EF / CI / `package*.json`. Zero invented Persian. Zero push / PR this stage. Playwright only in **new** `S51_16_UsersUnlockPanelE2eTests.cs` (**T6 A**).

---

## Phase 0 — Gate (before any product edit)

- [x] T000 Confirm `APPROVED: implement specs/017-s51-16-panel-users-unlock` + review-locked mutant list present
- [x] T001 [P] Re-read allow-list / forbidden list in `plan.md`; confirm working tree has no accidental `src/**` or `tests/**` edits from Stage 1–2
- [x] T002 [P] Confirm Q1–Q4 + T1–T7 A + PC-1–PC-6 still match `spec.md` § Clarifications (`ask-rbsw2v`)

---

## Phase 1 — RED tests (no product green yet)

### T1 jsdom selftests — `Scripts/s51-16-users-selftest.mjs` (+ optional split files) + `S51_16_UsersJsTests.cs`

Harness loads `index.html` CSS + instrumented `app.js` (existing `cp-layer.js` unchanged for panel boot if required). Assert fetch spies / AbortController / timers. Expect RED until Phase 2.

- [x] T1.1 [P] [US1] Login stores `currentUserId` / `currentUsername` in memory only (never storage) (C2)
- [x] T1.2 [P] [US1] Manager/Owner: `usersRefreshForRole` mounts `#usersAdminSection` immediately after `#kioskPasswordsSection` (else PLL / append fallback); one GET; title/body/refresh locked copy (C2, Q2, T1 A, PC-1, PC-6)
- [x] T1.3 [P] [US1] Operator: no section + 0 `GET /api/operator/users`; tick timer cleared (C2, T7 A)
- [x] T1.4 [P] [US1] Same-role re-refresh does not duplicate initial GET (C2)
- [x] T1.5 [P] [US1] GET loading shows `در حال خواندن…`; offline → PC-5 offline + `تلاش دوباره`; other HTTP → readFail + retry; 403 → roleForbidden, **no** retry (C3, PC-5, T4 A)
- [x] T1.6 [P] [US1] Rows: username/role via textContent; badges `قفل‌شده`/`فعال`; remaining uses exact `pllFmtRemaining` Latin (C3, PC-2, T3 A)
- [x] T1.7 [US2] Unlock button only when locked UI && `id !== currentUserId`; label `باز کردن قفل` (C4, §5.10)
- [x] T1.8 [US2] Per-row busy; double unlock → 1 POST; other rows interactive (C4)
- [x] T1.9 [US1] POST 204 → row unlocked silent (no toast / no success sentence); `#error` empty (C4, T2 A, T4 A)
- [x] T1.10 [US2] `403 self_unlock_forbidden` → PC-4 inline; never English; never `#error` (C4, PC-4)
- [x] T1.11 [US2] Unlock timeout → `cp.err.timeout` text; offline → PC-5 offline; 404/500 → generic; button re-enabled (C4, T4 A)
- [x] T1.12 [US3] 1s tick updates remaining; at ≤0 local unlock UI **without** GET; never negative (C3, T7 A)
- [x] T1.13 [P] [US4] With PLL + kioskpw present, DOM order PLL → kioskpw → users; users destroy does not remove siblings (MI-09)
- [x] T1.14 [P] XSS: username / server message `<img onerror=...>` rendered via textContent only (C5)
- [x] T1.15 [P] `suppressError`: handled GET/POST failures leave `#error` empty (T4 A)

### T2 Playwright E2E — `S51_16_UsersUnlockPanelE2eTests.cs` only (T6 A)

- [x] T2.1 [US1] Manager (Owner optional) sees «کاربران», locked user + remaining, unlock via «باز کردن قفل», reload confirms unlocked (C10)
- [x] T2.2 [US2] Self-row never exposes unlock; `self_unlock_forbidden` UI path shows PC-4 if exercised (C10)
- [x] T2.3 [US1] Operator login: zero `#usersAdminSection`; network 0 GET `/api/operator/users` (C10)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No silent skip. `OperatorPanelE2eTests.cs` untouched.

---

## Phase 2 — GREEN product (allow-list only)

### P1 `index.html` CSS

- [x] P1.1 Scoped `.users-*` styles: section, header, muted body, loading/spinner, Danger inline, row layout (390 wrap, no overflow), badges locked/active, unlock ≥44×44, remaining, busy disabled
- [x] P1.2 Confirm **no** Create User chrome; **no** chip row; **no** `content:` Persian

### P2 `app.js` — identity + lifecycle + transport

- [x] P2.1 Add `currentUserId` / `currentUsername`; set on login; never storage (C2)
- [x] P2.2 `USERS_COPY` constants = locked Persian table only
- [x] P2.3 `usersIsMgrRole` / `usersInsertSection` / `usersEnsureUi` / `usersDestroyUi` / `usersRefreshForRole` / `usersShowForbidden` (Q2, T1 A, C2)
- [x] P2.4 `usersTimeoutMs` / `usersWithTimeout` / `usersApi` (`suppressError: true`, signal) (T4 A)
- [x] P2.5 `usersClassifyGetError` / `usersClassifyUnlockError` (PC-4, PC-5, timeout/generic)
- [x] P2.6 Hook `usersRefreshForRole` **after** `kioskpwRefreshForRole` at login + `refreshCafeSettingsUi`

### P3 `app.js` — list, tick, unlock

- [x] P3.1 `usersLoadList` loading / error / retry / render (C3)
- [x] P3.2 `usersRenderList` / badges / roles / remaining / unlock gating / a11y (C3–C5)
- [x] P3.3 `usersStartTick` / `usersStopTick` / `usersTickCountdowns` / `usersRemainingSec` (T7 A, T3 A via `pllFmtRemaining`)
- [x] P3.4 `usersUnlock` per-row busy + POST + silent 204 + error mapping (C4, T2 A, T4 A)
- [x] P3.5 Safe text helpers only — audit zero dynamic `innerHTML` in users paths (C5)
- [x] P3.6 Destroy clears timers + aborts; no PLL/kioskpw symbol edits beyond hook order

### P4 Tests green

- [x] P4.1 All `s51-16-*.mjs` green via `NodeScriptRunner`
- [x] P4.2 Prior `s51-02` / `s51-04-*` … / `s51-17` / panel-login-lock selftests green
- [x] P4.3 Playwright `S51_16_UsersUnlockPanelE2eTests` green (Linux CI Chromium path)
- [x] P4.4 `dotnet build tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj` — 0 warnings / 0 errors (C10)
- [x] P4.5 Diff allow-list check: only `app.js` + `index.html` + new tests + specs; **no** `cp-layer.js`, **no** `src/**/*.cs`, **no** `OperatorPanelE2eTests.cs`, **no** `package*.json`

**Checkpoint**: Phase 1 killers green; allow-list-only diff.

---

## Phase 3 — Full verification + mutant kill

- [x] V1 `scripts/agent/build.sh` relevant projects / Release as CI would
- [x] V2 Targeted: `s51-16` jsdom + Playwright filter for `S51_16_UsersUnlockPanelE2eTests`
- [x] V3 Full: `scripts/agent/test.sh all` (net10.0) once at end
- [x] V4 Empirically apply each **review-locked** mutant → killer RED → restore; record when Stage 3 runs
- [x] V5 Behavioural mutant self-enumeration: walk every `users*` function / CSS behaviour in `app.js` + `index.html` against MI-01..MI-09 + plan candidates; confirm each locked mutant has a killer
- [x] V6 LF hygiene on touched files; local commit; **no push** until develop/GO says so

---

## Mutant → killer map (fill after review locks IDs)

| Locked mutant | Killer |
| --- | --- |
| M-01..M-06 | T1.1–T1.4 / T1.13 (role/lifecycle) |
| M-07..M-15 | T1.5–T1.6 / T1.12 (list/tick) |
| M-16..M-21 | T1.7–T1.11 (unlock) |
| M-22 | T1.14 (XSS textContent) |
| Evidence | `/tmp/s51-16-mutant-matrix.md` (22/22 KILLED) |

---

## Task count summary

| Phase | Count (checkbox items) |
| --- | --- |
| Phase 0 | 3 |
| Phase 1 jsdom T1.* | 15 |
| Phase 1 Playwright T2.* | 3 |
| Phase 2 P1–P4 | 2 + 6 + 6 + 5 = 19 |
| Phase 3 V* | 6 |
| **Total** | **46** |

---

## `/speckit.analyze` checklist (Stage 2 — see [analyze.md](./analyze.md))

| Check | Result |
| --- | --- |
| C1–C5 + C10–C11 still intact; Q1–Q4 + T/PC only fill slots | PASS |
| T1 A ↔ dynamic ensure/destroy ↔ T1.2 / P2.3 | PASS |
| T2 A ↔ silent 204 ↔ T1.9 / P3.4 | PASS |
| T3 A ↔ exact `pllFmtRemaining` ↔ T1.6 / P3.3 | PASS |
| T4 A ↔ suppressError + AbortController ↔ T1.5 / T1.11 / P2.4 | PASS |
| T5 A ↔ zero `cp-layer.js` ↔ P4.5 | PASS |
| T6 A ↔ new E2E file only ↔ T2.* | PASS |
| T7 A ↔ 1s tick / ≤0 no GET ↔ T1.12 / P3.3 | PASS |
| PC-1..PC-6 locked strings only | PASS |
| §5.10 unlock + §5.7 silent success | PASS |
| Server endpoints read-only; zero C# product | PASS |
| Blockers / contradictions | **0** (see analyze.md) |

---

## Stop

**HARD STOP.** Do not implement. Do not push. Do not open a PR.
