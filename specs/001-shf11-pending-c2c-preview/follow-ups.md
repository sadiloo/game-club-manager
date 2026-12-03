# SHF-11 follow-ups (r3 — not fixed)

## Open — pending wallet top-ups in close preview (بن 07:29 Tehran)

**Context**: QA confirmed the app creates **Pending** wallet card-to-card top-ups (`/api/operator/members/wallet/pending` and related flows). That contradicts the historical spec premise (Q2 / صادق 04:38 «no unapproved wallet top-ups») for *product scenarios*, but the API and pending list remain live.

**Open question (product owner)**: Should shift-close preview show a muted line for pending **wallet** C2C (e.g. «کیف در انتظار تأیید: N»), and if so how should it relate to invoice-only «در انتظار تأیید» (FR-R3)?

**r3 interim**: `pendingWalletTopUps` stays **ignored in UI** (no caption text). `closePreviewMutedCaptionLines` is structured as an ordered line list so a wallet-pending caption can be inserted between invoice-pending and received without rework.

## F5 — (review item)

**Root cause**: Pending/rejected-only cards omitted from API totals but daily report may still list card ids from a different code path; not aligned in this PR scope.

## F6 — ~~(review item)~~ fixed r3 review (N1)

**Resolved**: `resetClosePreviewAfterClose()` from `closeShiftBtn`; jsdom J5 clicks `closeShiftBtn` (r3b harness).

## F8 — (review item)

**Root cause**: Wallet-pending API field still returned; UI ignore-only (Q2 A) leaves API/operator tools without a dedicated empty-state contract test beyond jsdom ignore.

## T3–T6 — deferred test/doc tasks from gate bundle

**Root cause**: Out of r3 scope per بن 07:12; tracked here for a later docs/QA pass.

## QA LOW (r3 review — docs only; no SHF-11 code in this round)

| ID | Finding | Notes |
|----|---------|-------|
| **O1** | C2C without a destination card is accepted | Same as `main`; out of SHF-11 scope |
| **O2** | Unknown destination card id yields **500** | Same as `main`; should be client error, not server fault |
| **O3** | Confirm/reject audit trail is thin | Same as `main` |
| **O4** | Second empty close allowed in working-day mode | Same as `main` |
| **O5** | Close **report** lists destination cards unsorted | Preview/summary uses ordinal sort (F7); report path still unsorted |
| **O6** | Mixed Persian/Latin in card list and post-close caption; «C2C 0» segment reads out of visual order; **«کارتخوان»** vs **«کارت‌خوان»** inconsistent between lines | Suggest wrapping Latin fragments (e.g. `C2C`, card ids) in `<bdi>` for RTL; unify spelling in a later UI pass |

## N7–N10 — r2 review REPORT.md nits (out of scope)

Source: `/workspace/review-notes/shf11-close-preview/r2/REPORT.md` (box gate on `f9fc41f` / `79392da`).

| ID | Finding | Disposition |
|----|---------|-------------|
| **N7** | Spec named-test / suite-delta lines lagged tasks when r3 added net-zero test (#18) | Docs synced in r3b |
| **N8** | In-repo mutant runner `scripts/agent/shf11-mutant-evidence.py` (rewrites prod in place) | Removed in 79392da (N2); evidence stays in Agent Store handoff only |
| **N9** | Jsdom J5 called `resetClosePreviewAfterClose()` directly — close handler not exercised | Fixed r3b: harness loads `closeShiftBtn`; J5 awaits real click |
| **N10** | `pendingWalletTopUps` still returned on preview API; no later-PR removal in this branch | Unchanged baseline at `OperatorShiftCloseService.cs:179,221,720`; wallet-pending list UI out of scope |