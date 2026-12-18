# S51-04 mutant kill proof (83/83 app-code)

Source lock: `uploads/mutants.md` sha256 `4540a38cb9306eff0fdb6c0de5a4092859748f788530e02588d5cd5dfc35682c`  
Method: inject mutation into allow-listed product file → run behavioural killer → expect fail → `git`/backup revert. Working tree clean after run.

Killers: `s51-04-helpers-selftest.mjs` (H), `s51-04-cp-layer-selftest.mjs` (L), `s51-04-flows-selftest.mjs` (F), Playwright `S51_04_CpLayerHistoryE2eTests` (E).

| ID | Killer | Result |
| --- | --- | --- |
| M-BP-600 | E breakpoint | KILLED |
| M-BP-SHEET-ALL | E breakpoint | KILLED |
| M-OVERFLOW-390 | E overflow | KILLED |
| M-RTL-PRIMARY-SIDE | E overflow | KILLED |
| M-XSS-TEXT | L | KILLED |
| M-KEY-LISTENER-STACK | L (addEventListener count) | KILLED |
| M-ESC-NOOP | L | KILLED |
| M-ENTER-DANGER-CONFIRMS | L | KILLED |
| M-ENTER-FIELD-SUBMIT | L | KILLED |
| M-FOCUS-DANGER-PRIMARY | L | KILLED |
| M-FOCUS-ALERT-OK | L | KILLED |
| M-FOCUS-TRAP | E overflow / L | KILLED |
| M-FOCUS-RESTORE | L | KILLED |
| M-CANCEL-SENDS | F | KILLED |
| M-SCRIM-NOCLOSE | L | KILLED |
| M-SCROLL-LOCK | E / L | KILLED |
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
| M-HIST-BACK-LEAVE | E hist | KILLED |
| M-HIST-DEAD-ENTRY | E button-close | KILLED |
| M-HIST-FLAG-RACE | E button-close | KILLED |
| M-HIST-BUSY-BACK | E busy | KILLED |
| M-HIST-CYCLES | E hist | KILLED |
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
| M-F4-ORDER-ROW | F | KILLED |
| M-F4-PRESELECT | F | KILLED |
| M-F4-EMPTY-STATE | F | KILLED |
| M-F4-FAULT-SYNC | F | KILLED |
| M-F4-PAYLOAD | F | KILLED |
| M-F4-SUCCESS | F | KILLED |
| M-F4-TARGET-ERROR | F | KILLED |
| M-F4-SESSION-ERROR | F | KILLED |
| M-CONF-MISSING ×5 (cancel/force/del/c2c/wallet) | F | KILLED (5) |
| M-CONF-COPY | F | KILLED |
| M-CONF-NAME | F | KILLED |
| M-CONF-ROUTE | F | KILLED |
| M-DEL-ID | F | KILLED |
| M-CONF-CANCEL-STATE | F | KILLED |
| M-CONF-SUCCESS-REFRESH | F | KILLED |
| M-REJ-CONFIRM-FIRST | F | KILLED |
| M-REJ-GUARD-KEPT | F | KILLED |
| M-REJ-TIMEOUT-LAYER | F | KILLED |
| M-CONF-NOT-ADDED | F | KILLED |
| M-PAIR-ERROR-LINE | F | KILLED |
| M-PAIR-CONTENT | F | KILLED |
| M-PAIR-STAYS | L | KILLED |
| M-PAIR-FAIL | F | KILLED |
| M-PAIR-HISTORY | E hist | KILLED |
| M-TOAST-LIFETIME | L | KILLED |
| M-TOAST-REPLACE | L | KILLED |
| M-TOAST-A11Y-SAFE | L | KILLED |
| M-TOAST-POSITION | E overflow | KILLED |

**Count:** 79 rows + M-CONF-MISSING×5 − 4 already in rows = **83 instances**.  
**Survivors after revert:** 0.  
**Scripts:** `specs/010-s51-04-cp-layer/run-mutants.py`, `run-mutants-pass2.py` (iterative inject/revert).

Post-run: `git status --porcelain` on product files shows only intentional S51-04 edits (no leftover mutant text).
