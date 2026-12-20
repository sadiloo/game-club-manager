using System.Globalization;
using System.Text.Json;
using GameClub.Shell.Windows.IntegrationTests.Shell;

// G2 RED demo (Linux): exercises the exact oracle assertions used by WebView2 reports tests.
// Does NOT run WebView2/WPF — documents that limitation explicitly.

static ShellWebView2ReportsOracle.SeededIncomeAmounts Seed() =>
    new(
        PlayToman: 0,
        BuffetToman: 10_000,
        ServicesToman: 90_000,
        RoundingToman: 0,
        SurchargeToman: 0,
        GiftIssuedToman: 5_000,
        WalletTopUpToman: 15_000,
        ReceivedCashToman: 55_000,
        ReceivedCardReaderToman: 30_000,
        ReceivedCardToCardToman: 20_000,
        PendingCardToCardToman: 10_000);

static int RunSummary(bool mutateDom)
{
    var seeded = Seed();
    var apiJson = JsonSerializer.Serialize(new
    {
        playToman = seeded.PlayToman,
        buffetToman = seeded.BuffetToman,
        servicesToman = seeded.ServicesToman,
        roundingToman = seeded.RoundingToman,
        surchargeToman = seeded.SurchargeToman,
        giftIssuedToman = seeded.GiftIssuedToman,
        walletTopUpToman = seeded.WalletTopUpToman,
        receivedCashToman = seeded.ReceivedCashToman,
        receivedCardReaderToman = seeded.ReceivedCardReaderToman,
        receivedCardToCardToman = seeded.ReceivedCardToCardToman,
        receivedMoneyToman = seeded.ReceivedMoneyToman,
        pendingCardToCardToman = seeded.PendingCardToCardToman,
    });
    using var api = JsonDocument.Parse(apiJson);

    var cells = seeded.SummaryCells()
        .Select(v => v.ToString("N0", CultureInfo.InvariantCulture))
        .ToList();

    if (mutateDom)
    {
        // Perturb the نقد (cash) DOM cell — the exact failure mode AC-2 must catch.
        var cashIndex = Array.IndexOf(ShellWebView2ReportsOracle.IncomeSummaryHeaders, "نقد");
        cells[cashIndex] = (seeded.ReceivedCashToman - 1).ToString("N0", CultureInfo.InvariantCulture);
        Console.WriteLine($"RED_MUTATION label=نقد seeded={seeded.ReceivedCashToman} dom={cells[cashIndex]}");
    }

    try
    {
        ShellWebView2ReportsOracle.AssertSummaryParity(
            seeded,
            api.RootElement,
            ShellWebView2ReportsOracle.IncomeSummaryHeaders,
            cells);
        Console.WriteLine("ORACLE_RESULT=GREEN");
        return 0;
    }
    catch (Exception ex)
    {
        Console.WriteLine("ORACLE_RESULT=RED");
        Console.WriteLine(ex.GetType().FullName);
        Console.WriteLine(ex.Message);
        return 1;
    }
}

static int RunBreakdown(bool mutateDom)
{
    var seeded = Seed();
    const string cardId = "wv2-card-demo";
    var cardTotal = mutateDom ? seeded.ReceivedCardToCardToman - 1 : seeded.ReceivedCardToCardToman;
    if (mutateDom)
    {
        Console.WriteLine(
            $"RED_MUTATION label=destinationCards seeded={seeded.ReceivedCardToCardToman} dom={cardTotal}");
    }

    var dailyApiJson = JsonSerializer.Serialize(new
    {
        destinationCards = new[] { new { destinationCardId = cardId, totalToman = seeded.ReceivedCardToCardToman } },
        byOperator = new[] { new { operatorUsername = "operator", receivedMoneyToman = seeded.ReceivedMoneyToman } },
    });
    var snapJson = JsonSerializer.Serialize(new
    {
        missing = false,
        tables = new object[]
        {
            new
            {
                title = "کارت مقصد",
                dir = "rtl",
                headers = new[] { "کارت", "مبلغ" },
                rows = new[] { new[] { cardId, cardTotal.ToString("N0", CultureInfo.InvariantCulture) } },
            },
            new
            {
                title = "بر اساس اپراتور",
                dir = "rtl",
                headers = new[] { "اپراتور", "دریافتی" },
                rows = new[]
                {
                    new[]
                    {
                        "operator",
                        seeded.ReceivedMoneyToman.ToString("N0", CultureInfo.InvariantCulture),
                    },
                },
            },
        },
        month = (object?)null,
    });

    using var dailyApi = JsonDocument.Parse(dailyApiJson);
    using var snap = JsonDocument.Parse(snapJson);
    try
    {
        ShellWebView2ReportsOracle.AssertBreakdownParity(
            seeded,
            cardId,
            dailyApi.RootElement,
            snap.RootElement);
        Console.WriteLine("BREAKDOWN_ORACLE_RESULT=GREEN");
        return 0;
    }
    catch (Exception ex)
    {
        Console.WriteLine("BREAKDOWN_ORACLE_RESULT=RED");
        Console.WriteLine(ex.GetType().FullName);
        Console.WriteLine(ex.Message);
        return 1;
    }
}

