#!/usr/bin/env python3
"""Validate .github/workflows/scratch-ci.yml against SCRATCH-CI acceptance rules."""
from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

import yaml

ROOT = Path(__file__).resolve().parents[2]
SCRATCH = ROOT / ".github" / "workflows" / "scratch-ci.yml"
CI = ROOT / ".github" / "workflows" / "ci.yml"

# Filter substring taken from ci.yml "test every target framework..." step at validate time
# (not hard-coded here as the sole source of truth — see extract_ci_filter).
EXPECTED_PUSH_BRANCHES = ["agent/scratch/**"]
CI_FILTER_STEP_NAME = (
    "test every target framework except server and windows kiosk integration"
)


def fail(msg: str) -> None:
    print(f"SCRATCH_CI_VALIDATE FAIL: {msg}", file=sys.stderr)
    raise SystemExit(1)


def load_yaml(path: Path) -> dict:
    if not path.is_file():
        fail(f"missing file: {path.relative_to(ROOT)}")
    with path.open(encoding="utf-8") as f:
        data = yaml.safe_load(f)
    if not isinstance(data, dict):
        fail(f"expected mapping at root of {path.name}")
    return data


def extract_ci_filter(ci: dict) -> str:
    jobs = ci.get("jobs") or {}
    windows = jobs.get("windows") or {}
    for step in windows.get("steps") or []:
        if not isinstance(step, dict):
            continue
        if step.get("name") != CI_FILTER_STEP_NAME:
            continue
        run = step.get("run") or ""
        m = re.search(r'--filter\s+"([^"]+)"', run)
        if not m:
            fail(f"ci.yml step '{CI_FILTER_STEP_NAME}' has no --filter \"...\"")
        return m.group(1)
    fail(f"ci.yml missing step named '{CI_FILTER_STEP_NAME}'")


def extract_scratch_filter(scratch: dict) -> str:
    jobs = scratch.get("jobs") or {}
    fast = jobs.get("fast") or {}
    for step in fast.get("steps") or []:
        if not isinstance(step, dict):
            continue
        run = step.get("run") or ""
        if "--filter" not in run:
            continue
        m = re.search(r'--filter\s+"([^"]+)"', run)
        if m:
            return m.group(1)
        # YAML folded/literal may leave filter without surrounding quotes in the
        # scalar after parse — also accept unquoted form after --filter.
        m2 = re.search(r"--filter\s+(\S+)", run)
        if m2:
            return m2.group(1).strip("'\"")
    fail("scratch-ci.yml fast job has no --filter in any step run")


def assert_no_forbidden_triggers(on: dict) -> None:
    for bad in ("pull_request", "schedule", "workflow_call"):
        if bad in on:
            fail(f"forbidden trigger present: {bad}")


def assert_permissions(scratch: dict) -> None:
    top = scratch.get("permissions")
    if top != {"contents": "read"}:
        fail(f"top-level permissions must be contents: read only, got {top!r}")
    jobs = scratch.get("jobs") or {}
    for name, job in jobs.items():
        if not isinstance(job, dict):
            continue
        perms = job.get("permissions")
        if name == "cleanup":
            if perms != {"contents": "write"}:
                fail(f"cleanup permissions must be contents: write only, got {perms!r}")
        elif perms is not None:
            # Only cleanup may set write; other jobs inherit top-level read.
            if isinstance(perms, dict) and perms.get("contents") == "write":
                fail(f"contents: write only allowed on cleanup, found on job {name}")


def assert_cleanup_guards(cleanup: dict) -> None:
    steps = cleanup.get("steps") or []
    bodies = []
    for step in steps:
        if isinstance(step, dict) and step.get("run"):
            bodies.append(step["run"])
    text = "\n".join(bodies)
    if not re.search(r"refs/heads/agent/scratch/", text):
        fail("cleanup missing agent/scratch/ ref guard")
    if "github.sha" not in text and "GITHUB_SHA" not in text:
        fail("cleanup missing tip==sha check (github.sha / GITHUB_SHA)")
    # Tip equality: compare tip sha to the run's github.sha
    if not re.search(r"(tip|sha|GITHUB_SHA|github\.sha)", text, re.I):
        fail("cleanup missing tip/sha comparison markers")


EXPECTED_CI_PUSH_BRANCHES_IGNORE = ["agent/scratch/**"]


def git_bytes(path: str, ref: str = "origin/main") -> bytes:
    return subprocess.check_output(["git", "show", f"{ref}:{path}"], cwd=ROOT)


def assert_byte_identical_to_main(*paths: str) -> None:
    for path in paths:
        local = (ROOT / path)
        if not local.is_file() and not local.is_dir():
            fail(f"missing path for identity check: {path}")
        diff = subprocess.check_output(
            ["git", "diff", "origin/main", "--", path],
            cwd=ROOT,
            text=True,
        )
        if diff.strip():
            fail(f"{path} must be byte-identical to origin/main; diff:\n{diff}")


