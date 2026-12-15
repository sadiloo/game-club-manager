#!/usr/bin/env bash
source /workspace/gate-k1-impl-r7-logs/env.sh
export CHECKPOINT_PWSH=/home/box/.dotnet/tools/pwsh
M=/workspace/gate-k1-r8/mut; L=/workspace/gate-k1-r8-logs/mutants
cd $M
FILT='FullyQualifiedName!~GuardInternetPipeFramingTests&FullyQualifiedName!~KioskRuntimeInternetApplyTests&Category!=MutantRed'
t(){ dotnet test tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj -c Release -f net10.0 --nologo -v q --filter "$FILT" ; }
git checkout -q -- . ; t > $L/baseline.log 2>&1; echo "rc=$?" >> $L/baseline.log
: > $L/summary.txt
for m in $(cat /workspace/gate-k1-impl-r7-logs/mutants/ids.txt | tr ' ' '\n' | head -25); do
  git checkout -q -- .
  python3 $L/mut.py $m > $L/$m.red.log 2>&1 || { echo "$m APPLY_FAILED" >> $L/summary.txt; continue; }
  git diff --stat >> $L/$m.red.log
  t >> $L/$m.red.log 2>&1; rc=$?
  k=$(grep -F "[FAIL]" $L/$m.red.log | sed 's/.*Tests\.//;s/ \[FAIL\]//' | sort -u | tr '\n' '|')
  echo "$m rc=$rc $(grep -E 'Passed!|Failed!|error CS' $L/$m.red.log | head -1 | cut -c1-70) KILLERS: $k" >> $L/summary.txt
done
git checkout -q -- . ; echo "clean=$(git status --porcelain | wc -l)" > $L/final-green.log; t >> $L/final-green.log 2>&1; echo "rc=$?" >> $L/final-green.log
echo ALLDONE >> $L/summary.txt
