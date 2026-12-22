# Follow-ups — Hide void invoice button from Operator (Issue #27)

Out-of-scope items from Stage 1 criteria §1e and locked OC choices. **Not enforceable by this feature's Stage 3 PR.**

## FU-1 — Full audit of other Manager-only controls

**Status on `5cd9cb1d`:** Quick scan found no other ungated Manager-only button inside `#invoicePanel`. `#loadInvoiceBtn` is intentionally allowed for Operators (`GET` invoice returns `readOnly`). `#managerPanel`, `#cafeSettings`, and `#reportsPanel` are already default-hidden and toggled on login.

**Action (future issue):** A full audit of the operator panel for other Manager-only controls that lack the `#managerPanel` / `refreshCafeSettingsUi()` pattern is **not** part of Issue #27.

## FU-2 — Panel logout / session restore (OC-1 = B rejected)

**Status:** The panel has no logout control, no `/api/operator/auth/logout`, and no `/me` session-restore path. Re-login as a different role requires a page reload.

**OC-1 = A (locked):** Do **not** add a panel logout feature in this issue. AC-6 / AC-7 are proven via reload + login.

**Action (future issue):** If product wants an explicit panel logout, that needs its own `@Ui/Ux` ruling and a separate spec.

## FU-3 — JS defensive guard in void handler (OC-2 = B rejected)

**Status:** Void click handler has no role check; server 403 is the defense in depth.

**OC-2 = A (locked):** Visibility gating only; keep handler unchanged so `s51-06` F6 stays intact.

**Action (future issue):** A client-side early-return in the handler would be a separate change and would require AC-13 / F6 updates.

## Lane 2 pointer

Issue #80 (`specs/045-guard-restart-tamper-seam/**`, `tests/GameClub.Kiosk.Windows.IntegrationTests/Guard/**`) is a parallel lane. This feature shares **0** paths with it. No follow-up required beyond keeping the fence.
