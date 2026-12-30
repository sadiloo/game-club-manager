#!/usr/bin/env python3
"""Validate .github/workflows/scratch-ci.yml against SCRATCH-CI acceptance rules."""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path
from typing import Any

# ADJ-6: missing PyYAML → one FAIL line, no traceback.
try:
    import yaml
except ImportError:  # pragma: no cover - exercised via subprocess without yaml
    print(
        "SCRATCH_CI_VALIDATE FAIL: PyYAML is required (import yaml failed)",
        file=sys.stderr,
    )
    raise SystemExit(1) from None

EXPECTED_PUSH_BRANCHES = ["agent/scratch/**"]
EXPECTED_CI_PUSH_BRANCHES_IGNORE = ["agent/scratch/**"]
CI_FILTER_STEP_NAME = (
    "test every target framework except server and windows kiosk integration"
)
ALLOWED_ON_KEYS = {"push", "workflow_dispatch"}
ALLOWED_JOBS = {"fast", "cleanup"}

# Error-swallowing in run scripts (ADJ-3 / B-1): also catch quoted/indirect forms.
SET_PLUS_E_RE = re.compile(r"\bset\s+\+e\b", re.IGNORECASE)
SEMI_EXIT_0_RE = re.compile(r";\s*exit\s+0\b", re.IGNORECASE)
OR_EXIT_0_RE = re.compile(r"\|\|\s*exit\s+0\b", re.IGNORECASE)
OR_WRAPPER_RE = re.compile(r"^(?:command|builtin|env)\b\s*", re.IGNORECASE)

# Secrets context forms (ADJ-4). github.token is allowed; secrets.GITHUB_TOKEN is not.
SECRETS_RE = re.compile(
    r"(?:"
    r"\btoJSON\s*\(\s*secrets\s*\)"
    r"|\bsecrets\s*\.\s*[A-Za-z_][A-Za-z0-9_]*"
    r"|\bsecrets\s*\[\s*['\"][^'\"]+['\"]\s*\]"
    r")",
    re.IGNORECASE,
)

REF_GUARD_RE = re.compile(
    r"""if\s+\[\[\s*!\s*"\$\{ref\}"\s*=~\s*\^refs/heads/agent/scratch/"""
)
TIP_FETCH_RE = re.compile(
    r"""^\s*tip\s*=\s*"?\$\(gh\s+api\b""",
    re.MULTILINE,
)
TIP_ASSIGN_LINE_RE = re.compile(r"""^\s*tip\s*=""", re.MULTILINE)
TIP_NE_SHA_RE = re.compile(
    r"""if\s+\[\[\s*"\$\{tip\}"\s*!=\s*"\$\{sha\}"\s*\]\]\s*;\s*then"""
)
TIP_MISMATCH_EXIT_RE = re.compile(
    r"SCRATCH_CLEANUP_SKIP\s+tip_mismatch[\s\S]*?\bexit\s+0\b"
)
SHA_FROM_GITHUB_RE = re.compile(r"""^\s*sha\s*=\s*"\$\{GITHUB_SHA\}"\s*$""", re.M)
SHA_REASSIGN_FROM_TIP_RE = re.compile(r"""^\s*sha\s*=\s*"\$\{tip\}"\s*$""", re.M)
DELETE_RE = re.compile(r"""\bgh\s+api\s+-X\s+DELETE\b""")


def fail(msg: str) -> None:
    print(f"SCRATCH_CI_VALIDATE FAIL: {msg}", file=sys.stderr)
    raise SystemExit(1)


def get_on(doc: dict) -> Any:
    """ADJ-2: PyYAML may parse the `on:` key as boolean True."""
    if "on" in doc:
        return doc["on"]
    if True in doc:
        return doc[True]
    return None


def load_yaml(path: Path) -> dict:
    if not path.is_file():
        fail(f"missing file: {path}")
    try:
        with path.open(encoding="utf-8") as f:
            data = yaml.safe_load(f)
    except yaml.YAMLError as exc:
        fail(f"YAML parse error in {path.name}: {exc}")
    if not isinstance(data, dict):
        fail(f"expected mapping at root of {path.name}, got {type(data).__name__}")
    return data


def strip_shell_comments(text: str) -> str:
    """Drop full-line # comments; keep code lines (ADJ-5 non-comment requirement)."""
    out: list[str] = []
    for line in text.splitlines():
        stripped = line.lstrip()
        if stripped.startswith("#"):
            continue
        out.append(line)
    return "\n".join(out)


