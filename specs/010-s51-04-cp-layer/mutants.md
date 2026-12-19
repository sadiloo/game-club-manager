# S51-04 mutant kill proof

## r2 (fix product defects + surviving killers)

Method: inject mutation into product file → run behavioural killer → expect non-zero exit + failing assertion → restore from backup. Working tree clean of mutant residue after run. Runner kept in `/tmp/s51-04-r2-mutants.py` (not committed).

Killers: `s51-04-cp-layer-selftest.mjs` (L), `s51-04-flows-selftest.mjs` (F), Playwright `S51_04_CpLayerHistoryE2eTests` (E).

### Product defects (items 1–2)

| ID | Killer | Mutation (summary) | Result |
| --- | --- | --- | --- |
| DEFECT-ENTER-CLOSE | L | drop `data-cp=close` from Enter cancel path | KILLED ec=1 `Enter on close cancels, no primary` |
| DEFECT-CONFIRM-TIMEOUT-RESOLVE | L | restore `timedOut→return` + `resolve(true)` on then | KILLED ec=1 `late success after timeout does not resolve true` |

### Locked / QA survivors re-proven in r2

| ID | Killer | Result |
| --- | --- | --- |
| M-FOCUS-TRAP | L | KILLED ec=1 `M-FOCUS-TRAP Tab wraps to close` |
| M-SCROLL-LOCK | L | KILLED ec=1 `M-SCROLL-LOCK body locked` |
| M-FOCUS-RESTORE | L | KILLED ec=1 `M-FOCUS-RESTORE` |
| M-TOAST-LIFETIME | L | KILLED ec=1 `M-TOAST-LIFETIME success gone` |
| M-F4-ORDER-ROW | F | KILLED ec=1 `M-F4-FILTER got C,B` (order/name) |
| M-F4-FAULT-SYNC | F | KILLED ec=1 `M-F4-FAULT-SYNC out` |
| QA-M-01-F4-FAULT-HIDDEN | F | KILLED ec=1 `QA-M-01-F4-FAULT-HIDDEN no checkbox` |
| M-F4-SESSION-ERROR | F | KILLED ec=1 (shared `finally refreshGrid` path) |
| M-CONF-COPY | F | KILLED ec=1 `M-CONF-COPY cancel title` |
| M-CONF-ROUTE | F | KILLED ec=1 `M-CONF-ROUTE cancelBill` |
| M-CONF-SUCCESS-REFRESH | F | KILLED ec=1 `M-CONF-SUCCESS-REFRESH cancelBill grid` |
| M-CANCEL-SENDS | F | KILLED ec=1 `M-CANCEL-SENDS forceLogout zero requests` |
| M-REJ-GUARD-KEPT | F | KILLED ec=1 `M-REJ-GUARD-KEPT AbortSignal passed to fetch` |
| M-REJ-TIMEOUT-LAYER | F | KILLED ec=1 `M-REJ-TIMEOUT-LAYER` |
| M-HIST-BUSY-BACK | E busy | KILLED ec=1 (pre marker after error+Back) |
| M-HIST-BACK-LEAVE | E hist | KILLED ec=1 |
| M-HIST-FLAG-RACE | E button-close | KILLED ec=1 (timeout waiting `#base` when drop skips `history.back`) |
| M-HIST-DEAD-ENTRY | E dead-entry | KILLED ec=1 |
| M-HIST-CYCLES | E five-cycle | KILLED ec=1 |
| M-PAIR-HISTORY | E pairing | KILLED ec=1 |
| M-TOAST-POSITION | E desktop toast | KILLED ec=1 |
| M-OVERFLOW-390 | E overflow | KILLED ec=1 `M-OVERFLOW-390 title width` |

**r2 count:** 2 defects + 22 locked/QA = **24/24 killed**. Survivors after revert: **0**.

Log: `/tmp/s51-04-r2-mutant-kills.log`, summary `/tmp/s51-04-r2-mutant-summary.txt`.

---

## r1 baseline (83/83 app-code — prior claim)

Source lock: `uploads/mutants.md` sha256 `4540a38cb9306eff0fdb6c0de5a4092859748f788530e02588d5cd5dfc35682c`

