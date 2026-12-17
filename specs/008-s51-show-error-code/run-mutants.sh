#!/usr/bin/env bash
# LOCKED mutant kill runner for S51 show-error-code. Not used from YAML.
set -euo pipefail
ROOT="$(CDPATH="" cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"
export PATH="${HOME}/.dotnet:${HOME}/.dotnet/tools:${PATH:-}"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export GAMECLUB_TEST_DATABASE="${GAMECLUB_TEST_DATABASE:-Host=localhost;Port=55432;Database=postgres;Username=postgres;Password=postgres}"

PASS_FILTER='FullyQualifiedName~S51_ShowErrorCode'
BACKUP_DIR=$(mktemp -d)
trap 'rm -rf "$BACKUP_DIR"' EXIT

die() { echo "MUTANT-FAIL: $*" >&2; exit 1; }

backup() {
  local f="$1"
  mkdir -p "$BACKUP_DIR/$(dirname "$f")"
  cp -a "$f" "$BACKUP_DIR/$f"
}

restore() {
  local f
  for f in "$@"; do
    cp -a "$BACKUP_DIR/$f" "$f"
  done
}

run_filter() {
  local filter="$1"
  local log="$2"
  # Force rebuild so restored sources are not masked by stale Server.dll / test shadow-copy.
  rm -rf src/GameClub.Server/bin src/GameClub.Server/obj \
    tests/GameClub.Server.Tests/bin tests/GameClub.Server.Tests/obj
  scripts/agent/build.sh src/GameClub.Server/GameClub.Server.csproj >/tmp/mutant-build.log 2>&1 || {
    cat /tmp/mutant-build.log >&2
    die "build failed before filter $filter"
  }
  scripts/agent/test.sh tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj --filter "$filter" >"$log" 2>&1 || true
  if rg -q 'Passed!  - Failed: +0,' "$log"; then
    return 0
  fi
  return 1
}

expect_fail() {
  local id="$1" filter="$2" log="/tmp/mutant-${1}.log"
  echo "=== $id expect FAIL ($filter) ==="
  if run_filter "$filter" "$log"; then
    die "$id: test unexpectedly PASSED under mutant"
  fi
  echo "$id: killed (test failed as expected). log=$log"
  rg -n 'Error Message:|Assert\.|Failed |S51-SHOW-CODE assert' "$log" | head -25 || true
}

expect_pass_baseline() {
  local log=/tmp/mutant-baseline.log
  echo "=== baseline expect PASS ==="
  run_filter "$PASS_FILTER" "$log" || {
    tail -40 "$log" || true
    die "baseline S51_ShowErrorCode suite failed; see $log"
  }
  echo "baseline ok"
}

expect_pass_baseline

# ---- M-DEFAULT-ON ----
backup src/GameClub.Server/Data/Entities/ShiftEntities.cs
perl -i -pe 's/public bool ShowErrorCode \{ get; set; \}/public bool ShowErrorCode { get; set; } = true;/' \
  src/GameClub.Server/Data/Entities/ShiftEntities.cs
expect_fail M-DEFAULT-ON 'FullyQualifiedName~show_error_code_entity_defaults_off'
restore src/GameClub.Server/Data/Entities/ShiftEntities.cs

# ---- M-FORMAT-WHILE-OFF ----
backup src/GameClub.Server/Operator/OperatorErrorDisplay.cs
backup src/GameClub.Server/wwwroot/operator/app.js
# Invert OFF guard so format still runs when setting is OFF (keeps code reachable for compile).
perl -i -0pe 's/if \(!settingOn\)\s*\{\s*return message;\s*\}/if (settingOn && false)\n        {\n            return message;\n        }/' \
  src/GameClub.Server/Operator/OperatorErrorDisplay.cs
perl -i -pe 's/if \(!settingOn\) return message;/if (settingOn \&\& false) return message;/' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail M-FORMAT-WHILE-OFF 'FullyQualifiedName~S51_ShowErrorCodeJsTests|FullyQualifiedName~format_off_returns_message'
restore src/GameClub.Server/Operator/OperatorErrorDisplay.cs src/GameClub.Server/wwwroot/operator/app.js

# ---- M-FORMAT-WRONG ----
backup src/GameClub.Server/Operator/OperatorErrorDisplay.cs
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/return message \+ " \(کد: " \+ code \+ "\)";/return message + " [" + code + "]";/' \
  src/GameClub.Server/Operator/OperatorErrorDisplay.cs
