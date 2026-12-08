#!/usr/bin/env bash
# Apply one r10 gate mutant, run killer test (expect fail), restore file, re-run (expect pass).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:$PATH"
PY="$ROOT/scripts/agent/k1-box-mutants"
W="$ROOT/"
G="${W}src/GameClub.Kiosk.Core/Guard/"
D="${G}InternetFirewallDriftDomain.cs"
S="${G}InternetFirewallMergedOffScriptBuilder.cs"
Wtests="${W}tests/GameClub.Kiosk.Core.Tests/"
PH="${Wtests}DriftCapturePesterHost.cs"
CI="${W}.github/workflows/ci.yml"
LOG="${1:?log file}"
mkdir -p "$(dirname "$LOG")"
exec >>"$LOG" 2>&1

run_test() {
  local filter="$1"
  scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "$filter"
}

apply_mut() {
  local PYDIR="$ROOT/scripts/agent/k1-box-mutants"
  python3 - "$@" "$PYDIR" <<'PY'
import sys
from pathlib import Path
sys.path.insert(0, sys.argv[6])
from mut_extra import extra
from mut_r9 import r9

W, G, S, D = sys.argv[1:5]
M = extra(S, D, G) + r9(S, D, G, W)
mid = sys.argv[5]
ent = [m for m in M if m[0] == mid]
if not ent:
    sys.exit(f"unknown {mid}")
_, f, old, new = ent[0]
p = Path(f)
s = p.read_text(encoding="utf-8")
if s.count(old) != 1:
    sys.exit(f"ANCHOR_COUNT {s.count(old)} for {mid}")
p.write_text(s.replace(old, new, 1), encoding="utf-8")
print("applied", mid, "to", f)
PY
}

mut="$2"
filter="$3"
file="$4"
echo "=== $mut RED ==="
apply_mut "$W/" "$G" "$S" "$D" "$mut"
if run_test "$filter"; then
  echo "FAIL: mutant $mut did not RED"
  git checkout -q HEAD -- "$file"
  exit 1
fi
git checkout -q HEAD -- "$file"
echo "=== $mut GREEN ==="
run_test "$filter"
echo "OK $mut"
