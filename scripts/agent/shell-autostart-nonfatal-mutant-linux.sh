#!/usr/bin/env bash
# Runs M2,M5,M7,M8,M17 unit-test killers on Linux (integration killers require Windows + WebView2).
set -euo pipefail
export PATH="${HOME}/.dotnet:${PATH}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"
PROJ="tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj"
AUT="$ROOT/src/GameClub.Shell/Shell/AutostartRegistry.cs"
TRAY="$ROOT/src/GameClub.Shell/Shell/ShellTrayHost.cs"
origAut="$(mktemp)"; origTray="$(mktemp)"
cp "$AUT" "$origAut"
cp "$TRAY" "$origTray"
restore() { cp "$origAut" "$AUT"; cp "$origTray" "$TRAY"; }
trap restore EXIT
# Re-sync originals after each killed mutant (sed mutates in place).
refresh_orig() { cp "$AUT" "$origAut"; cp "$TRAY" "$origTray"; }

kill_mutant() {
  local id="$1" killer="$2" filter="$3"
  shift 3
  "$@"
  if scripts/agent/test.sh "$PROJ" --filter "$filter" >/tmp/mutant-"$id".log 2>&1; then
    echo "MUTANT_ROW id=$id result=SURVIVED killer=$killer"
    exit 1
  fi
  echo "MUTANT_ROW id=$id result=KILLED killer=$killer"
  restore
  refresh_orig
}

kill_mutant M2 try_ensure_Uae "FullyQualifiedName~try_ensure_default_on_logs_register_failed_when_set_throws" \
  sed -i 's/UnauthorizedAccessException or SecurityException or IOException/IOException/' "$AUT"

kill_mutant M5 try_ensure_log "FullyQualifiedName~try_ensure_default_on_logs_register_failed_when_set_throws" \
  sed -i 's/LogRegisterFailed(ex);//' "$AUT"

kill_mutant M7 SecurityException_matrix "FullyQualifiedName~try_set_enabled_logs_register_failed_for_fault_types" \
  sed -i 's/UnauthorizedAccessException or SecurityException or IOException/UnauthorizedAccessException or IOException/' "$AUT"

kill_mutant M8 IOException_matrix "FullyQualifiedName~try_set_enabled_logs_register_failed_for_fault_types" \
  sed -i 's/UnauthorizedAccessException or SecurityException or IOException/UnauthorizedAccessException or SecurityException/' "$AUT"

kill_mutant M17 opt_out_unguarded "FullyQualifiedName~try_set_enabled_survives_fault_on_delete_when_disabling" \
  perl -0pi -e 's/internal static bool TrySetEnabled\(bool enabled\)\s*\{\s*try\s*\{\s*SetEnabled\(enabled\);\s*return true;\s*\}\s*catch \(Exception ex\) when \(IsRegistryIoFault\(ex\)\)\s*\{\s*LogRegisterFailed\(ex\);\s*return false;\s*\}\s*\}/internal static bool TrySetEnabled(bool enabled) { SetEnabled(enabled); return true; }/s' "$AUT"

echo "MUTANT_LINUX_OK unit killers M2,M5,M7,M8,M17 (M1,M3,M4,M6,M9-M18 need Windows integration)"
