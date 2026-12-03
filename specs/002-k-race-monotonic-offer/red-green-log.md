# red-green-log — k-race-monotonic-offer implement

Base product: `0855ea0`. Branch: `cursor/k-race-fix`.

## T015 RED posture (pre-GREEN on base)

| Task | Test | Pre-fix (0855ea0 class) |
|------|------|-------------------------|
| T004–T014 | Monotonic + worker_exit | **FAIL** (worker_exit 4 applies; monotonic absent) |

## GREEN (post-implementation)

| Suite | Result | Log |
|-------|--------|-----|
| `GameClub.Kiosk.Core.Tests` full | **240/240** | `/tmp/agent-test-AipV.log` |
| Monotonic filter | **12/12** | included above |
| Server T002 | **1/1** | `/tmp/agent-test-KOki.log` |
| 20× monotonic | **stable** | `mutant-logs/shuffle-20x.log` |