perl -i -pe 's/return message \+ " \(کد: " \+ code \+ "\)";/return message + " [" + code + "]";/' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail M-FORMAT-WRONG 'FullyQualifiedName~format_on_approved_example|FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/Operator/OperatorErrorDisplay.cs src/GameClub.Server/wwwroot/operator/app.js

# ---- M-C7-REMOVED ----
backup src/GameClub.Server/Operator/OperatorErrorDisplay.cs
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -0pe 's/if \(string\.IsNullOrWhiteSpace\(code\)\)\s*\{\s*return message;\s*\}//' \
  src/GameClub.Server/Operator/OperatorErrorDisplay.cs
perl -i -pe 's/if \(code == null \|\| String\(code\)\.trim\(\) === ""\) return message;//' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail M-C7-REMOVED 'FullyQualifiedName~format_on_missing_code|FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/Operator/OperatorErrorDisplay.cs src/GameClub.Server/wwwroot/operator/app.js

# ---- M-AUTH-REMOVED ----
backup src/GameClub.Server/Operator/OperatorShiftCloseService.cs
python3 <<'PY'
from pathlib import Path
p = Path("src/GameClub.Server/Operator/OperatorShiftCloseService.cs")
t = p.read_text()
old = '''        if (op.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Only a manager may change cafe settings.");
        }

        var row = await db.BranchCafeSettings.FirstOrDefaultAsync(ct);'''
# Only strip the first occurrence inside UpdateSettingsAsync (after showErrorCode param).
idx = t.find("bool? showErrorCode")
if idx < 0:
    raise SystemExit("showErrorCode param missing")
sub = t[idx:]
pos = sub.find(old)
if pos < 0:
    raise SystemExit("auth block not found after showErrorCode param")
sub2 = sub[:pos] + sub[pos+len(old):].replace(
    "var row = await db.BranchCafeSettings.FirstOrDefaultAsync(ct);",
    "var row = await db.BranchCafeSettings.FirstOrDefaultAsync(ct);",
    1)
# Actually we removed auth and the "var row" line was part of old — re-add var row
replacement = "        var row = await db.BranchCafeSettings.FirstOrDefaultAsync(ct);"
sub2 = sub[:pos] + replacement + sub[pos+len(old):]
p.write_text(t[:idx] + sub2)
print("auth removed in UpdateSettingsAsync")
PY
expect_fail M-AUTH-REMOVED 'FullyQualifiedName~operator_cannot_put_show_error_code'
restore src/GameClub.Server/Operator/OperatorShiftCloseService.cs

# ---- M-MIDDLEWARE-CHANGED ----
backup src/GameClub.Server/Middleware/ApiMiddleware.cs
perl -i -pe 's/\["message"\] = message,/["message"] = message, ["showErrorCodeLeak"] = true,/' \
  src/GameClub.Server/Middleware/ApiMiddleware.cs
expect_fail M-MIDDLEWARE-CHANGED 'FullyQualifiedName~bt_c4_api_error_json_unchanged'
restore src/GameClub.Server/Middleware/ApiMiddleware.cs

# ---- M-STATE-OMIT ----
backup src/GameClub.Server/Operator/OperatorShiftCloseService.cs
perl -i -pe 's/^\s*settings\.ShowErrorCode,\n//' src/GameClub.Server/Operator/OperatorShiftCloseService.cs
expect_fail M-STATE-OMIT 'FullyQualifiedName~shift_state_includes_show_error_code_false'
restore src/GameClub.Server/Operator/OperatorShiftCloseService.cs

# ---- M-PUT-DROP ----
backup src/GameClub.Server/Operator/OperatorShiftCloseService.cs
python3 <<'PY'
from pathlib import Path
p = Path("src/GameClub.Server/Operator/OperatorShiftCloseService.cs")
t = p.read_text()
old = '''        if (showErrorCode is bool show)
        {
            row.ShowErrorCode = show;
        }
'''
if old not in t:
    raise SystemExit('put block missing')
p.write_text(t.replace(old, '', 1))
PY
expect_fail M-PUT-DROP 'FullyQualifiedName~manager_put_show_error_code_persists'
restore src/GameClub.Server/Operator/OperatorShiftCloseService.cs

