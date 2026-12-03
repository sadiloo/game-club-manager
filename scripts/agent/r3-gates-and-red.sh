#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"
HOFF="${R3_HANDOFF:-/cursor/stores/bc-18d54d7a-84a3-5de8-b0fd-f98bde3a7823/handoff/kioskpw-a-r3}"
LOGS="$HOFF/logs"
mkdir -p "$LOGS"
P="gameclub_test_r3gate"
CS="Host=localhost;Port=55432;Database="
run_one() {
  local name="$1" proj="$2" cfg="$3" extra="${4:-}"
  export GAMECLUB_TEST_DATABASE="${CS}${P}_${name};Username=gameclub;Password=gameclub"
  echo "== $name $cfg ==" | tee "$LOGS/${name}-${cfg}.log"
  # shellcheck disable=SC2086
  scripts/agent/test.sh "$proj" -c "$cfg" $extra 2>&1 | tee -a "$LOGS/${name}-${cfg}.log"
}

run_one server-rel tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj Release
run_one server-dbg tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj Debug
run_one shell-rel tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj Release
run_one shell-dbg tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj Debug
run_one pkg tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj Release '--filter FullyQualifiedName~PackageRemoval'
run_one bill tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj Release
run_one core tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj Release

for db in "${P}_server-rel" "${P}_server-dbg" "${P}_shell-rel" "${P}_shell-dbg" "${P}_pkg" "${P}_bill" "${P}_core"; do
  psql "postgresql://gameclub:gameclub@localhost:55432/postgres" -c "DROP DATABASE IF EXISTS \"$db\";" 2>/dev/null || true
done

BASE_WT="/tmp/kioskpw-r3-base-26c03a5"
if [[ ! -d "$BASE_WT/.git" ]]; then
  git worktree add --detach "$BASE_WT" 26c03a5023e85e216648e740f72b949504ef37ce
fi

red_green() {
  local id="$1" filter="$2" proj="$3"
  export GAMECLUB_TEST_DATABASE="${CS}${P}_red_${id};Username=gameclub;Password=gameclub"
  (cd "$BASE_WT" && scripts/agent/test.sh "$proj" -c Release --filter "$filter" || true) >"$LOGS/red-${id}.log" 2>&1
  export GAMECLUB_TEST_DATABASE="${CS}${P}_green_${id};Username=gameclub;Password=gameclub"
  (cd "$ROOT" && scripts/agent/test.sh "$proj" -c Release --filter "$filter") >"$LOGS/green-${id}.log" 2>&1
  psql "postgresql://gameclub:gameclub@localhost:55432/postgres" -c "DROP DATABASE IF EXISTS \"${P}_red_${id}\";" 2>/dev/null || true
  psql "postgresql://gameclub:gameclub@localhost:55432/postgres" -c "DROP DATABASE IF EXISTS \"${P}_green_${id}\";" 2>/dev/null || true
}

red_green oldpw_parallel_first_time "FullyQualifiedName~oldpw_parallel_first_time" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj
red_green oldpw_password_length_128 "FullyQualifiedName~oldpw_password_length_128" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj
red_green oldpw_password_length_129 "FullyQualifiedName~oldpw_password_length_129" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj
red_green oldpw_parallel_manager "FullyQualifiedName~oldpw_parallel_manager_puts" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj
red_green dialog_parallel_put "FullyQualifiedName~parallel_save_sends_exactly_one_put" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj
red_green dialog_offline "FullyQualifiedName~login_when_server_stopped" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj
red_green dialog_get_gate "FullyQualifiedName~step2_only_after_credentials_get" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj
red_green shell_max128 "FullyQualifiedName~validator_accepts_password_length_128" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

echo "gates done" | tee "$LOGS/gates-done.txt"