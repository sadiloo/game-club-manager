using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace GameClub.Shell.Windows.IntegrationTests.Shell;

/// <summary>
/// Pure DOM/API/seed parity helpers for WebView2 reports verification (ADJ-6).
/// No WPF/WebView2 dependency — runnable on Linux for the G2 RED demo harness.
/// </summary>
internal static class ShellWebView2ReportsOracle
{
    internal static readonly string[] IncomeSummaryHeaders =
    {
        "بازی",
        "بوفه",
        "خدمات",
        "گرد کردن",
        "خدمت ویژه",
        "هدیه داده‌شده",
        "شارژ کیف",
        "دریافتی",
        "نقد",
        "کارتخوان",
        "کارت‌به‌کارت",
    };

    internal static readonly string[] MonthDayHeaders =
    {
        "روز",
        "بازی",
        "بوفه",
        "خدمات",
        "گرد کردن",
        "خدمت ویژه",
        "هدیه داده‌شده",
        "شارژ کیف",
        "دریافتی",
        "نقد",
        "کارتخوان",
        "کارت‌به‌کارت",
        "کارت‌به‌کارت در انتظار",
    };

    internal sealed record SeededIncomeAmounts(
        long PlayToman,
        long BuffetToman,
        long ServicesToman,
        long RoundingToman,
        long SurchargeToman,
        long GiftIssuedToman,
        long WalletTopUpToman,
        long ReceivedCashToman,
        long ReceivedCardReaderToman,
        long ReceivedCardToCardToman,
        long PendingCardToCardToman)
    {
        public long ReceivedMoneyToman =>
            CheckedAdd(ReceivedCashToman, CheckedAdd(ReceivedCardReaderToman, ReceivedCardToCardToman));

        public IReadOnlyList<long> SummaryCells() => new[]
        {
            PlayToman,
            BuffetToman,
            ServicesToman,
            RoundingToman,
            SurchargeToman,
            GiftIssuedToman,
            WalletTopUpToman,
            ReceivedMoneyToman,
            ReceivedCashToman,
            ReceivedCardReaderToman,
            ReceivedCardToCardToman,
        };

        public IReadOnlyList<long> MonthDayAmountCells() => new[]
        {
            PlayToman,
            BuffetToman,
            ServicesToman,
            RoundingToman,
            SurchargeToman,
            GiftIssuedToman,
            WalletTopUpToman,
            ReceivedMoneyToman,
            ReceivedCashToman,
            ReceivedCardReaderToman,
            ReceivedCardToCardToman,
            PendingCardToCardToman,
        };
    }

    internal static long ParseFormattedToman(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text == "—" || text == "-" || text == "–")
        {
            return 0;
        }

        var raw = text!;
        var cleaned = raw
            .Replace(",", "")
            .Replace("٬", "")
            .Replace(" ", "")
            .Trim();
        if (!long.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            throw new InvalidOperationException($"Cannot parse toman cell '{raw}'.");
        }

