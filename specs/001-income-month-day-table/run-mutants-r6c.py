#!/usr/bin/env python3
"""r6c N6 mutants on committed app.js."""
from __future__ import annotations

import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LOG = ROOT / "specs/001-income-month-day-table/mutant-runs-r6c.log"
JSDOM = ROOT / "tests/GameClub.Server.Tests/Scripts/income-month-table-selftest.mjs"
APP = ROOT / "src/GameClub.Server/wwwroot/operator/app.js"


@dataclass
class Probe:
    id: str
    orig: str


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def write(path: Path, text: str) -> None:
    path.write_text(text, encoding="utf-8")


def run_jsdom() -> tuple[int, str, str | None]:
    p = subprocess.run(["node", str(JSDOM)], cwd=ROOT, capture_output=True, text=True)
    out = p.stdout + p.stderr
    failed = None
    if p.returncode != 0:
        m = re.search(r"Error: (.+)", out)
        failed = f"jsdom:{m.group(1)}" if m else "jsdom:selftest failed"
    return p.returncode, out, failed


def apply(mid: str) -> Probe:
    orig = read(APP)
    text = orig
    if mid == "N6-stale-drop":
        old = "    if (seq !== im11aMonthlyIncomeLoadSeq) return;"
        new = "    /* N6-stale-drop */"
        if old not in text:
            raise SystemExit("N6-stale-drop anchor missing")
        text = text.replace(old, new)
    elif mid == "N6-blanket-bg":
        old = "    if (!skipErrorPaint) {\n      showError(msg);\n    }"
        new = "    if (!isBackground) {\n      showError(msg);\n    } /* N6-blanket-bg */"
        if old not in text:
            raise SystemExit("N6-blanket-bg anchor missing")
        text = text.replace(old, new)
    elif mid == "N6-suppress-no-catch-paint":
        old = "    onError(String(e.message || e));"
        new = "    /* N6-suppress-no-catch-paint */"
        if old not in text:
            raise SystemExit("N6-suppress-no-catch-paint anchor missing")
        text = text.replace(old, new, 1)
    else:
        raise SystemExit(f"unknown mutant {mid}")
    write(APP, text)
    return Probe(mid, orig)


def main() -> int:
    ids = sys.argv[1:] or ["N6-stale-drop", "N6-blanket-bg", "N6-suppress-no-catch-paint"]
    LOG.write_text("# income-11a r6c N6 mutants\n", encoding="utf-8")
    with LOG.open("a", encoding="utf-8") as log:
        for mid in ids:
            probe = apply(mid)
            log.write(f"\n######## {mid} RED ########\n")
            ec, out, failed = run_jsdom()
            log.write(out)
            log.write(f"{mid} RED ec={ec} failed={failed}\n")
            write(APP, probe.orig)
            log.write(f"######## {mid} GREEN ########\n")
            gec, gout, _ = run_jsdom()
            log.write(gout)
            log.write(f"{mid} GREEN ec={gec}\n")
            print(f"{mid} RED failed={failed} GREEN ec={gec}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())