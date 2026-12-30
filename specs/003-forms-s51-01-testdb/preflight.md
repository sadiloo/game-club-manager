# Preflight — S51-01 test-DB isolation

**Date**: 2026-12-15  
**Base**: `d7eb79f09bed277b25a9de4880e0e99151064cca`  
**Branch**: `cursor/forms-s51-01`  
**Feature dir**: `specs/003-forms-s51-01-testdb`

## P0 checks

| ID | Check | Result |
| --- | --- | --- |
| P0-base | `git rev-parse HEAD` == `git ls-remote origin refs/heads/main` | PASS (`d7eb79f…`) |
| P0-panel | panel-login-lock on main | PASS (PR #68 merged) |
| P0-goal | Goal already met on base? | NO (G1 default remains; G2 absent; G3 misses `gameclub_test_ci`; env returned as shared test DB) |
| P0-criteria | Criteria file present in repo | MISSING file; sha256 + text carried in brief → copied into `spec.md` |

## P1b (MUST before coding)

See `spec.md` § Preflight / P1b.

**Verdict**: PASS — CI's `Database=gameclub_test_<run_id>_<attempt>_linux` is **not** refused by G3 as written; G2 is satisfied after the four-line Port→55432 `ci.yml` change; G1 is satisfied because CI sets the env. Do **not** widen guards. Today the env value **is** the shared run-in DB (gap); intended post-fix is admin/template + per-factory `gameclub_test_<12hex>`.

## Round status

**STOP at clarify.** Artifacts: `spec.md`, `clarify-questions.md`, this file. No code / `ci.yml` edits until `APPROVED: implement specs/003-forms-s51-01-testdb`.
