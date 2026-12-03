#!/usr/bin/env python3
"""Apply income-11a r5/r5b behavioural mutants, run kill filters, restore. Append to mutant-runs-r5.log."""
from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LOG = ROOT / "specs/001-income-month-day-table/mutant-runs-r5.log"
TEST_PROJ = ROOT / "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj"


@dataclass
class Mutant:
    id: str
    title: str
    paths: list[Path]
    backups: dict[Path, str]
    filter: str
    ui: bool = False


JSDOM = ROOT / "tests/GameClub.Server.Tests/Scripts/income-month-table-selftest.mjs"


def run_filter(filter_expr: str, ui: bool) -> tuple[int, str, str | None]:
    env = os.environ.copy()
    if "GAMECLUB_TEST_DATABASE" not in env:
        env["GAMECLUB_TEST_DATABASE"] = (
            f"Host=localhost;Port=55432;Database=gameclub_test_mut_{os.getpid()};"
            "Username=gameclub;Password=gameclub"
        )
    if ui:
        p = subprocess.run(
            ["node", str(JSDOM)],
            cwd=ROOT,
            env=env,
            capture_output=True,
            text=True,
        )
        out = p.stdout + p.stderr
        failed = None
        if p.returncode != 0:
            m = re.search(r"Error: (.+)", out)
            failed = f"jsdom:{m.group(1)}" if m else "jsdom:income-month-table-selftest failed"
        return p.returncode, out, failed
    subprocess.run(
        ["scripts/agent/build.sh", "src/GameClub.Server/GameClub.Server.csproj"],
        cwd=ROOT,
        env=env,
        capture_output=True,
        text=True,
    )
    cmd = ["scripts/agent/test.sh", str(TEST_PROJ), "--filter", filter_expr]
    p = subprocess.run(cmd, cwd=ROOT, env=env, capture_output=True, text=True)
    out = p.stdout + p.stderr
    failed = None
    for line in out.splitlines():
        if "Failed " in line and "GameClub.Server.Tests" in line:
            m = re.search(r"Failed\s+(\S+)\s+\[", line)
            if m:
                failed = m.group(1)
                break
        if line.startswith("  Failed GameClub.Server.Tests"):
            failed = line.strip().split()[1]
            break
    if failed is None and p.returncode != 0 and ": error " in out:
        return p.returncode, out, None
    return p.returncode, out, failed