| ID | Killer | Result |
| --- | --- | --- |
| M-BP-600 | E breakpoint | KILLED |
| M-BP-SHEET-ALL | E breakpoint | KILLED |
| M-OVERFLOW-390 | E overflow | KILLED (re-proven r2) |
| M-RTL-PRIMARY-SIDE | E overflow | KILLED |
| M-XSS-TEXT | L | KILLED |
| M-KEY-LISTENER-STACK | L (addEventListener count) | KILLED |
| M-ESC-NOOP | L | KILLED |
| M-ENTER-DANGER-CONFIRMS | L | KILLED |
| M-ENTER-FIELD-SUBMIT | L | KILLED |
| M-FOCUS-DANGER-PRIMARY | L | KILLED |
| M-FOCUS-ALERT-OK | L | KILLED |
| M-FOCUS-TRAP | E overflow / L | KILLED (re-proven r2 L) |
| M-FOCUS-RESTORE | L | KILLED (re-proven r2) |
| M-CANCEL-SENDS | F | KILLED (re-proven r2) |
| M-SCRIM-NOCLOSE | L | KILLED |
| M-SCROLL-LOCK | E / L | KILLED (re-proven r2 L) |
| M-BUSY-DOUBLE | L | KILLED |
| M-BUSY-CLOSE-PATHS | L (Esc/close while busy) | KILLED |
| M-BUSY-ARIA | L | KILLED |
| M-BUSY-TIMEOUT | L | KILLED |
| M-ERR-IN-LAYER | L / F | KILLED |
| M-ERR-ENGLISH | L | KILLED |
| M-ERR-PERSIAN-PASS | L | KILLED |
| M-ERR-STAY-OPEN | L | KILLED |
| M-ONE-LAYER-QUEUE | L | KILLED |
| M-HIST-PUSH | E hist | KILLED |
| M-HIST-BACK-LEAVE | E hist | KILLED (re-proven r2) |
| M-HIST-DEAD-ENTRY | E button-close | KILLED (re-proven r2) |
| M-HIST-FLAG-RACE | E button-close | KILLED (re-proven r2) |
| M-HIST-BUSY-BACK | E busy | KILLED (re-proven r2) |
| M-HIST-CYCLES | E hist | KILLED (re-proven r2) |
| M-HIST-QUEUE-HANDOFF | E queue | KILLED |
| M-HIST-RELOAD-REOPEN | E reload | KILLED |
| M-HIST-FORWARD-REOPEN | E hist | KILLED |
| M-TOAST-HISTORY | L | KILLED |
| M-MONEY-GROUPING | H | KILLED |
| M-MONEY-DIGITS | H | KILLED |
| M-MONEY-LEADING-ZERO | H | KILLED |
| M-MONEY-15 | H | KILLED |
| M-MONEY-REASON | H | KILLED |
| M-MONEY-ZERO-POSITIVE | H | KILLED |
| M-INT-LEADING-ZERO | H | KILLED |
| M-INT-SEPARATOR | H | KILLED |
| M-JALALI-LEAP | H | KILLED |
| M-JALALI-ESFAND | H | KILLED |
| M-F4-PROMPT | E F4 | KILLED |
| M-F4-WARNING | F | KILLED |
| M-F4-FILTER-FREE | F | KILLED |
| M-F4-FILTER-KIND | F | KILLED |
| M-F4-FILTER-NULLKIND | F | KILLED |
| M-F4-FILTER-SELF | F | KILLED |
| M-F4-ORDER-ROW | F | KILLED (re-proven r2) |
| M-F4-PRESELECT | F | KILLED |
| M-F4-EMPTY-STATE | F | KILLED |
| M-F4-FAULT-SYNC | F | KILLED (re-proven r2) |
| M-F4-PAYLOAD | F | KILLED |
| M-F4-SUCCESS | F | KILLED |
| M-F4-TARGET-ERROR | F | KILLED |
| M-F4-SESSION-ERROR | F | KILLED (re-proven r2) |
| M-CONF-MISSING ×5 (cancel/force/del/c2c/wallet) | F | KILLED (5) |
| M-CONF-COPY | F | KILLED (re-proven r2) |
| M-CONF-NAME | F | KILLED |
| M-CONF-ROUTE | F | KILLED (re-proven r2) |
| M-DEL-ID | F | KILLED |
| M-CONF-CANCEL-STATE | F | KILLED |
| M-CONF-SUCCESS-REFRESH | F | KILLED (re-proven r2) |
| M-REJ-CONFIRM-FIRST | F | KILLED |
| M-REJ-GUARD-KEPT | F | KILLED (re-proven r2) |
| M-REJ-TIMEOUT-LAYER | F | KILLED (re-proven r2) |
| M-CONF-NOT-ADDED | F | KILLED |
| M-PAIR-ERROR-LINE | F | KILLED |
| M-PAIR-CONTENT | F | KILLED |
| M-PAIR-STAYS | L | KILLED |
| M-PAIR-FAIL | F | KILLED |
| M-PAIR-HISTORY | E hist | KILLED (re-proven r2) |
| M-TOAST-LIFETIME | L | KILLED (re-proven r2) |
| M-TOAST-REPLACE | L | KILLED |
| M-TOAST-A11Y-SAFE | L | KILLED |
| M-TOAST-POSITION | E overflow | KILLED (re-proven r2 desktop) |

**r1 count:** 79 rows + M-CONF-MISSING×5 − 4 already in rows = **83 instances** (prior run).  
r2 re-proved the review/QA survivors with stronger killers; product file after r2 holds only the two intentional fixes.
