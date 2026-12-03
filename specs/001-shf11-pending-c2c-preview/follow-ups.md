# SHF-11 follow-ups (r3 — not fixed)

## Open — pending wallet top-ups in close preview (بن 07:29 Tehran)

**Context**: QA confirmed the app creates **Pending** wallet card-to-card top-ups (`/api/operator/members/wallet/pending` and related flows). That contradicts the historical spec premise (Q2 / صادق 04:38 «no unapproved wallet top-ups») for *product scenarios*, but the API and pending list remain live.

**Open question (product owner)**: Should shift-close preview show a muted line for pending **wallet** C2C (e.g. «کیف در انتظار تأیید: N»), and if so how should it relate to invoice-only «در انتظار تأیید» (FR-R3)?

**r3 interim**: `pendingWalletTopUps` stays **ignored in UI** (no caption text). `closePreviewMutedCaptionLines` is structured as an ordered line list so a wallet-pending caption can be inserted between invoice-pending and received without rework.

## F5 — (review item)

**Root cause**: Pending/rejected-only cards omitted from API totals but daily report may still list card ids from a different code path; not aligned in this PR scope.

## F6 — (review item)

**Root cause**: Close handler still clears `closePreviewSummary` via `textContent = ""` instead of delegating to `refreshClosePreviewSummary()` on null meta (two clearing paths).

## F8 — (review item)

**Root cause**: Wallet-pending API field still returned; UI ignore-only (Q2 A) leaves API/operator tools without a dedicated empty-state contract test beyond jsdom ignore.

## T3–T6 — deferred test/doc tasks from gate bundle

**Root cause**: Out of r3 scope per بن 07:12; tracked here for a later docs/QA pass.