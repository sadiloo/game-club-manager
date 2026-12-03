#!/usr/bin/env python3
"""SHF-11 AC-M: apply mutant, run kill test, revert, record RED line."""
from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SERVICE = ROOT / "src/GameClub.Server/Operator/OperatorShiftCloseService.cs"
APP = ROOT / "src/GameClub.Server/wwwroot/operator/app.js"
LOG_DIR = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/shf11-mutant-logs")
LOG_DIR.mkdir(parents=True, exist_ok=True)

GOOD_SERVICE = SERVICE.read_text(encoding="utf-8")
GOOD_APP = APP.read_text(encoding="utf-8")


def restore() -> None:
    SERVICE.write_text(GOOD_SERVICE, encoding="utf-8")
    APP.write_text(GOOD_APP, encoding="utf-8")


def run_server(filter_expr: str, log: Path) -> tuple[int, str]:
    env = os.environ.copy()
    text = subprocess.run(
        [
            str(ROOT / "scripts/agent/test.sh"),
            "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj",
            "--filter",
            filter_expr,
        ],
        cwd=ROOT,
        env=env,
        capture_output=True,
        text=True,
        timeout=600,
    )
    log.write_text(text.stdout + "\n" + text.stderr, encoding="utf-8")
    return text.returncode, text.stdout + text.stderr


def run_js(log: Path) -> tuple[int, str]:
    p = subprocess.run(
        ["node", "shf11-close-preview-selftest.mjs"],
        cwd=ROOT / "tests/GameClub.Server.Tests/Scripts",
        capture_output=True,
        text=True,
        timeout=60,
    )
    log.write_text(p.stdout + "\n" + p.stderr, encoding="utf-8")
    return p.returncode, p.stdout + p.stderr


def fail_snippet(out: str) -> str:
    for pat in (
        r"Error Message:\s*\n\s*(.+)",
        r"Assert\.[^(]+\(\) Failure: (.+)",
        r"(J\d+ .+)",
        r"(mismatch.+)",
    ):
        m = re.search(pat, out, re.M | re.I)
        if m:
            return m.group(1).strip()[:200]
    if "Failed!" in out:
        return "Failed! (see log)"
    return "no failure captured"


