#!/usr/bin/env bash
# Fail if any file changed vs base lacks a final newline (S51-K1 B8).
set -euo pipefail
BASE="${1:?usage: check-branch-final-newlines.sh <base-sha>}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

if ! git cat-file -e "${BASE}^{commit}" 2>/dev/null; then
  echo "final newline check: ERROR base commit ${BASE} not found" >&2
  echo "hint: git fetch --unshallow, or fetch this commit from the remote" >&2
  exit 2
fi

files="$(git diff --name-only "${BASE}...HEAD")" || {
  echo "final newline check: ERROR cannot diff vs ${BASE}" >&2
  exit 2
}

missing=0
checked=0
if [ -n "$files" ]; then
  while IFS= read -r f; do
    [ -z "$f" ] && continue
    [ -f "$f" ] || continue
    checked=$((checked + 1))
    if [ -n "$(tail -c 1 "$f")" ]; then
      echo "missing final newline: $f"
      missing=$((missing + 1))
    fi
  done <<EOF
${files}
EOF
fi

if [ "$missing" -gt 0 ]; then
  echo "final newline check: FAILED ($missing files)"
  exit 1
fi
echo "final newline check: OK ($checked files checked)"
