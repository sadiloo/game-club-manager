# Require isolated (venv) pinned PyYAML install in checks + race validate jobs.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

$python = Get-Command python3 -ErrorAction SilentlyContinue
if (-not $python) {
    Write-Host "::error::python3 is required for shell-blank-race-pyyaml-install-guard.ps1 (fail-closed)"
    exit 10
}

$py = @'
import pathlib
import sys

try:
    import yaml
except ImportError:
    print("::error::PyYAML is required for shell-blank-race-pyyaml-install-guard.ps1")
    sys.exit(11)

checks_path, race_path = sys.argv[1], sys.argv[2]
req = "scripts/windows/shell-blank-race-pyyaml-requirements.txt"


def load(path):
    return yaml.safe_load(pathlib.Path(path).read_text(encoding="utf-8"))


def step_run(step) -> str:
    if not isinstance(step, dict):
        return ""
    run = step.get("run")
    return "" if run is None else str(run)


def is_isolated_install(run: str) -> bool:
    return (
        "python3 -m venv" in run
        and "pip install --require-hashes" in run
        and req in run
        and "python3 -m pip install --require-hashes" not in run
    )


def has_system_pip_install(run: str) -> bool:
    # Bare system interpreter pip against the requirements file (PEP 668 failure mode).
    for line in run.splitlines():
        s = line.strip()
        if s.startswith("#"):
            continue
        if s.startswith("python3 -m pip install") and "--require-hashes" in s and req in s:
            return True
    return False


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
        if has_system_pip_install(run):
            print(f"::error::{workflow_name} job '{job_id}' must not use system python3 -m pip install for pinned PyYAML (use a venv)")
            sys.exit(2)
        if is_isolated_install(run):
            found_isolated = True
    if not found_isolated:
        print(f"::error::{workflow_name} job '{job_id}' must install pinned PyYAML via python3 -m venv + pip --require-hashes -r {req}")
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