def assert_ci_yml_push_branches_ignore_only() -> None:
    """ci.yml vs origin/main may differ only by push.branches-ignore for agent/scratch/**."""
    main_text = git_bytes(".github/workflows/ci.yml").decode("utf-8")
    head_text = CI.read_text(encoding="utf-8")
    main_ci = yaml.safe_load(main_text)
    head_ci = yaml.safe_load(head_text)
    if not isinstance(main_ci, dict) or not isinstance(head_ci, dict):
        fail("ci.yml root must be a mapping on main and HEAD")

    main_on = main_ci.get("on") or main_ci.get(True)
    head_on = head_ci.get("on") or head_ci.get(True)
    if not isinstance(main_on, dict) or not isinstance(head_on, dict):
        fail("ci.yml on: must be a mapping on main and HEAD")

    # pull_request trigger unchanged (including bare null / empty mapping)
    if head_on.get("pull_request") != main_on.get("pull_request"):
        fail("ci.yml pull_request trigger must be unchanged vs origin/main")

    # jobs and every top-level key except on: must match main
    for key in set(main_ci) | set(head_ci):
        if key in ("on", True):
            continue
        if main_ci.get(key) != head_ci.get(key):
            fail(f"ci.yml key {key!r} must be unchanged vs origin/main")

    # on: only push may change; no extra triggers
    if set(head_on) != set(main_on):
        fail(f"ci.yml on: keys must match main ({sorted(main_on)}), got {sorted(head_on)}")

    head_push = head_on.get("push")
    if not isinstance(head_push, dict):
        fail("ci.yml on.push must be a mapping with branches-ignore")
    if list(head_push.keys()) != ["branches-ignore"]:
        fail(
            "ci.yml on.push must contain only branches-ignore, "
            f"got keys {list(head_push.keys())!r}"
        )
    if head_push.get("branches-ignore") != EXPECTED_CI_PUSH_BRANCHES_IGNORE:
        fail(
            "ci.yml on.push.branches-ignore must be "
            f"{EXPECTED_CI_PUSH_BRANCHES_IGNORE!r}, got {head_push.get('branches-ignore')!r}"
        )

    # main push was unrestricted (null / empty)
    main_push = main_on.get("push")
    if main_push not in (None, {}, []):
        # Still allow main already having the same ignore (idempotent re-validate after merge)
        if main_push != head_push:
            fail(f"unexpected origin/main on.push shape: {main_push!r}")

    # Unified diff must only add the push branches-ignore block (no other churn)
    diff = subprocess.check_output(
        ["git", "diff", "origin/main", "--", ".github/workflows/ci.yml"],
        cwd=ROOT,
        text=True,
    )
    if not diff.strip():
        fail("ci.yml has no diff vs origin/main; expected push branches-ignore")
    for raw in diff.splitlines():
        if raw.startswith(("diff ", "index ", "--- ", "+++ ", "@@")):
            continue
        if raw.startswith("+"):
            body = raw[1:].lstrip()
            if body.startswith("branches-ignore:"):
                continue
            if body in ("- 'agent/scratch/**'", '- "agent/scratch/**"', "'agent/scratch/**'", '"agent/scratch/**"'):
                continue
            if body.startswith("- ") and "agent/scratch/**" in body:
                continue
            fail(f"ci.yml diff has unexpected added line: {raw!r}\nfull diff:\n{diff}")
        elif raw.startswith("-"):
            fail(f"ci.yml diff must not remove lines, got: {raw!r}\nfull diff:\n{diff}")


def assert_ci_scope() -> None:
    assert_byte_identical_to_main(
        ".github/workflows/k-race-repro.yml",
        "scripts/ci",
    )
    assert_ci_yml_push_branches_ignore_only()


def main() -> None:
    assert_ci_scope()
    ci = load_yaml(CI)
    expected_filter = extract_ci_filter(ci)

    scratch = load_yaml(SCRATCH)
    if scratch.get("name") != "scratch-ci":
        fail(f"workflow name must be scratch-ci, got {scratch.get('name')!r}")

    on = scratch.get("on") or scratch.get(True)  # YAML may parse 'on' as True
    if on is None:
        fail("missing on:")
    if not isinstance(on, dict):
        fail(f"on: must be a mapping, got {type(on).__name__}")

    if "workflow_dispatch" not in on:
        fail("workflow_dispatch trigger missing")
    assert_no_forbidden_triggers(on)

    push = on.get("push")
    if not isinstance(push, dict):
        fail("on.push must be a mapping with branches")
    branches = push.get("branches")
    if branches != EXPECTED_PUSH_BRANCHES:
        fail(f"on.push.branches must be {EXPECTED_PUSH_BRANCHES!r}, got {branches!r}")

    concurrency = scratch.get("concurrency") or {}
    if concurrency.get("group") != "scratch-ci-${{ github.ref }}":
        fail(f"concurrency.group must be scratch-ci-${{{{ github.ref }}}}, got {concurrency.get('group')!r}")
    if concurrency.get("cancel-in-progress") is not True:
        fail("concurrency.cancel-in-progress must be true")

    assert_permissions(scratch)

    jobs = scratch.get("jobs") or {}
    fast = jobs.get("fast")
    cleanup = jobs.get("cleanup")
    if not isinstance(fast, dict):
        fail("missing jobs.fast")
    if not isinstance(cleanup, dict):
        fail("missing jobs.cleanup")

    if fast.get("runs-on") != "windows-2022":
        fail(f"fast.runs-on must be windows-2022, got {fast.get('runs-on')!r}")
    if cleanup.get("runs-on") != "ubuntu-24.04":
        fail(f"cleanup.runs-on must be ubuntu-24.04, got {cleanup.get('runs-on')!r}")

    if fast.get("timeout-minutes") is None:
        fail("fast.timeout-minutes must be set")
    if cleanup.get("timeout-minutes") is None:
        fail("cleanup.timeout-minutes must be set")

    assert_cleanup_guards(cleanup)

    got_filter = extract_scratch_filter(scratch)
    if got_filter != expected_filter:
        fail(
            "filter mismatch vs ci.yml:\n"
            f"  ci.yml:       {expected_filter!r}\n"
            f"  scratch-ci:   {got_filter!r}"
        )

    print("SCRATCH_CI_VALIDATE OK")
    print(f"filter_parity={got_filter}")


if __name__ == "__main__":
    main()
