#!/usr/bin/env python3
"""Seeded 100-slot schedule: 50 MAIN + 50 HEAD (xUnit has no order shuffle for a one-test filter)."""
from __future__ import annotations

import argparse
import json
import random
import sys


def build_schedule(seed: int, n_per_tree: int = 50) -> list[dict]:
    slots = ([{"slot": i, "tree": "MAIN"} for i in range(n_per_tree)]
             + [{"slot": i + n_per_tree, "tree": "HEAD"} for i in range(n_per_tree)])
    rng = random.Random(seed)
    order = list(range(len(slots)))
    rng.shuffle(order)
    out = []
    for run_index, idx in enumerate(order):
        row = dict(slots[idx])
        row["run_index"] = run_index
        row["seed"] = seed
        out.append(row)
    return out


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--seed", type=int, default=20261208)
    ap.add_argument("--n", type=int, default=50, help="runs per tree")
    ap.add_argument("--json", action="store_true")
    args = ap.parse_args()
    schedule = build_schedule(args.seed, args.n)
    if args.json:
        json.dump(schedule, sys.stdout, indent=2)
        sys.stdout.write("\n")
    else:
        print(f"SEED={args.seed} N_PER_TREE={args.n} TOTAL={len(schedule)}")
        for row in schedule:
            print(f"{row['run_index']:03d} slot={row['slot']:03d} tree={row['tree']}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
