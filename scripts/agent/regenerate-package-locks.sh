#!/usr/bin/env bash
# Regenerate packages.lock.json for CI locked restore (SDK 10.0.403).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

find . -name packages.lock.json -not -path './.git/*' -delete
dotnet restore GameClub.slnx --force-evaluate -v q
dotnet restore step2/QaServerTests/QaServerTests.csproj --force-evaluate -v q
dotnet restore GameClub.slnx --locked-mode -v q
dotnet restore GameClub.linux.slnf --locked-mode -v q
echo "LOCK_REGEN_OK count=$(find . -name packages.lock.json -not -path './.git/*' | wc -l)"
