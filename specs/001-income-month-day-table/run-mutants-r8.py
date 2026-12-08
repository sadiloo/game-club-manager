#!/usr/bin/env python3
"""r8 mutants: X3 (t16), J6-byOperator (selftest)."""
from __future__ import annotations

import os
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LOG = ROOT / "specs/001-income-month-day-table/mutant-runs-r8.log"
TEST_PROJ = ROOT / "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj"
JSDOM = ROOT / "tests/GameClub.Server.Tests/Scripts/income-month-table-selftest.mjs"
PENDING = ROOT / "src/GameClub.Server/Operator/IncomeMonthDayPending.cs"
APP = ROOT / "src/GameClub.Server/wwwroot/operator/app.js"


@dataclass
class Probe:
    id: str
    paths: dict[Path, str]
    ui: bool
    filter_expr: str


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def write(path: Path, text: str) -> None:
    path.write_text(text, encoding="utf-8")


def run(filter_expr: str, ui: bool) -> tuple[int, str, str | None]:
    env = os.environ.copy()
    if "GAMECLUB_TEST_DATABASE" not in env:
        env["GAMECLUB_TEST_DATABASE"] = (
            f"Host=localhost;Port=55432;Database=gameclub_test_mut_{os.getpid()};"
            "Username=gameclub;Password=gameclub"
        )
    if ui:
        p = subprocess.run(["node", str(JSDOM)], cwd=ROOT, env=env, capture_output=True, text=True)
        out = p.stdout + p.stderr
        failed = None
        if p.returncode != 0:
            m = re.search(r"Error: (.+)", out)
            failed = f"jsdom:{m.group(1)}" if m else "jsdom failed"
        return p.returncode, out, failed
    subprocess.run(
        ["scripts/agent/build.sh", "src/GameClub.Server/GameClub.Server.csproj"],
        cwd=ROOT,
        env=env,
        capture_output=True,
        text=True,
    )
    p = subprocess.run(
        ["scripts/agent/test.sh", str(TEST_PROJ), "--filter", filter_expr],
        cwd=ROOT,
        env=env,
        capture_output=True,
        text=True,
    )
    out = p.stdout + p.stderr
    failed = None
    for line in out.splitlines():
        if "Failed " in line and "GameClub.Server.Tests" in line:
            m = re.search(r"Failed\s+(\S+)\s+\[", line)
            if m:
                failed = m.group(1)
                break
    return p.returncode, out, failed


def apply(mid: str) -> Probe:
    if mid == "X3":
        orig = read(PENDING)
        text = orig.replace(
            "&& p.ConfirmationStatus == PaymentConfirmationStatus.Pending",
            "&& p.ConfirmationStatus != PaymentConfirmationStatus.Rejected",
        )
        write(PENDING, text)
        return Probe("X3", {PENDING: orig}, False, "FullyQualifiedName~im11a_t16")
    if mid == "J6-byOperator":
        orig = read(APP)
        text = orig.replace(
            "const byOperator = (merged.byOperator || []).map((o) => [o.operatorId, breakdownCell(o.receivedMoneyToman)]);",
            "const byOperator = (merged.byOperator || []).map((o) => ["
            "o.operatorId, formatAmount ? (o.receivedMoneyToman ?? 0) : breakdownCell(o.receivedMoneyToman)]); /* J6 */",
        )
        write(APP, text)
        return Probe("J6-byOperator", {APP: orig}, True, "FullyQualifiedName~im11a_t9")
    raise SystemExit(f"unknown mutant {mid}")


def main() -> int:
    ids = sys.argv[1:] or ["X3", "J6-byOperator"]
    LOG.write_text("# income-11a r8 mutants\n", encoding="utf-8")
    with LOG.open("a", encoding="utf-8") as log:
        for mid in ids:
            probe = apply(mid)
            log.write(f"\n######## {mid} RED ########\n")
            ec, out, failed = run(probe.filter_expr, probe.ui)
            log.write(out)
            log.write(f"{mid} RED ec={ec} failed={failed}\n")
            for path, orig in probe.paths.items():
                write(path, orig)
            log.write(f"######## {mid} GREEN ########\n")
            gec, gout, _ = run(probe.filter_expr, probe.ui)
            log.write(gout)
            log.write(f"{mid} GREEN ec={gec}\n")
            print(f"{mid} RED failed={failed} GREEN ec={gec}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())