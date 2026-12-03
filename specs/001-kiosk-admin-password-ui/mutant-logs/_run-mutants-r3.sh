#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
LOGDIR="$(dirname "$0")"
export GAMECLUB_TEST_DATABASE="Host=localhost;Port=55432;Database=gameclub_test_mutants_r3;Username=gameclub;Password=gameclub"

mutant() {
  local id="$1" file="$2" desc="$3" filter="$4" proj="$5"
  local log="$LOGDIR/${id}.log"
  local diff="$LOGDIR/${id}-inject.diff"
  git diff -- "$file" > "$diff" || true
  {
    echo "=== $id RED: $desc ==="
    scripts/agent/test.sh "$proj" -c Release --filter "$filter" || true
    echo "=== $id GREEN (reverted) ==="
    git checkout -- "$file"
    scripts/agent/test.sh "$proj" -c Release --filter "$filter"
  } 2>&1 | tee "$log"
}

git checkout -- \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs \
  src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs \
  src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs \
  src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs \
  2>/dev/null || true

# M01 — empty old required (server)
sed -i 's/if (string.IsNullOrEmpty(oldPassword))/if (false \&\& string.IsNullOrEmpty(oldPassword))/' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M01-oldpw-required-skip-empty src/GameClub.Server/Kiosk/KioskCredentialService.cs "skip empty old check" \
  "FullyQualifiedName~oldpw_empty_or_missing" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (!PasswordMatches(entity, oldPassword))/if (false \&\& !PasswordMatches(entity, oldPassword))/' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M02-oldpw-wrong-skip-match src/GameClub.Server/Kiosk/KioskCredentialService.cs "skip wrong old" \
  "FullyQualifiedName~oldpw_wrong_old_returns_400" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/await audit.AppendAsync("kiosk.credential_old_password_failed"/\/\/ mutant await audit.AppendAsync("kiosk.credential_old_password_failed"/g' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M03-oldpw-no-failed-audit src/GameClub.Server/Kiosk/KioskCredentialService.cs "no failed audit" \
  "FullyQualifiedName~oldpw_wrong_old_returns_400" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (op.Role == UserRole.Manager && entity is not null)/if ((op.Role == UserRole.Manager || op.Role == UserRole.Owner) \&\& entity is not null)/' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M04-owner-no-bypass src/GameClub.Server/Kiosk/KioskCredentialService.cs "Owner needs old" \
  "FullyQualifiedName~oldpw_owner_can_change_without_old" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (string.IsNullOrEmpty(password) || password.Length < 6)/if (false)/' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M05-ins07-skip-format src/GameClub.Server/Kiosk/KioskCredentialService.cs "accept short pwd" \
  "FullyQualifiedName~ins07_format_rejections" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (password.Length > MaxPasswordLength)/if (false \&\& password.Length > MaxPasswordLength)/' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M05b-max-length-cap src/GameClub.Server/Kiosk/KioskCredentialService.cs "no max length" \
  "FullyQualifiedName~oldpw_password_length_129" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
python3 -c "from pathlib import Path; p=Path('src/GameClub.Server/Kiosk/KioskCredentialService.cs'); t=p.read_text(); t=t.replace('internal const string Wrong = \"رمز فعلی اشتباه است.\";', 'internal const string Wrong = \"DRIFT\";'); p.write_text(t)"
mutant M10-server-400-message src/GameClub.Server/Kiosk/KioskCredentialService.cs "400 message drift" \
  "FullyQualifiedName~oldpw_server_400_messages_exact_match" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (rows == 0)/if (false \&\& rows == 0)/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant F10-skip-conditional-update-rows0 src/GameClub.Server/Kiosk/KioskCredentialService.cs "F10 skip rows==0" \
  "FullyQualifiedName~oldpw_parallel_manager_puts" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/StatusCodes.Status409Conflict/StatusCodes.Status500InternalServerError/' \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/"kiosk_credential_conflict"/"kiosk_internal_error"/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant F10-create-race-not-409 src/GameClub.Server/Kiosk/KioskCredentialService.cs "create race 500" \
  "FullyQualifiedName~oldpw_parallel_first_time" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
sed -i 's/ClearAllFields = true/ClearAllFields = false/' src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
mutant M06-put-401-no-clear src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "401 no clear" \
  "FullyQualifiedName~kioskpw_put_mapper_401" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