def walk_scalars(obj: Any):
    """Yield every string scalar in a YAML subtree (run/env/with/if/…)."""
    if isinstance(obj, str):
        yield obj
    elif isinstance(obj, dict):
        for v in obj.values():
            yield from walk_scalars(v)
    elif isinstance(obj, list):
        for item in obj:
            yield from walk_scalars(item)


def assert_no_continue_on_error(scratch: dict) -> None:
    """ADJ-3: continue-on-error forbidden on workflow, every job, and every step."""
    if "continue-on-error" in scratch:
        fail("continue-on-error forbidden at workflow level")
    jobs = scratch.get("jobs") or {}
    if not isinstance(jobs, dict):
        fail("jobs: must be a mapping")
    for job_name, job in jobs.items():
        if not isinstance(job, dict):
            fail(f"job {job_name!r} must be a mapping")
        if "continue-on-error" in job:
            fail(f"continue-on-error forbidden on job {job_name}")
        for idx, step in enumerate(job.get("steps") or []):
            if not isinstance(step, dict):
                continue
            if "continue-on-error" in step:
                label = step.get("name") or f"step[{idx}]"
                fail(f"continue-on-error forbidden on job {job_name} step {label!r}")


def assert_no_secrets(scratch: dict) -> None:
    """ADJ-4: reject secrets.* / secrets['X'] / toJSON(secrets); allow github.token only."""
    for text in walk_scalars(scratch):
        for m in SECRETS_RE.finditer(text):
            hit = m.group(0)
            fail(f"forbidden secrets context reference: {hit}")


def normalize_or_rhs(chunk: str) -> str:
    """B-1: strip quotes, backslashes, and command/builtin/env wrappers after ||."""
    s = chunk.strip()
    changed = True
    while changed and s:
        changed = False
        s = s.lstrip()
        if s.startswith("\\"):
            s = s[1:]
            changed = True
            continue
        m = OR_WRAPPER_RE.match(s)
        if m:
            s = s[m.end() :]
            changed = True
            continue
        if len(s) >= 2 and s[0] in "'\"":
            q = s[0]
            end = s.find(q, 1)
            if end > 0:
                s = s[1:end] + s[end + 1 :]
                changed = True
                continue
    return s.strip()


def run_has_error_swallow(run: str) -> bool:
    """True if run contains || true / || : (any quoting) / || exit 0 / ; exit 0 / set +e."""
    if SET_PLUS_E_RE.search(run) or SEMI_EXIT_0_RE.search(run) or OR_EXIT_0_RE.search(run):
        return True
    for m in re.finditer(r"\|\|", run):
        rhs = run[m.end() :]
        chunk = re.split(r"[\n;&|]", rhs, maxsplit=1)[0]
        norm = normalize_or_rhs(chunk)
        if not norm:
            continue
        first = norm.split(None, 1)[0].strip("'\"")
        if first == ":" or first.lower() == "true":
            return True
        if re.match(r"exit\s+0\b", norm, re.IGNORECASE):
            return True
    return False


def assert_no_swallow(scratch: dict) -> None:
    """ADJ-3 / B-1: reject || true / || : / || exit 0 / ; exit 0 / set +e in any run."""
    jobs = scratch.get("jobs") or {}
    for job_name, job in jobs.items():
        if not isinstance(job, dict):
            continue
        for idx, step in enumerate(job.get("steps") or []):
            if not isinstance(step, dict):
                continue
            run = step.get("run")
            if not isinstance(run, str):
                continue
            if run_has_error_swallow(run):
                label = step.get("name") or f"step[{idx}]"
                fail(f"error-swallowing pattern in job {job_name} step {label!r}")


def assert_permissions(scratch: dict) -> None:
    top = scratch.get("permissions")
    if top != {"contents": "read"}:
        fail(f"top-level permissions must be contents: read only, got {top!r}")
    if top == "write-all" or top == "read-all":
        fail(f"permissions {top!r} forbidden")
    jobs = scratch.get("jobs") or {}
    for name, job in jobs.items():
        if not isinstance(job, dict):
            continue
        perms = job.get("permissions")
        if name == "cleanup":
            if perms != {"contents": "write"}:
                fail(f"cleanup permissions must be contents: write only, got {perms!r}")
            continue
        if perms is None:
            continue
        if perms in ("write-all", "read-all") or not isinstance(perms, dict):
            fail(f"job {name} permissions must be absent or {{contents: read}}, got {perms!r}")
        if perms != {"contents": "read"}:
            fail(f"job {name} permissions must be absent or {{contents: read}}, got {perms!r}")


