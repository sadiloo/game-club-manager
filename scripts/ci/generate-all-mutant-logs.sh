#!/usr/bin/env bash
# Generate C1 r7 mutant RED/GREEN logs (assertion failures only; no broken YAML sed).
set -euo pipefail
ROOT="$(git rev-parse --show-toplevel)"
LOG_DIR="${1:-$ROOT/handoff/c1-r7/mutants}"
PWSH="${PWSH:-pwsh}"
if ! command -v "$PWSH" >/dev/null 2>&1; then
  PWSH=/opt/pwsh/pwsh
fi
mkdir -p "$LOG_DIR"
exec "$PWSH" -NoProfile -File "$ROOT/scripts/ci/run-c1-r7-mutant-gate.ps1" -LogDir "$LOG_DIR" -ExpectedTotal 123