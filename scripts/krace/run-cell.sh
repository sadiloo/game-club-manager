#!/usr/bin/env bash
# KRACE cell runner: sharded iteration count, optional CPU stress sidecar.
set -euo pipefail

RUNS="${KRACE_RUNS:-200}"
RUN_OFFSET="${KRACE_RUN_OFFSET:-0}"
CELL="${KRACE_CELL:?KRACE_CELL required}"
TFM="${KRACE_TFM:-net10.0}"
PROJ_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
FILTER_ORIGINAL='FullyQualifiedName=GameClub.Kiosk.Core.Tests.KioskRuntimeInternetApplyTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
FILTER_TRACE='FullyQualifiedName=GameClub.Kiosk.Core.Tests.Krace.KraceInternetApplyReproTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
LOAD="${KRACE_LOAD:-0}"
STRESS_PIDS=()

cleanup() {
  for pid in "${STRESS_PIDS[@]}"; do
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
  done
}
trap cleanup EXIT

echo "KRACE_FRAMEWORK $(dotnet --info | head -1 || true)"

if [[ "$LOAD" == "1" ]]; then
  for _ in $(seq 1 "$(nproc)"); do
    while :; do :; done &
    STRESS_PIDS+=("$!")
  done
fi

if [[ "$TFM" == "net48" ]]; then
  dotnet build "$PROJ_ROOT/src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj" -c Release -f netstandard2.0 --nologo
fi

listed=$(dotnet test "$PROJ_ROOT/tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj" \
  -c Release -f "$TFM" --nologo --list-tests --filter "$FILTER_ORIGINAL" 2>/dev/null | grep -c 'PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap' || true)
if [[ "$listed" -lt 1 ]]; then
  echo "KRACE_TEST_DISCOVERY_COUNT 0"
  exit 1
fi

fails=0
end=$((RUN_OFFSET + RUNS))
i=$((RUN_OFFSET + 1))
while [[ "$i" -le "$end" ]]; do
  set +e
  KRACE_DIAG=0 dotnet test "$PROJ_ROOT/tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj" \
    -c Release -f "$TFM" --nologo \
    --filter "$FILTER_ORIGINAL" \
    --logger "console;verbosity=quiet" >"/tmp/krace-run-$i.log" 2>&1
  rc=$?
  set -e
  if [[ "$rc" -ne 0 ]]; then
    fails=$((fails + 1))
    echo "KRACE_FAIL iteration=$i cell=$CELL offset=$RUN_OFFSET tfm=$TFM"
    KRACE_DIAG=1 KRACE_CELL="$CELL" dotnet test "$PROJ_ROOT/tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj" \
      -c Release -f "$TFM" --nologo \
      --filter "$FILTER_TRACE" \
      --logger "console;verbosity=normal" 2>&1 | tee -a "/tmp/krace-fail-$i.log" || true
  fi
  i=$((i + 1))
done

echo "KRACE cell=$CELL runs=$RUNS offset=$RUN_OFFSET fail=$fails tfm=$TFM"
if [[ "$fails" -gt 0 ]]; then
  exit 1
fi