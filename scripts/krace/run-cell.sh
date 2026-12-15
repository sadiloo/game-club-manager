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
SUMMARY_FILE="${KRACE_SUMMARY_FILE:-}"

cleanup() {
  for pid in "${STRESS_PIDS[@]}"; do
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
  done
}
trap cleanup EXIT

parse_iteration_log() {
  local log="$1"
  local fw_line executed passed failed
  fw_line=$(grep -E '^KRACE_TEST_FRAMEWORK ' "$log" | tail -1 || true)
  if [[ -z "$fw_line" ]]; then
    echo "KRACE_FAIL iteration=parse cell=$CELL reason=missing_framework_line"
    return 1
  fi
  local fw="${fw_line#KRACE_TEST_FRAMEWORK }"
  if [[ "$TFM" == "net48" && "$fw" != .NET\ Framework\ 4.8* ]]; then
    echo "KRACE_FAIL iteration=parse cell=$CELL reason=framework_mismatch got=$fw"
    return 1
  fi
  if [[ "$TFM" == "net10.0" && "$fw" != .NET\ 10* ]]; then
    echo "KRACE_FAIL iteration=parse cell=$CELL reason=framework_mismatch got=$fw"
    return 1
  fi
  executed=$(grep -Eo 'Total tests: [0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+' || echo 0)
  passed=$(grep -Eo 'Passed: [0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+' || echo 0)
  failed=$(grep -Eo 'Failed: [0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+' || echo 0)
  if [[ "$executed" -ne 1 || "$passed" -ne 1 || "$failed" -ne 0 ]]; then
    echo "KRACE_FAIL iteration=parse cell=$CELL reason=test_count executed=$executed passed=$passed failed=$failed"
    return 1
  fi
  echo "$fw"
  return 0
}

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
validated=0
last_fw=""
end=$((RUN_OFFSET + RUNS))
i=$((RUN_OFFSET + 1))
while [[ "$i" -le "$end" ]]; do
  set +e
  KRACE_DIAG=0 dotnet test "$PROJ_ROOT/tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj" \
    -c Release -f "$TFM" --nologo \
    --filter "$FILTER_ORIGINAL" \
    --logger "console;verbosity=normal" >"/tmp/krace-run-$i.log" 2>&1
  rc=$?
  set -e
  if [[ "$rc" -ne 0 ]]; then
    fails=$((fails + 1))
    echo "KRACE_FAIL iteration=$i cell=$CELL offset=$RUN_OFFSET tfm=$TFM"
    KRACE_DIAG=1 KRACE_CELL="$CELL" dotnet test "$PROJ_ROOT/tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj" \
      -c Release -f "$TFM" --nologo \
      --filter "$FILTER_TRACE" \
      --logger "console;verbosity=normal" 2>&1 | tee -a "/tmp/krace-fail-$i.log" || true
  else
    if fw=$(parse_iteration_log "/tmp/krace-run-$i.log"); then
      validated=$((validated + 1))
      last_fw="$fw"
    else
      fails=$((fails + 1))
      echo "KRACE_FAIL iteration=$i cell=$CELL offset=$RUN_OFFSET tfm=$TFM reason=validation"
    fi
  fi
  i=$((i + 1))
done

echo "KRACE_SHARD_SUMMARY cell=$CELL shard_offset=$RUN_OFFSET validated=$validated executed=$validated passed=$((validated)) failed=$fails framework=${last_fw:-unknown}"
echo "KRACE cell=$CELL runs=$RUNS offset=$RUN_OFFSET fail=$fails validated=$validated tfm=$TFM"
if [[ -n "$SUMMARY_FILE" ]]; then
  echo "KRACE_SHARD_SUMMARY cell=$CELL shard_offset=$RUN_OFFSET validated=$validated executed=$validated passed=$((validated)) failed=$fails framework=${last_fw:-unknown}" >>"$SUMMARY_FILE"
fi
if [[ "$fails" -gt 0 || "$validated" -ne "$RUNS" ]]; then
  exit 1
fi