def backup(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def restore(path: Path, text: str) -> None:
    path.write_text(text, encoding="utf-8")


def apply(id: str) -> Mutant:
  pending = ROOT / "src/GameClub.Server/Operator/IncomeMonthDayPending.cs"
  table = ROOT / "src/GameClub.Server/Operator/IncomeMonthDayTable.cs"
  app = ROOT / "src/GameClub.Server/wwwroot/operator/app.js"
  m: Mutant

  if id == "m13":
      text = backup(table)
      text = text.replace(
          """        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var monthly = await reports.MonthlyIncomeAsync(jalaliYear, jalaliMonth, ct);
        await buildCoordinator.AfterMonthlyBeforePendingAsync(ct);
        var monthPending = await pending.QueryMonthAsync(jalaliYear, jalaliMonth, ct);
        await tx.CommitAsync(ct);""",
          """        _ = await db.Database.CanConnectAsync(ct); /* m13 no RR tx */
        var monthly = await reports.MonthlyIncomeAsync(jalaliYear, jalaliMonth, ct);
        await buildCoordinator.AfterMonthlyBeforePendingAsync(ct);
        var monthPending = await pending.QueryMonthAsync(jalaliYear, jalaliMonth, ct);""",
      )
      table.write_text(text, encoding="utf-8")
      m = Mutant(id, "drop repeatable-read transaction", [table], {table: backup(table)}, "FullyQualifiedName~im11a_t11")
  elif id == "m14":
      text = backup(app)
      text = text.replace("if (seq !== im11aMonthlyIncomeLoadSeq) return;", "/* m14 */")
      app.write_text(text, encoding="utf-8")
      m = Mutant(id, "disable stale-response seq gate", [app], {app: backup(app)}, "FullyQualifiedName~im11a_t9", ui=True)
  elif id == "m15":
      text = backup(table)
      text = text.replace(
          "JalaliCalendar.EnsureExists(jalaliYear, jalaliMonth, lastDay);",
          "/* m15 skip last day */",
      )
      table.write_text(text, encoding="utf-8")
      m = Mutant(id, "skip last-day ValidateJalaliMonth", [table], {table: backup(table)}, "FullyQualifiedName~im11a_t12")
  elif id == "m16":
      text = backup(pending)
      text = text.replace(
          "        var (y1, m1, d1, y2, m2, d2) = WorkingDayBounds(jalaliYear, jalaliMonth);\n        return db.PaymentLines.AsNoTracking()\n",
          "        var (_y1, _m1, _d1, _y2, _m2, _d2) = WorkingDayBounds(jalaliYear, jalaliMonth);\n        return db.PaymentLines.AsNoTracking()\n",
      )
      text = text.replace(
          "                && (p.Invoice.WorkingDayYear > y1\n"
          "                    || (p.Invoice.WorkingDayYear == y1\n"
          "                        && (p.Invoice.WorkingDayMonth > m1\n"
          "                            || (p.Invoice.WorkingDayMonth == m1 && p.Invoice.WorkingDayDay >= d1))))\n"
          "                && (p.Invoice.WorkingDayYear < y2\n"
          "                    || (p.Invoice.WorkingDayYear == y2\n"
          "                        && (p.Invoice.WorkingDayMonth < m2\n"
          "                            || (p.Invoice.WorkingDayMonth == m2 && p.Invoice.WorkingDayDay <= d2))))",
          "                /* m16 SQL bound removed */",
      )
      pending.write_text(text, encoding="utf-8")
      m = Mutant(
          id,
          "drop SQL working-day bound",
          [pending],
          {pending: backup(pending)},
          "FullyQualifiedName~im11a_t18",
      )
  elif id == "X3":
      text = backup(pending)
      text = text.replace(
          "&& p.ConfirmationStatus == PaymentConfirmationStatus.Pending",
          "&& p.ConfirmationStatus != PaymentConfirmationStatus.Rejected",
      )
      pending.write_text(text, encoding="utf-8")
      m = Mutant(id, "Settled C2C counted as pending", [pending], {pending: backup(pending)}, "FullyQualifiedName~im11a_t15")
  elif id == "X4":
      text = backup(pending)
      text = text.replace(
          "            if (jalali.Year != jalaliYear || jalali.Month != jalaliMonth)\n            {\n                continue;\n            }\n",
          "            /* X4 drop jalali filter */\n",
      )
      pending.write_text(text, encoding="utf-8")
      m = Mutant(id, "year filter dropped in memory", [pending], {pending: backup(pending)}, "FullyQualifiedName~im11a_t10b|FullyQualifiedName~im11a_t15")
  elif id == "X5":
      text = backup(table)
      old = """        foreach (var name in AmountPropertyNames)
        {
            total[name] = ReadLong(root, name);
        }"""
      new = """        var lastSrc = dataByJalaliDay.GetValueOrDefault(daysInMonth);
        foreach (var name in AmountPropertyNames)
        {
            total[name] = lastSrc.ValueKind != JsonValueKind.Undefined ? ReadLong(lastSrc, name) : 0L;
        }"""
      if old not in text:
          raise SystemExit("X5 anchor missing")
      table.write_text(text.replace(old, new), encoding="utf-8")
      m = Mutant(id, "month total = last line", [table], {table: backup(table)}, "FullyQualifiedName~im11a_t2_total")
  elif id == "X6":
      text = backup(pending)
      text = text.replace(
          "byDay[jalali.Day] = MoneyMath.CheckedAdd(byDay.GetValueOrDefault(jalali.Day), line.AmountToman);",
          "byDay[jalali.Day] = line.AmountToman; /* X6 overwrite */",
      )
      pending.write_text(text, encoding="utf-8")
      m = Mutant(id, "same-day lines overwrite", [pending], {pending: backup(pending)}, "FullyQualifiedName~im11a_t15")
  elif id == "X7":
      text = backup(pending)
      last = "IncomeMonthDayTable.DaysInJalaliMonth(jalaliYear, jalaliMonth)"
      text = text.replace(
          "            byDay[jalali.Day] = MoneyMath.CheckedAdd(byDay.GetValueOrDefault(jalali.Day), line.AmountToman);",
          f"            if (jalali.Day == {last}) continue; /* X7 */\n"
          "            byDay[jalali.Day] = MoneyMath.CheckedAdd(byDay.GetValueOrDefault(jalali.Day), line.AmountToman);",
      )
      pending.write_text(text, encoding="utf-8")
      m = Mutant(id, "last-day pending lost", [pending], {pending: backup(pending)}, "FullyQualifiedName~im11a_t15")
  elif id == "X11":
      text = backup(table)
      text = text.replace("walletTopUpToman = ReadLong(src, \"walletTopUpToman\"),", "walletTopUpToman = 0L, /* X11 */")
      table.write_text(text, encoding="utf-8")
      m = Mutant(id, "row wallet = 0", [table], {table: backup(table)}, "FullyQualifiedName~im11a_t17")
  elif id == "X13":
      text = backup(table)
      text = text.replace('giftIssuedToman = ReadLong(src, "giftIssuedToman"),', "giftIssuedToman = 0L, /* X13 */")
      table.write_text(text, encoding="utf-8")
      m = Mutant(id, "row gift = 0", [table], {table: backup(table)}, "FullyQualifiedName~im11a_t17")
  elif id == "X15":
      text = backup(table)
      text = text.replace(
          'total["pendingCardToCardToman"] = pending.TotalToman;',
          'total["pendingCardToCardToman"] = pending.TotalToman + 1; /* X15 */',
      )
      table.write_text(text, encoding="utf-8")
      m = Mutant(id, "total pending != sum of rows", [table], {table: backup(table)}, "FullyQualifiedName~im11a_t2_total")
  elif id == "X16":
      text = backup(app)
      text = text.replace(
          "    r.pendingCardToCardToman ?? 0,\n  ];",
          "    0, /* X16 drop pending cell */\n  ];",
      )
      app.write_text(text, encoding="utf-8")
      m = Mutant(id, "pending cell dropped in UI", [app], {app: backup(app)}, "FullyQualifiedName~im11a_t9", ui=True)
  elif id == "X17":
      text = backup(app)
      text = text.replace("td.textContent = im11aLatNum(amount);", "td.innerHTML = im11aLatNum(amount); /* X17 */")
      app.write_text(text, encoding="utf-8")
      m = Mutant(id, "innerHTML in amount cells", [app], {app: backup(app)}, "FullyQualifiedName~im11a_t9", ui=True)
  elif id == "X18":
      text = backup(app)
      old = "  for (const amount of im11aIncomeRowAmountCells(total)) {\n    const td = document.createElement(\"td\");\n    td.textContent = im11aLatNum(amount);\n    totalRow.appendChild(td);\n  }"
      new = (
          "  const lastRow = (safeBody.rows || [])[safeBody.rows.length - 1] || {};\n"
          "  for (const amount of im11aIncomeRowAmountCells(lastRow)) {\n"
          "    const td = document.createElement(\"td\");\n"
          "    td.textContent = im11aLatNum(amount); /* X18 */\n"
          "    totalRow.appendChild(td);\n"
          "  }"
      )
      if old not in text:
          raise SystemExit("X18 anchor missing")
      app.write_text(text.replace(old, new), encoding="utf-8")
      m = Mutant(id, "UI total from last row", [app], {app: backup(app)}, "FullyQualifiedName~im11a_t9", ui=True)
  elif id == "X20":
      text = backup(app)
      text = text.replace(
          "dayCell.textContent = im11aFmtJalaliDate(row.jalaliYear, row.jalaliMonth, row.jalaliDay);",
          "dayCell.innerHTML = im11aFmtJalaliDate(row.jalaliYear, row.jalaliMonth, row.jalaliDay); /* X20 */",
      )
      app.write_text(text, encoding="utf-8")
      m = Mutant(id, "innerHTML in day cell", [app], {app: backup(app)}, "FullyQualifiedName~im11a_t9", ui=True)
  else:
      raise SystemExit(f"unknown mutant {id}")
  return m


def main() -> int:
    ids = sys.argv[1:] or [
        "m13", "m14", "m15", "m16",
        "X3", "X4", "X5", "X6", "X7", "X11", "X13", "X15", "X16", "X17", "X18", "X20",
    ]
    LOG.parent.mkdir(parents=True, exist_ok=True)
    if len(sys.argv) <= 1:
        LOG.write_text("# income-11a r5/r5b mutant probes (r5b full run)\n", encoding="utf-8")
    with LOG.open("a", encoding="utf-8") as log:
        for mid in ids:
            originals = {}
            for p in {
                ROOT / "src/GameClub.Server/Operator/IncomeMonthDayPending.cs",
                ROOT / "src/GameClub.Server/Operator/IncomeMonthDayTable.cs",
                ROOT / "src/GameClub.Server/wwwroot/operator/app.js",
            }:
                if p.exists():
                    originals[p] = backup(p)
            mutant = apply(mid)
            log.write(f"######## {mid} RED ({mutant.title}) ########\n")
            log.flush()
            ec, out, failed = run_filter(mutant.filter, mutant.ui)
            tail = "\n".join(out.splitlines()[-20:])
            log.write(tail + "\n")
            if failed:
                log.write(f"{mid} RED ec={ec} failed={failed}\n")
            else:
                log.write(f"{mid} RED ec={ec} failed=(none — compile/setup or equivalent?)\n")
            log.flush()
            for p, txt in originals.items():
                restore(p, txt)
            # ensure no leftover mutations if apply touched files outside mutant.paths
            for p in set(originals) - set(mutant.paths):
                restore(p, originals[p])
            log.write(f"######## {mid} GREEN ########\n")
            ec_g, out_g, _ = run_filter(mutant.filter, mutant.ui)
            log.write(f"{mid} GREEN ec={ec_g}\n")
            log.write(f"{mid} GREEN: {'PASS' if ec_g == 0 else 'FAIL'}\n\n")
            log.flush()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())