MUTANTS: list[dict] = [
    {
        "id": "M1",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "                      && (p.ConfirmationStatus == PaymentConfirmationStatus.Confirmed\n"
                "                          || p.ConfirmationStatus == PaymentConfirmationStatus.Settled)",
                "",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_fixture_e_pending_c2c_not_in_destination_card_total"),
        "test": "shf11_fixture_e_pending_c2c_not_in_destination_card_total",
    },
    {
        "id": "M2",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "|| p.ConfirmationStatus == PaymentConfirmationStatus.Settled)",
                "|| p.ConfirmationStatus == PaymentConfirmationStatus.Settled\n"
                "                          || p.ConfirmationStatus == PaymentConfirmationStatus.Pending)",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_mixed_confirmed_pending_rejected_two_cards"),
        "test": "shf11_mixed_confirmed_pending_rejected_two_cards",
    },
    {
        "id": "M3",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "|| p.ConfirmationStatus == PaymentConfirmationStatus.Settled)",
                "|| p.ConfirmationStatus == PaymentConfirmationStatus.Settled\n"
                "                          || p.ConfirmationStatus == PaymentConfirmationStatus.Rejected)",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_rejected_c2c_is_excluded_from_total_and_pending"),
        "test": "shf11_rejected_c2c_is_excluded_from_total_and_pending",
    },
    {
        "id": "M4",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "                      && (p.ConfirmationStatus == PaymentConfirmationStatus.Confirmed\n"
                "                          || p.ConfirmationStatus == PaymentConfirmationStatus.Settled)",
                "                      && p.ConfirmationStatus == PaymentConfirmationStatus.Confirmed",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_settled_c2c_line_is_included_in_destination_card_total"),
        "test": "shf11_settled_c2c_line_is_included_in_destination_card_total",
    },
    {
        "id": "M5",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "                where p.Method == PaymentMethod.CardToCard\n"
                "                      && p.DestinationCardId != null\n"
                '                      && i.Status != "void"\n',
                "                where p.Method == PaymentMethod.CardToCard\n"
                "                      && p.DestinationCardId != null\n",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_void_invoice_c2c_is_excluded_from_cards_and_pending"),
        "test": "shf11_void_invoice_c2c_is_excluded_from_cards_and_pending",
    },
    {
        "id": "M6",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "                      && p.ConfirmationStatus == PaymentConfirmationStatus.Pending\n"
                '                      && i.Status != "void"',
                "                      && p.ConfirmationStatus == PaymentConfirmationStatus.Pending",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_void_invoice_c2c_is_excluded_from_cards_and_pending"),
        "test": "shf11_void_invoice_c2c_is_excluded_from_cards_and_pending",
    },
    {
        "id": "M7",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace("x.i.CloseRecordId == null && x.i.IssuedAtUtc", "x.i.IssuedAtUtc", 1),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_shifts_off_destination_cards_exclude_stamped_close_record"),
        "test": "shf11_shifts_off_destination_cards_exclude_stamped_close_record",
    },
    {
        "id": "M8",
        "apply": lambda: APP.write_text(
            GOOD_APP.replace(
                "${destSegment}`;",
                "معلق ${latNum(e.cardToCardPending ?? 0)} | ${destSegment}`;",
            ),
            encoding="utf-8",
        ),
        "kill": ("js", ""),
        "test": "shf11_close_preview_jsdom_selftest (J2 deny-list)",
    },
    {
        "id": "M9",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "var grouped = invoiceRows.Concat(walletRows)",
                "var grouped = invoiceRows",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total"),
        "test": "shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total",
    },
    {
        "id": "M10",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "                      && p.ConfirmationStatus == PaymentConfirmationStatus.Pending\n"
                '                      && i.Status != "void"',
                "                      && p.ConfirmationStatus == PaymentConfirmationStatus.Pending",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_void_invoice_c2c_is_excluded_from_cards_and_pending"),
        "test": "shf11_void_invoice_c2c_is_excluded_from_cards_and_pending (pendingCardToCard)",
    },
    {
        "id": "M11",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace("x.i.CloseRecordId == null && x.i.IssuedAtUtc", "x.i.IssuedAtUtc", 1),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_shifts_off_destination_cards_exclude_stamped_close_record"),
        "test": "shf11_shifts_off_destination_cards_exclude_stamped_close_record",
    },
    {
        "id": "M12",
        "apply": lambda: APP.write_text(
            GOOD_APP.replace(
                "`در انتظار تأیید: ${latNum(e.cardToCardPending ?? 0)}`",
                "`در انتظار تأیید: ${e.cardToCardPending ?? 0}`",
            ),
            encoding="utf-8",
        ),
        "kill": ("js", ""),
        "test": "shf11_close_preview_jsdom_selftest (J1)",
    },
    {
        "id": "MF1",
        "apply": lambda: APP.write_text(
            GOOD_APP.replace(
                '    { id: "closePreviewReceivedCaption", text: receivedCaption },\n',
                "",
            ),
            encoding="utf-8",
        ),
        "kill": ("js", ""),
        "test": "shf11_close_preview_jsdom_selftest (J13)",
    },
    {
        "id": "MF3",
        "apply": lambda: APP.write_text(
            GOOD_APP.replace('.join("؛ ")', '.join(" | ")'),
            encoding="utf-8",
        ),
        "kill": ("js", ""),
        "test": "shf11_close_preview_jsdom_selftest (J-multi)",
    },
    {
        "id": "MF7",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "        grouped.Sort((a, b) => StringComparer.Ordinal.Compare(a.destinationCardId, b.destinationCardId));\n",
                "",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_destination_cards_sorted_by_card_id_ordinal"),
        "test": "shf11_destination_cards_sorted_by_card_id_ordinal",
    },
    {
        "id": "MX2c",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                """        IQueryable<WalletLedgerEntryEntity> walletQ = ShiftIncomeMath.WhereWalletMoneyExpected(db.WalletLedger.AsNoTracking())
            .Where(w => w.Method == PaymentMethod.CardToCard && w.DestinationCardId != null);
        if (shiftId is Guid sid)
        {
            walletQ = walletQ.Where(w => w.ShiftId == sid);
        }
        else
        {
            walletQ = walletQ.Where(w => w.AtUtc >= periodStart && w.ShiftId == null && w.WorkingDayYear == null);
        }

        var walletRows = await walletQ
            .Select(w => new { CardId = w.DestinationCardId!, Amount = w.RealDeltaToman })""",
                """        IQueryable<WalletLedgerEntryEntity> walletQ = ShiftIncomeMath.WhereWalletMoneyExpected(db.WalletLedger.AsNoTracking())
            .Where(w => w.Method == PaymentMethod.CardToCard && w.DestinationCardId != null);

        var walletRows = await walletQ
            .Select(w => new { CardId = w.DestinationCardId!, Amount = w.RealDeltaToman })""",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_x2c_wallet_c2c_from_prior_shift_not_in_destination_cards"),
        "test": "shf11_x2c_wallet_c2c_from_prior_shift_not_in_destination_cards",
    },
    {
        "id": "MX3",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                "ShiftIncomeMath.WhereWalletMoneyExpected(db.WalletLedger.AsNoTracking())",
                "ShiftIncomeMath.WhereWalletMoneyTopUpOrCorrection(db.WalletLedger.AsNoTracking())",
                1,
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_x3_post_close_wallet_ledger_c2c_excluded_from_destination_cards"),
        "test": "shf11_x3_post_close_wallet_ledger_c2c_excluded_from_destination_cards",
    },
    {
        "id": "MX5",
        "apply": lambda: SERVICE.write_text(
            GOOD_SERVICE.replace(
                """        if (shiftId is Guid s)
        {
            invoiceQ = invoiceQ.Where(x => x.i.ShiftId == s);
        }
        else
        {
            invoiceQ = invoiceQ.Where(x => x.i.CloseRecordId == null && x.i.IssuedAtUtc >= periodStart);
        }

        var invoiceRows = await invoiceQ
            .Select(x => new { CardId = x.p.DestinationCardId!, Amount = x.p.AmountToman })""",
                """        var invoiceRows = await invoiceQ
            .Select(x => new { CardId = x.p.DestinationCardId!, Amount = x.p.AmountToman })""",
            ),
            encoding="utf-8",
        ),
        "kill": ("server", "FullyQualifiedName~shf11_x5_invoice_c2c_from_prior_shift_not_in_destination_cards"),
        "test": "shf11_x5_invoice_c2c_from_prior_shift_not_in_destination_cards",
    },
]


