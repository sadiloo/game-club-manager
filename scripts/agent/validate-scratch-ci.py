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


def assert_untouched_ci_paths() -> None:
    cmd = [
        "git",
        "diff",
        "origin/main",
        "--name-only",
        "--",
        ".github/workflows/ci.yml",
        ".github/workflows/k-race-repro.yml",
        "scripts/ci",
    ]
    out = subprocess.check_output(cmd, cwd=ROOT, text=True).strip()
    if out:
        fail(f"forbidden path diffs vs origin/main:\n{out}")


def main() -> None:
    assert_untouched_ci_paths()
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
