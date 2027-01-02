#!/usr/bin/env python3
"""Drop erroneous Direct Microsoft.NETFramework.ReferenceAssemblies from lock files."""

from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

# csproj lists only ReferenceAssemblies.net48 on net48, not the meta package.
NET48_NET48_ONLY = (
    "tests/GameClub.Billing.Tests/GameClub.Billing.Tests.csproj",
    "tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj",
)

META = "Microsoft.NETFramework.ReferenceAssemblies"
NET48_KEY = ".NETFramework,Version=v4.8"


def prune_lock(lock_path: Path) -> bool:
    data = json.loads(lock_path.read_text(encoding="utf-8"))
    deps = data.get("dependencies", {})
    section = deps.get(NET48_KEY)
    if not section or META not in section or section[META].get("type") != "Direct":
        return False
    rel = lock_path.parent.relative_to(ROOT)
    csproj = str(rel / f"{rel.name}.csproj").replace("\\", "/")
    if csproj not in NET48_NET48_ONLY:
        return False
    del section[META]
    lock_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
    return True


def main() -> int:
    changed = 0
    for csproj in NET48_NET48_ONLY:
        lock_path = ROOT / Path(csproj).parent / "packages.lock.json"
        if not lock_path.is_file():
            print(f"missing lock: {lock_path}", file=sys.stderr)
            return 1
        if prune_lock(lock_path):
            changed += 1
    print(f"PRUNE_REF_ASSEMBLIES changed={changed}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
