# Tasks: Hide void invoice button from Operator (Issue #27)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/operator-hide-void-button`  
**Status**: Stage 2 — tasks written; **STOP before implement**.  
**Rule**: **FULL gate**. TDD — **RED tests first** (AC-2 red on base), then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. Zero regex/source-text proofs. Zero invented Persian. Zero Lane 2 overlap. Stage 2 push of specs only; **no PR**.

Cover **AC-1..AC-17**, reachable **MI-1..MI-7 / MI-9..MI-11 / MI-13**; record **MI-8 / MI-12** unreachable (OC-1 = A / OC-2 = A).

**Do not start Phase 1+ until** explicit `APPROVED: implement 046-operator-hide-void-button` from parent after review. This Stage 2 agent must **not** write that token.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement 046-operator-hide-void-button` (parent GO) before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / criteria §5; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + `@Ui/Ux` ruling + **OC-1..OC-5** still hold; criteria sha256 `ec077e10e5e5da4c4108735f3775c90b933c3268167f78f13c6bc5f2a8bd98ef` unchanged
- [ ] T003 [P] Confirm base SHA `5cd9cb1d5acc8611261c8ee66cab853b920e9a80` ancestry; ground-truth pins still match (`index.html:436` no hidden; `app.js:1008` / `:3854` / `:1981–2009`; `OperatorBillService.cs:1591–1594`)
- [ ] T004 [P] Confirm fence will never include Lane 2 paths, `Operator/**`, `Controllers/**`, `cp-layer.js`, `.github/workflows/**`, Kiosk/Shell/installer

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED tests (no product green yet)

**Harness**: New jsdom selftest modelled on `s51-06-bill-flows-selftest.mjs` (real `index.html` / `app.js` / `cp-layer.js`). Login via real `#loginBtn` with mocked per-role responses. Visibility = `classList.contains("hidden")` **and** computed `display === "none"` (or equivalent). Playwright E2E may land in Phase 1 or immediately after Phase 2 start, but jsdom AC-2 MUST be RED on base first.

**Files**:
- `tests/GameClub.Server.Tests/Scripts/void-role-visibility-selftest.mjs` (NEW)
- `tests/GameClub.Server.Tests/VoidRoleVisibilityJsTests.cs` (NEW; name may vary)
- `tests/GameClub.Server.Tests/VoidRoleVisibilityE2eTests.cs` (NEW; name may vary)

### US1 — Default / Operator hidden + no void path

- [ ] T1.1 [US1] **AC-1**: Fresh boot, before login — `#voidInvoiceBtn` has `hidden` + not visible (expect **RED on base** — markup lacks `hidden`) (**MI-1**)
- [ ] T1.2 [US1] **AC-2**: Login as Operator (`role: "Operator"`) — Void hidden; stays hidden after `#loadInvoiceBtn` (**MI-2**, **MI-4**, **MI-9**) — **must be RED on base** (Void currently visible after login)
- [ ] T1.3 [P] [US1] **AC-3**: Operator session — real click on Void opens no `cpForm` void sheet; **0** `POST …/void` (**MI-10**)

### US2 — Manager / Owner visible + working

- [ ] T1.4 [US2] **AC-4**: Login as Manager — Void visible; click → existing sheet; submit trimmed reason → one POST `/api/operator/invoices/{n}/void`; `#invoiceDetail` = `باطل شد.` (**MI-6**)
- [ ] T1.5 [P] [US2] **AC-5**: Login as Owner — same visibility + working path (**MI-3**)
- [ ] T1.6 [P] [US2] **AC-9**: For every role, `#voidInvoiceBtn.textContent` is exactly `باطل (مدیر)`; sheet title/body/labels unchanged (**MI-11**)

### US3 — Transitions, allow-list, non-regression baselines

- [ ] T1.7 [US3] **AC-6**: Boot+Manager → visible; new boot+Operator → hidden; boot+Operator → hidden; new boot+Manager/Owner → visible (**MI-7**)
- [ ] T1.8 [P] [US3] **AC-7 / AC-8**: Unauthenticated fresh boot → Void hidden (reload semantics; OC-1 = A)
- [ ] T1.9 [P] [US3] **AC-10**: After helper with `currentRole` set to `""`, `"manager"`, `"Admin"`, `undefined` — Void hidden (**MI-5**)
- [ ] T1.10 [P] [US3] **AC-14**: Visibility update adds 0 network requests (request log delta excluding login's own calls)
- [ ] T1.11 [P] [US3] **AC-13 baseline**: Run existing `s51-06-bill-flows-selftest` F6 unmodified — still green on base (do not edit F6)
- [ ] T1.12 [P] [US3] **AC-11 baseline**: Confirm `s3_scenario_14_invoice_permissions_and_void` present and green; do not edit
- [ ] T1.13 [P] [US3] Playwright skeleton: Operator/Manager/Owner computed visibility + Operator 0 void POST; reload→hidden (may RED on Operator visibility until Phase 2)

**Checkpoint**: Phase 1 tests exist; **AC-2 fails for the right reason on base** (Void visible to Operator). No Skip. No product green yet. T1.1 also RED on base (no default `hidden`).

---

## Phase 2 — GREEN product (allow-list only)

**Allow-list**: `index.html`, `app.js` only (plus the new test files from Phase 1).

- [ ] P2.1 In `index.html`, add `class="hidden"` to `#voidInvoiceBtn`; keep text exactly `باطل (مدیر)` (**AC-1**, **AC-9**)
- [ ] P2.2 In `app.js`, add shared helper `refreshVoidForRole()` (name may vary): `classList.toggle("hidden", !(currentRole === "Manager" || currentRole === "Owner"))` (**OC-3 = A**, **AC-10**)
- [ ] P2.3 Call helper from login handler next to `#managerPanel` toggle (`~:1008`) after `currentRole` is set
- [ ] P2.4 Call helper from `refreshCafeSettingsUi()` after `isMgr` is known (`~:3854`)
- [ ] P2.5 Confirm `voidInvoiceBtn.onclick` body is **byte-identical** to base (**OC-2 = A**, **AC-13**)
- [ ] P2.6 Confirm `OperatorBillService.cs:1591–1594` and `OperatorControllers.cs:392–396` untouched (**AC-11**)
- [ ] P2.7 All T1.1–T1.10 + T1.13 green; T1.11 F6 still green unmodified; T1.12 scenario 14 still green unmodified
- [ ] P2.8 **AC-15**: Spot-check `#managerPanel` / `#cafeSettings` / `#reportsPanel` (and users/kioskpw/pll) still role-gate as on base — existing E2Es / selftests green
- [ ] P2.9 `scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj` + targeted `scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "<new+F6+scenario14>"` green
- [ ] P2.10 Diff fence check: only Stage 3 allow-list + specs; CRLF=0; trailing LF; no new `Skip=`

**Checkpoint**: AC-1..AC-15 green through real shipped UI; server/handler/F6 untouched.

---

## Phase 3 — Mutants (reachable MI-*)

Apply one at a time on Stage 3 head; named RED behavioural test; restore; `git status --short` clean.

- [ ] V1 **MI-1** Drop default `hidden` from markup → RED on T1.1 → restore → GREEN
- [ ] V2 **MI-2** Invert role check → RED on T1.2 and/or T1.4 → restore → GREEN
- [ ] V3 **MI-3** Drop Owner from allow-list → RED on T1.5 → restore → GREEN
- [ ] V4 **MI-4** Always-visible / weak show-after-login → RED on T1.2 / T1.3 → restore → GREEN
- [ ] V5 **MI-5** Deny-list (only hide Operator) → RED on T1.9 → restore → GREEN
- [ ] V6 **MI-6** Never call helper after login → RED on T1.4 / T1.5 → restore → GREEN
- [ ] V7 **MI-7** One-way remove-`hidden` only → RED on T1.7 (Manager→Operator) → restore → GREEN
- [ ] V8 **MI-8** — **UNREACHABLE** (OC-1 = A): record in mutant log / analyze; covered by AC-7 reload
- [ ] V9 **MI-9** Force-show on invoice load → RED on T1.2 after-load → restore → GREEN
- [ ] V10 **MI-10** `disabled` / opacity / visibility instead of `hidden` → RED on T1.2/T1.3 computed visibility → restore → GREEN
- [ ] V11 **MI-11** Change label text → RED on T1.6 → restore → GREEN
- [ ] V12 **MI-12** — **UNREACHABLE** (OC-2 = A): record; no handler guard to invert
- [ ] V13 **MI-13** Confirm only: do **not** mutate server in this lane; re-run scenario 14 green (**AC-11**). If a temporary local weaken is used for demo, restore immediately and never commit
- [ ] V14 Record kill evidence for all reachable MIs; full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

**Checkpoint**: All reachable MIs killed behaviourally; MI-8/MI-12 documented unreachable; no regex proofs.

---

## Phase 4 — Polish / CI gate

- [ ] T3.1 [P] Confirm helper is shared (login + `refreshCafeSettingsUi`); no duplicate diverging inline checks
- [ ] T3.2 [P] Confirm zero Lane 2 overlap; zero `Operator/**` / `Controllers/**` / `cp-layer.js` / workflows
- [ ] T3.3 [P] Confirm zero invented Persian; label exact; F6 + scenario 14 unmodified
- [ ] T3.4 [P] Confirm no new `Skip=`; CRLF=0; no source-regex AC proofs
- [ ] T3.5 **AC-16**: Exact-SHA `ci.yml` all jobs green on the Stage 3 PR HEAD (merge gate)
- [ ] T3.6 **AC-17**: Final `git diff --name-only <base>...HEAD` ⊆ Stage 3 allow-list + specs
- [ ] T3.7 Stop before merge until parent GO; do not write implement approval token yourself

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN); **AC-2 red on base is mandatory**.
- P2.1–P2.4 before P2.7.
- Phase 3 mutants only after green.
- Playwright (T1.13) may complete alongside Phase 2 if factory/boot order requires a green UI, but jsdom AC-2 RED must be demonstrated first.
- T1.3 / T1.5 / T1.6 / T1.8–T1.12 marked [P] where independent.

## Implementation strategy

1. Gate → RED Operator-visibility tests (AC-2 / AC-1 red on base).
2. GREEN default-`hidden` + shared helper at two call sites; handler/server untouched.
3. Kill reachable MI-*; record MI-8/MI-12 unreachable; full test run; exact-SHA CI; wait for PR GO.