static int RunRtl(bool mutateDir)
{
    var dir = mutateDir ? "ltr" : "rtl";
    if (mutateDir)
    {
        Console.WriteLine("RED_MUTATION label=table.dir expected=rtl dom=ltr");
    }

    var snapJson = JsonSerializer.Serialize(new
    {
        missing = false,
        tables = new[]
        {
            new
            {
                title = "ستون‌های درآمد",
                dir,
                headers = new[] { "نقد" },
                rows = new[] { new[] { "0" } },
            },
        },
        month = (object?)null,
    });
    using var snap = JsonDocument.Parse(snapJson);
    try
    {
        ShellWebView2ReportsOracle.AssertAllTablesRtlNoMojibake(snap.RootElement);
        Console.WriteLine("RTL_ORACLE_RESULT=GREEN");
        return 0;
    }
    catch (Exception ex)
    {
        Console.WriteLine("RTL_ORACLE_RESULT=RED");
        Console.WriteLine(ex.GetType().FullName);
        Console.WriteLine(ex.Message);
        return 1;
    }
}

static int RunZeroAmounts()
{
    var zero = ShellWebView2ReportsOracle.ZeroAmounts;
    var apiJson = JsonSerializer.Serialize(new
    {
        playToman = 0,
        buffetToman = 0,
        servicesToman = 0,
        roundingToman = 0,
        surchargeToman = 0,
        giftIssuedToman = 0,
        walletTopUpToman = 0,
        receivedCashToman = 0,
        receivedCardReaderToman = 0,
        receivedCardToCardToman = 0,
        receivedMoneyToman = 0,
        pendingCardToCardToman = 0,
    });
    using var api = JsonDocument.Parse(apiJson);
    var cells = zero.SummaryCells().Select(v => v.ToString("N0", CultureInfo.InvariantCulture)).ToList();
    try
    {
        ShellWebView2ReportsOracle.AssertSummaryParity(
            zero,
            api.RootElement,
            ShellWebView2ReportsOracle.IncomeSummaryHeaders,
            cells);
        Console.WriteLine("ZERO_AMOUNTS_ORACLE_RESULT=GREEN");
        return 0;
    }
    catch (Exception ex)
    {
        Console.WriteLine("ZERO_AMOUNTS_ORACLE_RESULT=RED");
        Console.WriteLine(ex.Message);
        return 1;
    }
}

static int ProveRedThenGreen(Func<bool, int> run, string label)
{
    var red = run(true);
    if (red != 1)
    {
        Console.WriteLine($"EXPECTED_RED_BUT_GOT_GREEN label={label}");
        return 2;
    }

    Console.WriteLine($"RED_DEMO_OK label={label} — reverting mutation and proving GREEN");
    var green = run(false);
    if (green != 0)
    {
        Console.WriteLine($"EXPECTED_GREEN_AFTER_REVERT_FAILED label={label}");
        return 3;
    }

    return 0;
}

var mode = args.Length > 0 ? args[0] : "red";
if (mode == "green")
{
    return RunSummary(mutateDom: false);
}

var summary = ProveRedThenGreen(RunSummary, "summary");
if (summary != 0)
{
    return summary;
}

var breakdown = ProveRedThenGreen(RunBreakdown, "breakdown");
if (breakdown != 0)
{
    return breakdown;
}

var rtl = ProveRedThenGreen(RunRtl, "rtl");
if (rtl != 0)
{
    return rtl;
}

var zeros = RunZeroAmounts();
if (zeros != 0)
{
    return zeros;
}

Console.WriteLine("RED_THEN_GREEN_PROOF_COMPLETE");
Console.WriteLine("NOTE: WebView2/WPF was not executed on Linux; this proves the shared oracle assertion used by the WindowsShell tests.");
return 0;
