# Require isolated (venv) pinned PyYAML install in checks + race validate jobs.
# Comment text (full-line and trailing #) never satisfies or hides requirements.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

$python = Get-Command python3 -ErrorAction SilentlyContinue
if (-not $python) {
    Write-Host "::error::python3 is required for shell-blank-race-pyyaml-install-guard.ps1 (fail-closed)"
    exit 10
}

$py = @'
import pathlib
import re
import sys

try:
    import yaml
except ImportError:
    print("::error::PyYAML is required for shell-blank-race-pyyaml-install-guard.ps1")
    sys.exit(11)

checks_path, race_path = sys.argv[1], sys.argv[2]
req = "scripts/windows/shell-blank-race-pyyaml-requirements.txt"
venv_marker = "python3 -m venv"
venv_bin = ".venv-shell-blank-pyyaml/bin"
pin_marker = "pip install --require-hashes"


def load(path):
    return yaml.safe_load(pathlib.Path(path).read_text(encoding="utf-8"))


def step_run(step) -> str:
    if not isinstance(step, dict):
        return ""
    run = step.get("run")
    return "" if run is None else str(run)


_WORD_BOUNDARY = frozenset(" \t\r\n;&|()<>")


def _is_comment_start(line: str, i: int, in_single: bool, in_double: bool) -> bool:
    """Bash: '#' starts a comment only at the start of a word (unquoted)."""
    if in_single or in_double:
        return False
    if line[i] != "#":
        return False
    if i == 0:
        return True
    prev = line[i - 1]
    # Mid-word '#', $#, ${#…}, and '\#' are not comment starts.
    if prev == "\\":
        return False
    if prev == "$":
        return False
    if prev == "{":
        return False
    return prev in _WORD_BOUNDARY


def strip_trailing_comment(line: str) -> str:
    # Remove shell trailing comments at word boundaries; ignore # inside quotes.
    out = []
    in_single = False
    in_double = False
    i = 0
    while i < len(line):
        ch = line[i]
        if ch == "\\" and in_double and i + 1 < len(line):
            out.append(ch)
            out.append(line[i + 1])
            i += 2
            continue
        if ch == "\\" and not in_single and not in_double and i + 1 < len(line) and line[i + 1] == "#":
            # Outside quotes, '\#' is an escaped hash (not a comment).
            out.append(ch)
            out.append(line[i + 1])
            i += 2
            continue
        if ch == "'" and not in_double:
            in_single = not in_single
            out.append(ch)
            i += 1
            continue
        if ch == '"' and not in_single and (i == 0 or line[i - 1] != "\\"):
            in_double = not in_double
            out.append(ch)
            i += 1
            continue
        if _is_comment_start(line, i, in_single, in_double):
            break
        out.append(ch)
        i += 1
    return "".join(out).rstrip()


def non_comment_lines(run: str):
    for raw in run.splitlines():
        s = raw.strip()
        if not s:
            continue
        # Full-line comments: '#' at start of the stripped line (word start).
        if _is_comment_start(s, 0, False, False):
            continue
        cleaned = strip_trailing_comment(s).strip()
        if cleaned:
            yield cleaned


def is_allowed_venv_pip_line(line: str) -> bool:
    """Allow only the workflow's venv interpreter pip upgrade and pinned -r install."""
    if "--break-system-packages" in line:
        return False
    if line == f"{venv_bin}/python -m pip install --upgrade pip":
        return True
    if (
        line.startswith(f"{venv_bin}/python -m pip install")
        and "--require-hashes" in line
        and "-r" in line
        and req in line
    ):
        return True
    return False


def has_forbidden_system_install(line: str) -> bool:
    if "--break-system-packages" in line:
        return True
    if is_allowed_venv_pip_line(line):
        return False
    # Any non-comment system pip/pip3/pip3.x / python3(.x) -m pip / -mpip install.
    # Absolute paths included; sudo optional.
    if re.search(
        r"(?:^|[\s;&|()<>])(?:/\S+/)?pip3(?:\.\d+)?\s+install\b",
        line,
    ):
        return True
    if re.search(
        r"(?:^|[\s;&|()<>])(?:/\S+/)?pip\s+install\b",
        line,
    ):
        return True
    if re.search(
        r"(?:^|[\s;&|()<>])(?:/\S+/)?python3(?:\.\d+)?\s+-m\s+pip\s+install\b",
        line,
    ):
        return True
    if re.search(
        r"(?:^|[\s;&|()<>])(?:/\S+/)?python3(?:\.\d+)?\s+-mpip\s+install\b",
        line,
    ):
        return True
    # Also catch bare `python -m pip` (no 3) as system install.
    if re.search(
        r"(?:^|[\s;&|()<>])(?:/\S+/)?python\s+-m\s+pip\s+install\b",
        line,
    ):
        return True
    if re.search(
        r"(?:^|[\s;&|()<>])(?:/\S+/)?python\s+-mpip\s+install\b",
        line,
    ):
        return True
    return False


def is_isolated_install(run: str) -> bool:
    lines = list(non_comment_lines(run))
    has_venv = any(venv_marker in line for line in lines)
    has_pin = any(
        venv_bin in line and pin_marker in line and req in line and "--break-system-packages" not in line
        for line in lines
    )
    has_github_path = any(
        venv_bin in line and "GITHUB_PATH" in line and "echo" in line for line in lines
    )
    if any(has_forbidden_system_install(line) for line in lines):
        return False
    return has_venv and has_pin and has_github_path


def check_job(doc, workflow_name, job_id):
    jobs = doc.get("jobs") if isinstance(doc, dict) else None
    if not isinstance(jobs, dict) or job_id not in jobs:
        print(f"::error::{workflow_name} must define jobs.{job_id}")
        sys.exit(1)
    job = jobs[job_id]
    if not isinstance(job, dict):
        print(f"::error::{workflow_name} jobs.{job_id} must be a mapping")
        sys.exit(1)
    steps = job.get("steps") or []
    found_isolated = False
    for step in steps:
        run = step_run(step)
        lines = list(non_comment_lines(run))
        for line in lines:
            if has_forbidden_system_install(line):
                print(
                    f"::error::{workflow_name} job '{job_id}' must not use system/sudo/pip3 "
                    f"or --break-system-packages for pinned PyYAML (use a venv)"
                )
                sys.exit(2)
        if is_isolated_install(run):
            found_isolated = True
    if not found_isolated:
        print(
            f"::error::{workflow_name} job '{job_id}' must install pinned PyYAML via "
            f"python3 -m venv + pip --require-hashes -r {req} and append venv bin to GITHUB_PATH "
            f"(non-comment lines only)"
        )
        sys.exit(3)


checks = load(pathlib.Path(checks_path))
race = load(pathlib.Path(race_path))
check_job(checks, "shell-blank-race-checks.yml", "shell_blank_race_static_checks")
check_job(race, "shell-blank-race.yml", "validate")
print("SHELL-BLANK-RACE-PYYAML-INSTALL-GUARD PASS")
sys.exit(0)
'@

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("gcm-pyyaml-install-guard-" + [Guid]::NewGuid().ToString("N") + ".py")
try {
    Set-Content -Path $tmp -Value $py -Encoding utf8
    & python3 $tmp `
        (Join-Path $repoRoot ".github/workflows/shell-blank-race-checks.yml") `
        (Join-Path $repoRoot ".github/workflows/shell-blank-race.yml")
    exit [int]$LASTEXITCODE
}
finally {
    Remove-Item -Force $tmp -ErrorAction SilentlyContinue
}
