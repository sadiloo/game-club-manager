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

---

## stage3-r5 closings and notices (additions only)

### F-1 CLOSED — two unprovable asserts kept with compile-time documentation

Choice: KEEP both asserts in `shell_blank_race_diagnostics_default_structure_only_through_create_default` and document them in-code:
- `Default must be a static field` — CS0708 (static class cannot declare instance fields).
- `Default must not be a property` — CS0102 (field and property cannot share the name `Default`).
Property shape remains killed by `Default field must exist` and by the allow-list test (`unexpected static member: Default`). Commit: stage3-r5 F-1 (tests only).

### r4-gate F-2 — MUTANT-ASSERT-TEXT first Assert line (unchanged)

`shell-blank-race-mutant-suite.ps1` still prints MUTANT-ASSERT-TEXT from the first `Assert.` line, so multi-fail mutants may show an older test's message in that helper line. Kill needle remains the failed-test name filter.

### r4-gate F-4 — guard ::error:: text shared across rules (unchanged)

pyyaml-install-guard still emits one shared `::error::` string per job for forbidden installs (rc=2). Unique per job, not per rule.

### NOTICED BUT NOT TOUCHING (stage3-r5)

- `z_pyyaml_python3x_m_pip_install_*` was already killed on the stage3-r4 base by the bare `pip` token match before B-2 hardening; still listed and still killed after B-2.
- Probe mutant `z_probe_filter_in_comment_only` mut_sha on Linux pwsh here-string differs from the stage3-r4 recorded mut_sha; green_sha unchanged. Fresh FINAL-tree sha recorded in mutants.md.

---

## stage3-r6 closings and notices (additions only)

### B-2R CLOSED — option tokens before pip install

`has_forbidden_system_install` now forbids system pip installs when option tokens sit between the pip invocation and whole-word `install` inside one simple command (`;` `&` `|` `(` `)` `<` `>` end the match). Pattern (reference): `pre + pip3?(?:\.\d+)? + opts + \s+install\b` and `pre + python3?(?:\.\d+)?\s+-m\s*pip + opts + \s+install\b` with `opts = (?:\s+[^\s;&|()<>]+)*?`. 28 mutants added and killed. Differential vs d4fbe202: REGRESSIONS 0 / SURVIVE-BOTH 0 / CONTROL-DEFECTS 0.

### Advisory 1 CLOSED — vacuity-guard asserts documented

See red-green-log.md stage3-r6 advisory 1 table (lines from HEAD `tests/GameClub.Shell.Tests/ShellBlankRaceDiagnosticsTests.cs`). No `tests/` change.

### NOTICED BUT NOT TOUCHING (stage3-r6)

- Legacy d4fbe202 loose rules that kill non-pip-install lines stay unreintroduced by ruling: `sudo apt-get install -y python3-pip`, `pip3 list | grep install`, `echo install; pip3 list`, `sudo apt install pip3`, `pip3 --version; echo install` (`;` ends the match under the option-token rule).
- Gate-known survivors (also on d4fbe202): backtick command substitution, `echo a\ #b; pip3 install` (escaped space before `#`), quoted `"pip3" install` command word.

---

## r21-FromProbe — NavigatePanelFromProbe deeper-guard survivor (additions only)

`NavigatePanelFromProbe-_closed` may SURVIVE alone: deeper guard is the Running VisualState early-return in `NavigatePanelFromProbe` (`if (_poller?.Current.VisualState != ShellServerVisualState.Running) return;`). Double-mutant `NavigatePanelFromProbe+RunningGate-_closed` (FromProbe `_closed` removed + Running gate removed) must be KILLED on `CLOSE_ABORT_NEEDLE_FROM_PROBE_NAV`. Follow-up: consider a dedicated post-close FromProbe path that does not depend on poller Current after OnClosed disposes the subscription.