def assert_triggers(on: Any) -> None:
    if on is None:
        fail("missing on:")
    if not isinstance(on, dict):
        fail(f"on: must be a mapping, got {type(on).__name__}")
    keys = set(on.keys())
    if keys != ALLOWED_ON_KEYS:
        extra = sorted(keys - ALLOWED_ON_KEYS)
        missing = sorted(ALLOWED_ON_KEYS - keys)
        if extra:
            fail(f"forbidden trigger present: {extra[0]}")
        fail(f"on: keys must be exactly {sorted(ALLOWED_ON_KEYS)}, missing {missing}")
    # workflow_dispatch may be None (bare key) — that is present (ADJ-2).
    if "workflow_dispatch" not in on:
        fail("workflow_dispatch trigger missing")
    push = on.get("push")
    if not isinstance(push, dict):
        fail("on.push must be a mapping with branches")
    if list(push.keys()) != ["branches"]:
        fail(f"on.push keys must be exactly ['branches'], got {list(push.keys())!r}")
    if push.get("branches") != EXPECTED_PUSH_BRANCHES:
        fail(
            f"on.push.branches must be {EXPECTED_PUSH_BRANCHES!r}, "
            f"got {push.get('branches')!r}"
        )


def assert_cleanup_structure(cleanup: dict, fast: dict) -> None:
    needs = cleanup.get("needs")
    if needs != "fast" and needs != ["fast"]:
        fail(f"cleanup.needs must be exactly fast, got {needs!r}")
    if_expr = cleanup.get("if")
    if if_expr != "always() && !cancelled()":
        fail(f"cleanup.if must be exactly always() && !cancelled(), got {if_expr!r}")
    if "if" in fast:
        fail("fast must have no if:")


def assert_tip_sha_guard(cleanup: dict) -> None:
    """ADJ-5: ordered non-comment tip==SHA block before gh api -X DELETE."""
    steps = cleanup.get("steps") or []
    delete_run = None
    for step in steps:
        if not isinstance(step, dict):
            continue
        run = step.get("run")
        if isinstance(run, str) and DELETE_RE.search(run):
            delete_run = run
            break
    if delete_run is None:
        fail("cleanup missing gh api -X DELETE step")

    code = strip_shell_comments(delete_run)

    if not SHA_FROM_GITHUB_RE.search(code):
        fail("cleanup missing sha=\"${GITHUB_SHA}\" binding")
    if SHA_REASSIGN_FROM_TIP_RE.search(code):
        fail("cleanup must not reassign sha from tip (vacuous tip check)")

    if not REF_GUARD_RE.search(code):
        fail("cleanup missing agent/scratch/ ref guard on a non-comment line")
    if not TIP_FETCH_RE.search(code):
        fail("cleanup missing tip fetch from gh api")

    # B-2: tip may be assigned exactly once — the gh api fetch — before comparison.
    tip_assigns = list(TIP_ASSIGN_LINE_RE.finditer(code))
    if len(tip_assigns) != 1:
        fail(
            "cleanup must assign tip exactly once via gh api fetch "
            f"(found {len(tip_assigns)} tip= assignments)"
        )
    only = tip_assigns[0]
    # Line must be the gh api fetch (not tip="${sha}" / tip=$sha / etc.).
    line_end = code.find("\n", only.start())
    line = code[only.start() : line_end if line_end != -1 else None]
    if not TIP_FETCH_RE.match(line):
        fail("cleanup tip must be assigned only from gh api (reject tip reassignment)")

    if not TIP_NE_SHA_RE.search(code):
        # Catch inverted == and if false; then etc.
        if re.search(r"""if\s+\[\[\s*"\$\{tip\}"\s*==\s*"\$\{sha\}"\s*\]\]""", code):
            fail("cleanup tip comparison inverted (==); need tip != sha")
        if re.search(r"""if\s+false\s*;\s*then""", code):
            fail("cleanup tip comparison replaced by if false; then")
        fail("cleanup missing tip!=sha comparison on a non-comment line")

    # Ordered: ref guard → tip fetch → tip!=sha block with tip_mismatch+exit 0 → DELETE
    m_ref = REF_GUARD_RE.search(code)
    m_tip = TIP_FETCH_RE.search(code)
    m_cmp = TIP_NE_SHA_RE.search(code)
    m_del = DELETE_RE.search(code)
    assert m_ref and m_tip and m_cmp and m_del
    if not (m_ref.start() < m_tip.start() < m_cmp.start() < m_del.start()):
        fail(
            "cleanup tip==SHA guards must appear in order "
            "(ref guard → tip fetch → tip!=sha → DELETE)"
        )
    # Between fetch and comparison: no extra tip= (already enforced by count==1).

    # Between tip!=sha and DELETE: must have tip_mismatch + exit 0 before fi / DELETE
    between = code[m_cmp.end() : m_del.start()]
    if "tip_mismatch" not in between:
        fail("cleanup missing SCRATCH_CLEANUP_SKIP tip_mismatch before DELETE")
    if not re.search(r"\bexit\s+0\b", between):
        fail("cleanup mismatch branch missing exit 0 before DELETE")
    if not TIP_MISMATCH_EXIT_RE.search(code[m_cmp.start() : m_del.start()]):
        fail("cleanup tip_mismatch + exit 0 must guard DELETE")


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
        m2 = re.search(r"--filter\s+(\S+)", run)
        if m2:
            return m2.group(1).strip("'\"")
    fail("scratch-ci.yml fast job has no --filter in any step run")