def main() -> None:
    rows = []
    for m in MUTANTS:
        restore()
        m["apply"]()
        log = LOG_DIR / f"{m['id']}.log"
        kind, filt = m["kill"]
        if kind == "server":
            code, out = run_server(filt, log)
        else:
            code, out = run_js(log)
        snippet = fail_snippet(out)
        restore()
        green_log = LOG_DIR / f"{m['id']}-green.log"
        if kind == "server":
            gcode, gout = run_server(filt, green_log)
        else:
            gcode, gout = run_js(green_log)
        red_ok = code != 0
        green_ok = gcode == 0
        line_no = 0
        for i, line in enumerate(log.read_text(encoding="utf-8").splitlines(), 1):
            if "Failure" in line or "mismatch" in line or "Failed!" in line:
                line_no = i
                break
        rows.append(
            {
                **m,
                "red_ok": red_ok,
                "green_ok": green_ok,
                "snippet": snippet,
                "log": log.name,
                "line": line_no,
            }
        )
        print(f"{m['id']} red={red_ok} green={green_ok} {snippet[:60]}")

    out_md = LOG_DIR / "mutant-summary.tsv"
    with out_md.open("w", encoding="utf-8") as f:
        f.write("id\ttest\tred\tgreen\tsnippet\tlog\tline\n")
        for r in rows:
            f.write(
                f"{r['id']}\t{r['test']}\t{r['red_ok']}\t{r['green_ok']}\t{r['snippet']}\t{r['log']}\t{r['line']}\n"
            )
    if not all(r["red_ok"] and r["green_ok"] for r in rows):
        sys.exit(1)


if __name__ == "__main__":
    main()