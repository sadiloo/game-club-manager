# Follow-ups — scratch-ci hardening (Issue #77)

Out-of-repo / N/A items. **Not enforceable by this PR.** Do not commit `.github/CODEOWNERS` (**OC-2**).

## S-2a — Protect `.github/workflows/**` (admin)

**Status on `e7b06c0d`:** `GET /repos/sadiloo/game-club-manager/rulesets` → `[]`; `main` not protected; required checks off.

**Action (صادق / admin):** Create a repository ruleset (or branch protection + required code-owner review) that:

- Targets `main` (and any other release branches as needed).
- Requires a pull request before merging.
- Requires review from code owners **or** a designated admin for changes under `.github/workflows/**`.
- Optionally requires status checks once CI is mandatory on `main`.

A committed `.github/CODEOWNERS` file alone enforces nothing without a ruleset requiring code-owner review — **do not add it in this lane** (**OC-2**).

**Proposed ruleset sketch (admin UI / API; not committed):**

- Name: `protect-github-workflows`
- Target: branch `main`
- Restrict pushes that modify `.github/workflows/**` to admins / required reviewers
- Block force pushes; require PR

## S-2b — Block merges from `agent/scratch/**` (admin)

**Status:** "Never merged" is only stated in `.cursor/rules/scratch-ci.mdc`. Cleanup job deletes the scratch branch after the run (closes accidental PRs by deleting the head), but that is not a merge ban.

**Action (صادق / admin):** Ruleset that prevents merging any PR whose head branch matches `agent/scratch/**` (or bans creating merge commits from those refs). Without required checks, a workflow-only "fail if head is scratch" step cannot alone stop a merge.

**Partial in-repo mitigation already present:** `scratch-ci` cleanup deletes `agent/scratch/*` when tip == SHA — keep that; do not treat it as a substitute for S-2b.

## I-5b — Stale PR #74 description line (N/A)

**OC-7:** Confirmed — PR #74's stale "only scratch-ci fired on that SHA" line lives only in the **closed PR description** (GitHub PR body), not in any repo file (`rg 'only scratch-ci'` → none).

**Repo action:** **None.** Optional human edit of the closed PR body is outside the file fence and out of scope for this PR.

## Lane 2 pointer (C-1 script side)

Script-side `-PreflightOnly` `exit 0` is owned by Lane 2 PR #134 / Issue #85 (**OC-8** there: script only, do not touch `scratch-ci.yml`). This lane hardens the **wrapper** only (**OC-1**). No follow-up required beyond ensuring both land.