def assert_ci_yml_absolute(ci: dict) -> None:
    """AC-6: absolute assertion — no origin/main diff required (post-merge OK)."""
    on = get_on(ci)
    if not isinstance(on, dict):
        fail(f"ci.yml on: must be a mapping, got {type(on).__name__}")
    if "pull_request_target" in on:
        fail("ci.yml must not use pull_request_target")
    if "pull_request" not in on:
        fail("ci.yml on.pull_request must be present")
    # ADJ-2: bare `pull_request:` → None is present. Mapping must not add branch filters.
    pr = on.get("pull_request")
    if isinstance(pr, dict):
        for bad in ("branches", "branches-ignore", "paths", "paths-ignore"):
            if bad in pr:
                fail(f"ci.yml on.pull_request must not filter by {bad}")
    push = on.get("push")
    if not isinstance(push, dict):
        fail("ci.yml on.push must be a mapping with branches-ignore")
    if list(push.keys()) != ["branches-ignore"]:
        fail(
            "ci.yml on.push must contain only branches-ignore, "
            f"got keys {list(push.keys())!r}"
        )
    if push.get("branches-ignore") != EXPECTED_CI_PUSH_BRANCHES_IGNORE:
        fail(
            "ci.yml on.push.branches-ignore must be "
            f"{EXPECTED_CI_PUSH_BRANCHES_IGNORE!r}, got {push.get('branches-ignore')!r}"
        )


def validate(root: Path) -> None:
    if not root.is_dir():
        fail(f"--root is not a directory: {root}")

    scratch_path = root / ".github" / "workflows" / "scratch-ci.yml"
    ci_path = root / ".github" / "workflows" / "ci.yml"

    ci = load_yaml(ci_path)
    assert_ci_yml_absolute(ci)
    expected_filter = extract_ci_filter(ci)

    scratch = load_yaml(scratch_path)
    if scratch.get("name") != "scratch-ci":
        fail(f"workflow name must be scratch-ci, got {scratch.get('name')!r}")

    on = get_on(scratch)
    assert_triggers(on)

    concurrency = scratch.get("concurrency") or {}
    if concurrency.get("group") != "scratch-ci-${{ github.ref }}":
        fail(
            "concurrency.group must be scratch-ci-${{ github.ref }}, "
            f"got {concurrency.get('group')!r}"
        )
    if concurrency.get("cancel-in-progress") is not True:
        fail("concurrency.cancel-in-progress must be true")

    assert_permissions(scratch)
    assert_no_continue_on_error(scratch)
    assert_no_secrets(scratch)
    assert_no_swallow(scratch)

    jobs = scratch.get("jobs") or {}
    if not isinstance(jobs, dict):
        fail("jobs: must be a mapping")
    if set(jobs.keys()) != ALLOWED_JOBS:
        fail(f"jobs must be exactly {sorted(ALLOWED_JOBS)}, got {sorted(jobs.keys())}")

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

    assert_cleanup_structure(cleanup, fast)
    assert_tip_sha_guard(cleanup)

    got_filter = extract_scratch_filter(scratch)
    if got_filter != expected_filter:
        fail(
            "filter mismatch vs ci.yml:\n"
            f"  ci.yml:       {expected_filter!r}\n"
            f"  scratch-ci:   {got_filter!r}"
        )

    print("SCRATCH_CI_VALIDATE OK")
    print(f"filter_parity={got_filter}")


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--root",
        type=Path,
        default=Path(__file__).resolve().parents[2],
        help="repository root (default: two levels above this script)",
    )
    args = parser.parse_args(argv)
    try:
        validate(args.root.resolve())
    except SystemExit:
        raise
    except Exception as exc:  # ADJ-6: never print a traceback to callers
        fail(f"unexpected error: {exc}")


if __name__ == "__main__":
    main()
