#!/usr/bin/env bash
# 20 seeded full Kiosk.Core runs excluding MutantRed (S51-K1 gate B7).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
LOG_DIR="${1:-/tmp/k1-shuffle-logs}"
mkdir -p "$LOG_DIR"
cd "$ROOT"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:${PATH:-}"
SUMMARY="$LOG_DIR/shuffle-summary.txt"
: > "$SUMMARY"
scripts/agent/build.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj
for s in 101 202 303 404 505 606 707 808 909 1010 1111 1212 1313 1414 1515 1616 1717 1818 1919 2020; do
  export GATE_SHUFFLE_SEED="$s"
  if nice -n 10 scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj \
    --filter "Category!=MutantRed" > "$LOG_DIR/shuffle-$s.out" 2>&1; then
    rc=0
  else
    rc=$?
  fi
  line=$(grep -E 'Passed!|Failed!' "$LOG_DIR/shuffle-$s.out" | tail -1 || true)
  echo "seed=$s rc=$rc $line" >> "$SUMMARY"
done
echo SHUF_DONE >> "$SUMMARY"
