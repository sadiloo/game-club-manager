#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
LOGDIR="$(dirname "$0")"
export GAMECLUB_TEST_DATABASE="Host=localhost;Port=55432;Database=gameclub_test_mutants;Username=gameclub;Password=gameclub"

mutant() {
  local id="$1" file="$2" desc="$3" filter="$4" proj="$5"
  local log="$LOGDIR/${id}.log"
  {
    echo "=== $id RED: $desc ==="
    scripts/agent/test.sh "$proj" -c Release --filter "$filter" || true
    echo "=== $id GREEN (reverted) ==="
    git checkout -- "$file"
    scripts/agent/test.sh "$proj" -c Release --filter "$filter"
  } 2>&1 | tee "$log"
}

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs 2>/dev/null || true

sed -i 's/if (string.IsNullOrEmpty(oldPassword))/if (false \&\& string.IsNullOrEmpty(oldPassword))/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/PasswordMatches(entity, oldPassword)/PasswordMatches(entity, oldPassword ?? "")/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M01-oldpw-required-skip-empty src/GameClub.Server/Kiosk/KioskCredentialService.cs "skip empty old check" "FullyQualifiedName~oldpw_empty_or_missing" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (!PasswordMatches(entity, oldPassword))/if (false \&\& !PasswordMatches(entity, oldPassword))/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M02-oldpw-wrong-skip-match src/GameClub.Server/Kiosk/KioskCredentialService.cs "skip wrong old" "FullyQualifiedName~oldpw_wrong_old_returns_400" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/await audit.AppendAsync("kiosk.credential_old_password_failed"/\/\/ mutant await audit.AppendAsync("kiosk.credential_old_password_failed"/g' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M03-oldpw-no-failed-audit src/GameClub.Server/Kiosk/KioskCredentialService.cs "no failed audit" "FullyQualifiedName~oldpw_wrong_old_returns_400" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (op.Role == UserRole.Manager && entity is not null)/if ((op.Role == UserRole.Manager || op.Role == UserRole.Owner) \&\& entity is not null)/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M04-owner-no-bypass src/GameClub.Server/Kiosk/KioskCredentialService.cs "Owner needs old" "FullyQualifiedName~oldpw_owner_can_change_without_old" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
sed -i 's/if (string.IsNullOrEmpty(password) || password.Length < 6)/if (false)/' src/GameClub.Server/Kiosk/KioskCredentialService.cs
mutant M05-ins07-skip-format src/GameClub.Server/Kiosk/KioskCredentialService.cs "accept short pwd" "FullyQualifiedName~ins07_format_rejections" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs
python3 -c "from pathlib import Path; p=Path('src/GameClub.Server/Kiosk/KioskCredentialService.cs'); t=p.read_text(); t=t.replace('internal const string Wrong = \"رمز فعلی اشتباه است.\";', 'internal const string Wrong = \"DRIFT\";'); p.write_text(t)"
mutant M10-server-400-message src/GameClub.Server/Kiosk/KioskCredentialService.cs "400 message drift" "FullyQualifiedName~oldpw_server_400_messages_exact_match" tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
sed -i 's/ClearAllFields = true/ClearAllFields = false/' src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
mutant M06-put-401-no-clear src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "401 no clear" "FullyQualifiedName~kioskpw_put_mapper_401" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
sed -i 's/SectionErrorNew = KioskPasswordStrings.ErrRole/SectionErrorNew = KioskPasswordStrings.ErrGeneric/' src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
mutant M07-put-403-swap src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "403 generic" "FullyQualifiedName~kioskpw_put_mapper_403" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs
python3 -c "
from pathlib import Path
p=Path('src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs')
t=p.read_text()
t=t.replace('KioskPasswordStrings.ErrOffline','__O__').replace('KioskPasswordStrings.ErrGeneric','KioskPasswordStrings.ErrOffline').replace('__O__','KioskPasswordStrings.ErrGeneric')
p.write_text(t)
"
mutant M08-put-offline-generic-swap src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs "put offline/generic swap" "FullyQualifiedName~kioskpw_put_mapper_server_stopped|FullyQualifiedName~kioskpw_put_mapper_transient" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs
python3 -c "
from pathlib import Path
p=Path('src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs')
t=p.read_text()
t=t.replace('KioskPasswordStrings.ErrOffline','__O__').replace('KioskPasswordStrings.ErrGeneric','KioskPasswordStrings.ErrOffline').replace('__O__','KioskPasswordStrings.ErrGeneric')
p.write_text(t)
"
mutant M09-login-offline-generic-swap src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs "login offline/generic swap" "FullyQualifiedName~kioskpw_login_mapper_server_stopped|FullyQualifiedName~kioskpw_login_mapper_transient" tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj

git checkout -- src/GameClub.Server/Kiosk/KioskCredentialService.cs src/GameClub.Shell/KioskPasswords/KioskPasswordPutMapper.cs src/GameClub.Shell/KioskPasswords/KioskPasswordLoginMapper.cs
echo done