# ---- M-FREEIDLE-TOUCHED ----
backup src/GameClub.Server/wwwroot/operator/app.js
python3 <<'PY'
from pathlib import Path
p = Path("src/GameClub.Server/wwwroot/operator/app.js")
t = p.read_text()
old = '''function kioskOpFreeIdleErrorMessage(code, message) {
  if (code === "free_idle_forbidden") return KIOSK_OP_FREE_IDLE_ERR_FORBIDDEN;
  if (code === "free_idle_invalid") return KIOSK_OP_FREE_IDLE_ERR_INVALID;
  if (typeof message === "string" && message.length > 0 && !message.startsWith("mgr.")) return message;
  return "ذخیره نشد. دوباره امتحان کنید.";
}'''
new = '''function kioskOpFreeIdleErrorMessage(code, message) {
  if (code === "free_idle_forbidden") return KIOSK_OP_FREE_IDLE_ERR_FORBIDDEN;
  if (code === "free_idle_invalid") return KIOSK_OP_FREE_IDLE_ERR_INVALID;
  if (typeof message === "string" && message.length > 0 && !message.startsWith("mgr.")) {
    return message + " (کد: " + code + ")";
  }
  return "ذخیره نشد. دوباره امتحان کنید.";
}'''
if old not in t:
    raise SystemExit('kioskOpFreeIdleErrorMessage block not found for mutant')
p.write_text(t.replace(old, new, 1))
PY
echo "=== M-FREEIDLE-TOUCHED expect FAIL ==="
if run_filter 'FullyQualifiedName~S51_ShowErrorCodeJsTests' /tmp/mutant-M-FREEIDLE-TOUCHED.log; then
  restore src/GameClub.Server/wwwroot/operator/app.js
  die "M-FREEIDLE-TOUCHED: test unexpectedly PASSED under mutant"
fi
echo "M-FREEIDLE-TOUCHED: killed (test failed as expected). log=/tmp/mutant-M-FREEIDLE-TOUCHED.log"
rg -n 'Error Message:|S51-SHOW-CODE assert|Failed ' /tmp/mutant-M-FREEIDLE-TOUCHED.log | head -25 || true
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- M-LABEL-WRONG ----
backup src/GameClub.Server/wwwroot/operator/index.html
perl -i -pe 's/نمایش کد خطا/نمایش کد/' src/GameClub.Server/wwwroot/operator/index.html
expect_fail M-LABEL-WRONG 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/index.html

# ---- X-LABEL-HELPER-TEXT-ADDED (r2) ----
backup src/GameClub.Server/wwwroot/operator/index.html
python3 <<'PY'
from pathlib import Path
p = Path("src/GameClub.Server/wwwroot/operator/index.html")
t = p.read_text()
old = '<label><input type="checkbox" id="showErrorCodeToggle" /> نمایش کد خطا</label>'
new = old + '<span class="muted">با روشن کردن این گزینه کد خطا هم نمایش داده می‌شود.</span>'
if old not in t:
    raise SystemExit('showErrorCode label missing for helper mutant')
p.write_text(t.replace(old, new, 1))
PY
expect_fail X-LABEL-HELPER-TEXT-ADDED 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/index.html

# ---- X-JS-DEFAULT-ON (r2) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/var showErrorCodeOn = false;/var showErrorCodeOn = true;/' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-JS-DEFAULT-ON 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- X-STATE-READ-DROPPED (r2) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/^  showErrorCodeOn = !!state\.showErrorCode;\n//' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-STATE-READ-DROPPED 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- X-PUT-BODY-DROPPED (r2) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/^      showErrorCode,\n//' src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-PUT-BODY-DROPPED 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- X-SAVE-CACHE-DROPPED (r2) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/^  showErrorCodeOn = !!showErrorCode;\n//' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-SAVE-CACHE-DROPPED 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- X-TOGGLE-HYDRATE-DROPPED (r2) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/if \(showCode\) showCode\.checked = !!state\.showErrorCode;//' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-TOGGLE-HYDRATE-DROPPED 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- X-API-FORMAT-CALL-REMOVED (still killed) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/^    msg = formatOperatorErrorDisplay\(msg, code, showErrorCodeOn\);\n//' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-API-FORMAT-CALL-REMOVED 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

# ---- X-API-FLAG-CONST-TRUE (still killed) ----
backup src/GameClub.Server/wwwroot/operator/app.js
perl -i -pe 's/msg = formatOperatorErrorDisplay\(msg, code, showErrorCodeOn\);/msg = formatOperatorErrorDisplay(msg, code, true);/' \
  src/GameClub.Server/wwwroot/operator/app.js
expect_fail X-API-FLAG-CONST-TRUE 'FullyQualifiedName~S51_ShowErrorCodeJsTests'
restore src/GameClub.Server/wwwroot/operator/app.js

expect_pass_baseline
echo "ALL MUTANTS KILLED AND REVERTED"
