#!/usr/bin/env bash
# Aggregate KRACE shard summaries: expect exactly 4 shards × 50 validated per cell.
set -euo pipefail

SUM_DIR="${1:-summaries}"
declare -A validated failed shard_seen

shopt -s nullglob
files=("$SUM_DIR"/krace-summary-*.txt)
if [ "${#files[@]}" -eq 0 ]; then
  echo "KRACE_AGGREGATE_FAIL no_summary_files"
  exit 1
fi

for f in "${files[@]}"; do
  base=$(basename "$f")
  # krace-summary-<slug>-sN.txt
  if [[ ! "$base" =~ ^krace-summary-(.+)-s([0-3])\.txt$ ]]; then
    echo "KRACE_AGGREGATE_FAIL bad_filename $base"
    exit 1
  fi
  slug="${BASH_REMATCH[1]}"
  shard="${BASH_REMATCH[2]}"
  key="${slug}:${shard}"
  if [[ -n "${shard_seen[$key]:-}" ]]; then
    echo "KRACE_AGGREGATE_FAIL duplicate_shard $base"
    exit 1
  fi
  shard_seen[$key]=1

  line=$(grep -E '^KRACE_SHARD_SUMMARY ' "$f" | tail -1 || true)
  if [[ -z "$line" ]]; then
    echo "KRACE_AGGREGATE_FAIL missing_summary_line $base"
    exit 1
  fi
  cell=$(echo "$line" | sed -n 's/.* cell=\([^ ]*\).*/\1/p' | sed 's|/s[0-9]*$||')
  v=$(echo "$line" | sed -n 's/.* validated=\([0-9]*\).*/\1/p')
  fl=$(echo "$line" | sed -n 's/.* failed=\([0-9]*\).*/\1/p')
  validated["$cell"]=$(( ${validated[$cell]:-0} + v ))
  failed["$cell"]=$(( ${failed[$cell]:-0} + fl ))
done

slug_to_cell() {
  case "$1" in
    net48-noload) echo "net48/noload" ;;
    net48-load) echo "net48/load" ;;
    net10.0-noload) echo "net10.0/noload" ;;
    net10.0-load) echo "net10.0/load" ;;
    linux-net10.0-load) echo "linux/net10.0/load" ;;
    *) echo "unknown/$1" ;;
  esac
}

for slug in net48-noload net48-load net10.0-noload net10.0-load linux-net10.0-load; do
  cell=$(slug_to_cell "$slug")
  count=0
  for shard in 0 1 2 3; do
    if [[ -n "${shard_seen[$slug:$shard]:-}" ]]; then
      count=$((count + 1))
    fi
  done
  if [ "$count" -ne 4 ]; then
    echo "KRACE_AGGREGATE_FAIL shard_count cell=$cell count=$count"
    exit 1
  fi
done

for cell in net48/noload net48/load net10.0/noload net10.0/load linux/net10.0/load; do
  v=${validated[$cell]:-0}
  fl=${failed[$cell]:-0}
  echo "KRACE_CELL $cell validated=$v fail=$fl"
  if [ "$v" -ne 200 ] || [ "$fl" -ne 0 ]; then
    echo "KRACE_AGGREGATE_FAIL cell=$cell"
    exit 1
  fi
done