sed -i 's/FocusOldField = true/FocusOldField = false/' src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
mutant S8-old-wrong-no-focus src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "old wrong no focus" \
  "FullyQualifiedName~kioskpw_put_mapper_400_old_wrong|FullyQualifiedName~old_wrong_focuses" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
sed -i 's/SectionErrorNew = KioskPasswordStrings.ErrRole/SectionErrorNew = KioskPasswordStrings.ErrGeneric/' \
  src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
mutant M07-put-403-swap src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "403 generic" \
  "FullyQualifiedName~kioskpw_put_mapper_403" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
python3 -c "
from pathlib import Path
p=Path('src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs')
t=p.read_text()
t=t.replace('KioskPasswordStrings.ErrOffline','__O__').replace('KioskPasswordStrings.ErrGeneric','KioskPasswordStrings.ErrOffline').replace('__O__','KioskPasswordStrings.ErrGeneric')
p.write_text(t)
"
mutant M08-put-offline-generic-swap src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "put offline/generic swap" \
  "FullyQualifiedName~kioskpw_put_mapper_server_stopped|FullyQualifiedName~kioskpw_put_mapper_transient|FullyQualifiedName~save_transient" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs
python3 -c "
from pathlib import Path
p=Path('src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs')
t=p.read_text()
t=t.replace('KioskPasswordStrings.ErrOffline','__O__').replace('KioskPasswordStrings.ErrGeneric','KioskPasswordStrings.ErrOffline').replace('__O__','KioskPasswordStrings.ErrGeneric')
p.write_text(t)
"
mutant M09-login-offline-generic-swap src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs "login offline/generic swap" \
  "FullyQualifiedName~kioskpw_login_mapper_server_stopped|FullyQualifiedName~kioskpw_login_mapper_transient|FullyQualifiedName~login_when_server_stopped" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs
sed -i 's/string.IsNullOrWhiteSpace(serverMessage) ? KioskPasswordStrings.ErrLocked : serverMessage/KioskPasswordStrings.ErrGeneric/' \
  src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs
mutant S2-login-429-no-server-message src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs "429 no server msg" \
  "FullyQualifiedName~kioskpw_login_mapper_429" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
sed -i 's/if (_state.Model.Manager.Saving || _state.Model.Operator.Saving)/if (false \&\& (_state.Model.Manager.Saving || _state.Model.Operator.Saving))/' \
  src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
mutant F3-double-put-no-guard src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs "F3 no saving guard" \
  "FullyQualifiedName~parallel_save_sends_exactly_one_put" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
python3 -c "
from pathlib import Path
p = Path('src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs')
t = p.read_text()
t = t.replace('serverStopped: true);\n            _state.ApplyLogin(mapped);\n            return new KioskPasswordLoginAttemptResult { LoginError = mapped.Message };',
              'serverStopped: false);\n            _state.ApplyLogin(mapped);\n            return new KioskPasswordLoginAttemptResult { LoginError = mapped.Message };', 1)
p.write_text(t)
"
mutant F1-login-no-offline-catch src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs "F1 login offline branch disabled" \
  "FullyQualifiedName~login_when_server_stopped" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
python3 -c "
from pathlib import Path
p = Path('src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs')
t = p.read_text()
t = t.replace('serverStopped: true);\n            _state.ApplyPutResult(sectionRole, mapped);',
              'serverStopped: false);\n            _state.ApplyPutResult(sectionRole, mapped);', 1)
p.write_text(t)
"
mutant F2-save-no-offline-catch src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs "F2 save offline branch disabled" \
  "FullyQualifiedName~save_transient_failure|FullyQualifiedName~save.*server_stopped" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
sed -i 's/return hasPersian ? text : fallback;/return fallback;/' src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
mutant S1-english-server-msg-ignored src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "S1 always fallback" \
  "FullyQualifiedName~old_wrong_falls_back" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
sed -i 's/if (status.Failed)/if (false \&\& status.Failed)/' \
  src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
mutant S3-step2-before-get src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs "F6 skip GET gate" \
  "FullyQualifiedName~step2_only_after_credentials_get" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- \
  src/GameClub.Server/Kiosk/KioskCredentialService.cs \
  src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs \
  src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs \
  src/GameClub.Shell/KioskPasswords/KioskPasswordDialogService.cs
HOFF="${R3_HANDOFF:-/cursor/stores/self/handoff/kioskpw-a-r3}"
mkdir -p "$HOFF/mutant-logs"
cp -a "$(dirname "$0")"/*.{log,diff} "$HOFF/mutant-logs/" 2>/dev/null || true
echo done