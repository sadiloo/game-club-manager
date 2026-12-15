# Structurally verify metadata-probe exclusion on linux ci.yml and Windows checks.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$ciYmlPath = Join-Path $repoRoot ".github/workflows/ci.yml"
$checksYmlPath = Join-Path $repoRoot ".github/workflows/shell-blank-race-checks.yml"

$python = Get-Command python3 -ErrorAction SilentlyContinue
if (-not $python) {
    Write-Host "::error::python3 is required for shell-blank-race-ci-probe-policy-guard.ps1 (fail-closed)"
    exit 10
}

$pyScript = @'
import sys
import pathlib

try:
    import yaml
except ImportError:
    print("::error::PyYAML is required for shell-blank-race-ci-probe-policy-guard.ps1 (install with pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt)")
    sys.exit(11)

ci_path, checks_path = sys.argv[1], sys.argv[2]
probe_cat = "ShellBlankRaceCiMetadataProbe"
exclude_needle = f"Category!={probe_cat}"
probe_fqn = "ci_shell_integration_filter_metadata_probe"


def load(path: str):
    text = pathlib.Path(path).read_text(encoding="utf-8")
    return yaml.safe_load(text)


def step_run_text(step) -> str:
    if not isinstance(step, dict):
        return ""
    run = step.get("run")
    if run is None:
        return ""
    return str(run)


def strip_shell_comment_lines(run_text: str) -> str:
    kept = []
    for line in run_text.splitlines():
        if line.lstrip().startswith("#"):
            continue
        kept.append(line)
    return "\n".join(kept)


def extract_dotnet_test_filters(run_text: str):
    """Return --filter argument values from non-comment lines of a run script."""
    import re

    body = strip_shell_comment_lines(run_text)
    filters = []
    for m in re.finditer(
        r"dotnet\s+test\b[^\n]*?--filter\s+(?:\"([^\"]*)\"|'([^']*)'|(\S+))",
        body,
        flags=re.IGNORECASE,
    ):
        filters.append(next(g for g in m.groups() if g is not None))
    return filters


def has_skipping_condition(node) -> bool:
    if not isinstance(node, dict):
        return True
    return "if" in node


def has_continue_on_error(step) -> bool:
    if not isinstance(step, dict):
        return False
    return "continue-on-error" in step


ci = load(ci_path)
jobs = ci.get("jobs") if isinstance(ci, dict) else None
if not isinstance(jobs, dict) or "linux" not in jobs:
    print("::error::ci.yml must define jobs.linux")
    sys.exit(1)

linux = jobs["linux"]
if not isinstance(linux, dict):
    print("::error::ci.yml jobs.linux must be a mapping")
    sys.exit(1)
if has_skipping_condition(linux):
    print("::error::ci.yml jobs.linux must not set if:")
    sys.exit(1)
if linux.get("runs-on") != "ubuntu-24.04":
    print("::error::ci.yml jobs.linux runs-on must be ubuntu-24.04")
    sys.exit(1)

steps = linux.get("steps")
if not isinstance(steps, list):
    print("::error::ci.yml jobs.linux.steps must be a list")
    sys.exit(1)

test_net10 = None
for step in steps:
    if isinstance(step, dict) and step.get("name") == "test net10":
        test_net10 = step
        break
if test_net10 is None:
    print("::error::ci.yml jobs.linux must include step name: test net10")
    sys.exit(1)
if has_skipping_condition(test_net10):
    print("::error::ci.yml linux step 'test net10' must not set if:")
    sys.exit(2)
if has_continue_on_error(test_net10):
    print("::error::ci.yml linux step 'test net10' must not set continue-on-error")
    sys.exit(3)

run_text = step_run_text(test_net10)
code_text = strip_shell_comment_lines(run_text)
if "dotnet test" not in code_text or "GameClub.linux.slnf" not in code_text:
    print("::error::ci.yml linux 'test net10' must run dotnet test GameClub.linux.slnf")
    sys.exit(1)
if "-f net10.0" not in code_text and "-f net10" not in code_text:
    print("::error::ci.yml linux 'test net10' must target -f net10.0")
    sys.exit(1)
filters = extract_dotnet_test_filters(run_text)
if not filters:
    print("::error::ci.yml linux 'test net10' must pass a --filter argument to dotnet test")
    sys.exit(1)
if not any(exclude_needle in f for f in filters):
    print(f"::error::ci.yml linux 'test net10' filter must exclude Category={probe_cat}")
    sys.exit(1)

for job_id, job in jobs.items():
    if job_id == "linux" or not isinstance(job, dict):
        continue
    for step in job.get("steps") or []:
        other_filters = extract_dotnet_test_filters(step_run_text(step))
        if any(exclude_needle in f for f in other_filters):
            print(f"::error::ci.yml job '{job_id}' must not exclude Category={probe_cat}")
            sys.exit(4)

checks = load(checks_path)
cjobs = checks.get("jobs") if isinstance(checks, dict) else None
if not isinstance(cjobs, dict) or "shell_blank_race_windows_archive_proof" not in cjobs:
    print("::error::shell-blank-race-checks.yml must define jobs.shell_blank_race_windows_archive_proof")
    sys.exit(5)

proof = cjobs["shell_blank_race_windows_archive_proof"]
if not isinstance(proof, dict):
    print("::error::shell_blank_race_windows_archive_proof must be a mapping")
    sys.exit(5)
if has_skipping_condition(proof):
    print("::error::shell_blank_race_windows_archive_proof must not set if:")
    sys.exit(5)
if proof.get("runs-on") != "windows-2022":
    print("::error::shell_blank_race_windows_archive_proof runs-on must be windows-2022")
    sys.exit(5)

proof_steps = proof.get("steps")
if not isinstance(proof_steps, list):
    print("::error::shell_blank_race_windows_archive_proof.steps must be a list")
    sys.exit(5)

found_probe = False
for step in proof_steps:
    if has_skipping_condition(step) or has_continue_on_error(step):
        continue
    run = step_run_text(step)
    code = strip_shell_comment_lines(run)
    if "dotnet test" not in code or probe_fqn not in code:
        continue
    step_filters = extract_dotnet_test_filters(run)
    if any(exclude_needle in f for f in step_filters):
        continue
    found_probe = True
    break
if not found_probe:
    print(f"::error::shell-blank-race-checks.yml archive-proof job must run dotnet test {probe_fqn} without excluding Category={probe_cat}")
    sys.exit(6)

for job_id, job in cjobs.items():
    if not isinstance(job, dict):
        continue
    for step in job.get("steps") or []:
        run = step_run_text(step)
        code = strip_shell_comment_lines(run)
        if "dotnet test" not in code:
            continue
        if any(exclude_needle in f for f in extract_dotnet_test_filters(run)):
            print(f"::error::shell-blank-race-checks.yml job '{job_id}' must not exclude Category={probe_cat} from dotnet test")
            sys.exit(7)

print("SHELL-BLANK-RACE-CI-PROBE-POLICY-GUARD PASS")
sys.exit(0)
'@

$tmpPy = Join-Path ([IO.Path]::GetTempPath()) ("gcm-probe-policy-" + [Guid]::NewGuid().ToString("N") + ".py")
try {
    Set-Content -Path $tmpPy -Value $pyScript -Encoding utf8
    & python3 $tmpPy $ciYmlPath $checksYmlPath
    exit [int]$LASTEXITCODE
}
finally {
    Remove-Item -Force $tmpPy -ErrorAction SilentlyContinue
}
