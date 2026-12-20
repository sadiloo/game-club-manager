using System.Globalization;
using System.Text.Json;
using GameClub.Shell.Windows.IntegrationTests.Shell;

// G2 RED demo (Linux): exercises the exact oracle assertion used by WebView2 reports tests.
// Does NOT run WebView2/WPF — documents that limitation explicitly.

static int Run(bool mutateDom)
{
    var seeded = new ShellWebView2ReportsOracle.SeededIncomeAmounts(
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

var mode = args.Length > 0 ? args[0] : "red";
if (mode == "green")
{
    return Run(mutateDom: false);
}

var red = Run(mutateDom: true);
if (red != 1)
{
    Console.WriteLine("EXPECTED_RED_BUT_GOT_GREEN");
    return 2;
}

Console.WriteLine("RED_DEMO_OK — reverting mutation and proving GREEN");
var green = Run(mutateDom: false);
if (green != 0)
{
    Console.WriteLine("EXPECTED_GREEN_AFTER_REVERT_FAILED");
    return 3;
}

Console.WriteLine("RED_THEN_GREEN_PROOF_COMPLETE");
Console.WriteLine("NOTE: WebView2/WPF was not executed on Linux; this proves the shared oracle assertion used by the WindowsShell tests.");
return 0;