        return value;
    }

    internal static void EnsureExactParity(long seeded, long api, long dom, string label)
    {
        if (seeded != api)
        {
            throw new InvalidOperationException(
                $"ORACLE_SEED_API_MISMATCH {label}: seeded={seeded} api={api}");
        }

        if (seeded != dom)
        {
            throw new InvalidOperationException(
                $"ORACLE_SEED_DOM_MISMATCH {label}: seeded={seeded} dom={dom}");
        }
    }

    internal static SeededIncomeAmounts ReadIncomeAmountsFromApi(JsonElement income)
    {
        return new SeededIncomeAmounts(
            PlayToman: income.GetProperty("playToman").GetInt64(),
            BuffetToman: income.GetProperty("buffetToman").GetInt64(),
            ServicesToman: income.GetProperty("servicesToman").GetInt64(),
            RoundingToman: income.GetProperty("roundingToman").GetInt64(),
            SurchargeToman: income.GetProperty("surchargeToman").GetInt64(),
            GiftIssuedToman: income.GetProperty("giftIssuedToman").GetInt64(),
            WalletTopUpToman: income.GetProperty("walletTopUpToman").GetInt64(),
            ReceivedCashToman: income.GetProperty("receivedCashToman").GetInt64(),
            ReceivedCardReaderToman: income.GetProperty("receivedCardReaderToman").GetInt64(),
            ReceivedCardToCardToman: income.GetProperty("receivedCardToCardToman").GetInt64(),
            PendingCardToCardToman: income.TryGetProperty("pendingCardToCardToman", out var pending)
                ? pending.GetInt64()
                : 0);
    }

    internal static void AssertSummaryParity(
        SeededIncomeAmounts seeded,
        JsonElement apiIncome,
        IReadOnlyList<string> headers,
        IReadOnlyList<string> cells)
    {
        if (headers.Count != IncomeSummaryHeaders.Length)
        {
            throw new InvalidOperationException(
                $"ORACLE_HEADER_COUNT expected={IncomeSummaryHeaders.Length} actual={headers.Count}");
        }

        for (var i = 0; i < IncomeSummaryHeaders.Length; i++)
        {
            if (!string.Equals(headers[i], IncomeSummaryHeaders[i], StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"ORACLE_HEADER_MISMATCH i={i} expected={IncomeSummaryHeaders[i]} actual={headers[i]}");
            }
        }

        if (cells.Count != IncomeSummaryHeaders.Length)
        {
            throw new InvalidOperationException(
                $"ORACLE_CELL_COUNT expected={IncomeSummaryHeaders.Length} actual={cells.Count}");
        }

        var api = ReadIncomeAmountsFromApi(apiIncome);
        var expected = seeded.SummaryCells();
        var apiCells = api.SummaryCells();
        for (var i = 0; i < expected.Count; i++)
        {
            var dom = ParseFormattedToman(cells[i]);
            EnsureExactParity(expected[i], apiCells[i], dom, IncomeSummaryHeaders[i]);
        }
    }

    internal static void AssertMonthDayRowParity(
        SeededIncomeAmounts seeded,
        JsonElement apiRowOrTotal,
        IReadOnlyList<string> headers,
        IReadOnlyList<string> cells,
        string dayLabel)
    {
        if (headers.Count != MonthDayHeaders.Length)
        {
            throw new InvalidOperationException(
                $"ORACLE_MONTH_HEADER_COUNT expected={MonthDayHeaders.Length} actual={headers.Count}");
        }

        for (var i = 0; i < MonthDayHeaders.Length; i++)
        {
            if (!string.Equals(headers[i], MonthDayHeaders[i], StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"ORACLE_MONTH_HEADER_MISMATCH i={i} expected={MonthDayHeaders[i]} actual={headers[i]}");
            }
        }

        if (cells.Count != MonthDayHeaders.Length)
        {
            throw new InvalidOperationException(
                $"ORACLE_MONTH_CELL_COUNT day={dayLabel} expected={MonthDayHeaders.Length} actual={cells.Count}");
        }

        if (!string.Equals(cells[0], dayLabel, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"ORACLE_MONTH_DAY_LABEL expected={dayLabel} actual={cells[0]}");
        }

        var api = ReadIncomeAmountsFromApi(apiRowOrTotal);
        // monthly-days rows always expose pendingCardToCardToman
        if (!apiRowOrTotal.TryGetProperty("pendingCardToCardToman", out _))
        {
            throw new InvalidOperationException("ORACLE_MONTH_API_MISSING_PENDING");
        }

        var expected = seeded.MonthDayAmountCells();
        var apiCells = api.MonthDayAmountCells();
        for (var i = 0; i < expected.Count; i++)
        {
            var dom = ParseFormattedToman(cells[i + 1]);
            EnsureExactParity(expected[i], apiCells[i], dom, MonthDayHeaders[i + 1]);
        }
    }

    internal static void AssertNoMojibake(IEnumerable<string> texts)
    {
        foreach (var text in texts)
        {
            if (text.Contains('\uFFFD') || text.Contains('�'))
            {
                throw new InvalidOperationException($"ORACLE_MOJIBAKE text={text}");
            }
        }
    }

    internal static SeededIncomeAmounts ZeroAmounts { get; } =
        new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>
    /// Assert every rendered report table has <c>dir=rtl</c> and no mojibake in headers/cells (R2-4 / AC-5).
    /// </summary>
    internal static void AssertAllTablesRtlNoMojibake(JsonElement reportsOutSnap)
    {
        if (reportsOutSnap.GetProperty("missing").GetBoolean())
        {
            throw new InvalidOperationException("ORACLE_REPORTS_OUT_MISSING");
        }

        foreach (var table in reportsOutSnap.GetProperty("tables").EnumerateArray())
        {
            if (!string.Equals(table.GetProperty("dir").GetString(), "rtl", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"ORACLE_TABLE_NOT_RTL title={table.GetProperty("title").GetString()}");
            }

            var headers = table.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "");
            var cells = table.GetProperty("rows").EnumerateArray()
                .SelectMany(r => r.EnumerateArray().Select(c => c.GetString() ?? ""));
            AssertNoMojibake(headers.Concat(cells));
        }

        if (reportsOutSnap.TryGetProperty("month", out var month)
            && month.ValueKind == JsonValueKind.Object)
        {
            if (!string.Equals(month.GetProperty("dir").GetString(), "rtl", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("ORACLE_MONTH_TABLE_NOT_RTL");
            }

            var headers = month.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "");
            var cells = month.GetProperty("rows").EnumerateArray()
                .SelectMany(r => r.EnumerateArray().Select(c => c.GetString() ?? ""));
            AssertNoMojibake(headers.Concat(cells));
        }
    }

    /// <summary>
    /// Destination-card + operator breakdown parity against seed and daily API (R2-4).
    /// </summary>
    internal static void AssertBreakdownParity(
        SeededIncomeAmounts seeded,
        string destinationCardId,
        JsonElement dailyApi,
        JsonElement reportsOutSnap)
    {
        JsonElement? destTable = null;
        JsonElement? opTable = null;
        foreach (var table in reportsOutSnap.GetProperty("tables").EnumerateArray())
        {
            var title = table.GetProperty("title").GetString() ?? "";
            if (title == "کارت مقصد")
            {
                destTable = table;
            }
            else if (title == "بر اساس اپراتور")
            {
                opTable = table;
            }
        }

        if (destTable is null)
        {
            throw new InvalidOperationException("ORACLE_DEST_TABLE_MISSING");
        }

        if (opTable is null)
        {
            throw new InvalidOperationException("ORACLE_OPERATOR_TABLE_MISSING");
        }

        long? destDom = null;
        foreach (var row in destTable.Value.GetProperty("rows").EnumerateArray())
        {
            var id = row[0].GetString() ?? "";
            if (string.Equals(id, destinationCardId, StringComparison.Ordinal))
            {
                destDom = ParseFormattedToman(row[1].GetString());
                break;
            }
        }

        if (destDom is null)
        {
            throw new InvalidOperationException("ORACLE_DEST_ROW_MISSING card=" + destinationCardId);
        }

        long? destApi = null;
        foreach (var row in dailyApi.GetProperty("destinationCards").EnumerateArray())
        {
            if (string.Equals(row.GetProperty("destinationCardId").GetString(), destinationCardId, StringComparison.Ordinal))
            {
                destApi = row.GetProperty("totalToman").GetInt64();
                break;
            }
        }

        if (destApi is null)
        {
            throw new InvalidOperationException("ORACLE_DEST_API_MISSING card=" + destinationCardId);
        }

        EnsureExactParity(seeded.ReceivedCardToCardToman, destApi.Value, destDom.Value, "destinationCards");

        long opDomSum = 0;
        foreach (var row in opTable.Value.GetProperty("rows").EnumerateArray())
        {
            var label = row[0].GetString() ?? "";
            if (label == "—")
            {
                continue;
            }

            opDomSum = CheckedAdd(opDomSum, ParseFormattedToman(row[1].GetString()));
        }

        long opApiSum = 0;
        foreach (var row in dailyApi.GetProperty("byOperator").EnumerateArray())
        {
            opApiSum = CheckedAdd(opApiSum, row.GetProperty("receivedMoneyToman").GetInt64());
        }

        EnsureExactParity(seeded.ReceivedMoneyToman, opApiSum, opDomSum, "byOperator.total");
    }

    internal static void AssertProbeHealthy(JsonElement probe)
    {
        if (!probe.TryGetProperty("exists", out var exists) || !exists.GetBoolean())
        {
            throw new InvalidOperationException("ORACLE_PROBE_MISSING window.__gcmWv2Probe");
        }

        foreach (var key in new[] { "onerror", "rejection", "consoleError", "dialog" })
        {
            var n = probe.GetProperty(key).GetInt32();
            if (n != 0)
            {
                throw new InvalidOperationException($"ORACLE_PROBE_COUNTER {key}={n}");
            }
        }

        foreach (var key in new[] { "alertWrapped", "promptWrapped", "confirmWrapped" })
        {
            if (!probe.TryGetProperty(key, out var wrapped) || !wrapped.GetBoolean())
            {
                throw new InvalidOperationException($"ORACLE_PROBE_NOT_WRAPPED {key}");
            }
        }
    }

    internal static string BuildDocumentCreatedProbeScript()
    {
        return """
(() => {
  const g = { onerror: 0, rejection: 0, consoleError: 0, dialog: 0, __gcmWrapped: true };
  window.__gcmWv2Probe = g;
  window.addEventListener('error', () => { g.onerror++; });
  window.addEventListener('unhandledrejection', () => { g.rejection++; });
  const ce = console.error.bind(console);
  console.error = (...a) => { g.consoleError++; return ce(...a); };
  const wrap = (name) => {
    const orig = window[name].bind(window);
    window[name] = (...a) => { g.dialog++; return name === 'confirm' ? true : null; };
    window[name].__gcmWrapped = true;
  };
  wrap('alert');
  wrap('prompt');
  wrap('confirm');
})();
""";
    }

    internal static string BuildProbeSnapshotScript()
    {
        return """
(() => {
  const p = window.__gcmWv2Probe;
  const wrapped = (fn) => !!(fn && fn.__gcmWrapped);
  return JSON.stringify({
    exists: !!p,
    onerror: p ? p.onerror : -1,
    rejection: p ? p.rejection : -1,
    consoleError: p ? p.consoleError : -1,
    dialog: p ? p.dialog : -1,
    alertWrapped: wrapped(window.alert),
    promptWrapped: wrapped(window.prompt),
    confirmWrapped: wrapped(window.confirm),
    lang: document.documentElement.lang || '',
    dir: document.documentElement.dir || '',
    errorText: (document.getElementById('error') || {}).textContent || ''
  });
})()
""";
    }

    private static long CheckedAdd(long a, long b)
    {
        try
        {
            return checked(a + b);
        }
        catch (OverflowException ex)
        {
            throw new InvalidOperationException("ORACLE_TOMAN_OVERFLOW", ex);
        }
    }
}
