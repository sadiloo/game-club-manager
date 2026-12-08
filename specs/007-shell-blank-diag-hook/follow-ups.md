# Follow-ups (stage3-r3) — out of scope for this round

Recorded per brief F; do not change these areas in stage3-r3.

## A-3 — probe-policy line-based regex survivors

`scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1` still has trailing-comment / same-line `echo --filter` survivors (gate A3-G1 / A3-G2). Required comment-only mutant is already killed.

## A-4 — allow-list ignores static fields

`shell_blank_race_diagnostics_static_members_match_allow_list` inspects Method/Property members only; a hook added as a static field would escape.

## A-6 — duplicate install script and unpinned pip upgrade

- `scripts/windows/shell-blank-race-install-pinned-pyyaml.sh` is unreferenced by workflows (duplicates the inline CI step).
- CI venv step runs unpinned `pip install --upgrade pip` (network); PyYAML pin itself remains hash-pinned.

## Addendum 5 — trx fixture names removed test

`tests/fixtures/shell-blank-race/vstest-shell-blank-race.trx` still names `shell_blank_race_diagnostics_respects_env_flag_without_call_site_evaluation`. Readers only require `Counters/@executed >= 1`.

## r3-gate A-3 — A7 AST check does not cover resolver hard-code

`scripts/windows/shell-blank-race-contract-tests.ps1` A7 AST check covers only the shim-generation `Set-Content` array. Hard-coding `$realPython3` itself (the PATH resolver line) still passes the check. Out of scope by design for stage3-r4.
