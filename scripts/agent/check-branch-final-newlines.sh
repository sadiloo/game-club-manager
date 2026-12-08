#!/usr/bin/env bash
# Fail if any file changed vs base lacks a final newline (S51-K1 B8).
set -euo pipefail
BASE="${1:?usage: check-branch-final-newlines.sh <base-sha>}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"
missing=0
while IFS= read -r f; do
  [ -f "$f" ] || continue
  if [ -n "$(tail -c 1 "$f")" ]; then
    echo "missing final newline: $f"
    missing=$((missing + 1))
  fi
done < <(git diff --name-only "${BASE}...HEAD")
if [ "$missing" -gt 0 ]; then
  echo "final newline check: FAILED ($missing files)"
  exit 1
fi
echo "final newline check: OK"
