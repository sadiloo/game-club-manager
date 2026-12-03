# /speckit.clarify output (spec only)

**Target**: `spec.md` sha256 `3b7a3e4640187928b0d37557390a8cbf97c01bdf1411959cebf31a12196d253b`  
**Run**: 2026-12-03 (owner standing rule, 04:40 Asia/Tehran)  
**Status**: **Resolved** — بن rulings 2026-12-03 04:55 Asia/Tehran encoded in `spec.md` §Clarifications. Historical questions below.

---

## 1. Step-2 `PUT` 204 — field reset scope

**Spec reference**: line **95** (User Story 3 acceptance scenario 4); related **FR-005** line **121**.

**Question**: After a successful `PUT` (204) for one role section (manager or operator), which fields clear?

| Option | Description |
|--------|-------------|
| **A** | Clear only that section (old/new/repeat for that role); leave the other section unchanged; refresh that section’s badge/button. |
| **B** | Clear both sections entirely and re-fetch `GET` status for both badges. |
| **C** | Clear new/repeat for that section only; leave old-password field as-is until dialog close (even after success). |

---

## 2. Server unreachable vs HTTP error during step 2

**Spec reference**: lines **109** (Edge cases), **121** (FR-005).

**Question**: When step 2 `GET` or `PUT` fails because the counter app knows the server is **stopped** (tray state not `running`) versus a **network/HTTP error** while the server was thought running, which user-facing text applies?

| Option | Description |
|--------|-------------|
| **A** | Stopped: block opening the dialog (tray item disabled only); if state flips mid-dialog, use `kioskpw.err.offline` everywhere. |
| **B** | Stopped mid-dialog: `kioskpw.err.offline`; transient TCP/HTTP failure: brief “network” wording from Ui/Ux 6.3 (`kioskpw.err.generic` or dedicated network key if bound in v2.7.1). |
| **C** | Always `kioskpw.err.offline` for any failure to reach loopback during step 2. |

---

## 3. Owner changing a password — `oldPassword` on the wire

**Spec reference**: lines **130–132** (old-password visibility table); **FR-003** line **119**.

**Question**: For an **Owner** on step 2 when the role row **already exists**, what does the client send on `PUT`?

| Option | Description |
|--------|-------------|
| **A** | Omit `oldPassword` from JSON entirely (field hidden). |
| **B** | Omit `oldPassword`; if the user typed something before role was known, discard and never send. |
| **C** | Send optional `oldPassword` if non-empty; server ignores per bypass (field remains hidden). |

---

## 4. Mixed first-time / already-set roles on one step-2 screen

**Spec reference**: lines **127–132** (visibility table); **FR-003** line **119**.

**Question**: Manager on step 2 when `GET` shows **managerSet=true** and **operatorSet=false**, the old-password field for the operator section should:

| Option | Description |
|--------|-------------|
| **A** | Stay hidden for operator; shown only for manager section. |
| **B** | Hidden for any role with `*Set=false` and shown per role independently (manager shown, operator hidden). |
| **C** | Same as A; client runs validation per section independently with no cross-section old field. |

*(Options A and C may collapse to one owner answer — listed for explicit confirmation.)*

---

## 5. AC-6 scope diff base revision

**Spec reference**: line **152** (AC-6).

**Question**: For the scope guard, which git comparison base should AC-6 use?

| Option | Description |
|--------|-------------|
| **A** | `8c188639a340530af7aeb06aa47bce0a35dc2eed` only (main pin in spec header). |
| **B** | Merge-base of implement branch with `8c188639` at handoff time. |
| **C** | Single squashed handoff commit’s parent must equal `8c188639` (tree diff vs that parent). |

---

**Question count**: **5**