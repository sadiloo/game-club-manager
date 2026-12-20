#if NET48
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using GameClub.Shell;
using GameClub.Shell.Windows.IntegrationTests.Shell;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellWebView2ReportsVerificationTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellWebView2ReportsVerificationTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    [Fact]
    public void webview2_reports_ac1_manager_panel_visible_operator_hidden_and_http_403()
    {
        ShellWebView2ReportsDomHelper.EnsureWebView2RuntimePresent();
        ShellReportsSeedHttp.EnsureServerReachable();

        _fixture.RunAsync(async () =>
        {
            MainWindow? window = null;
            try
            {
                window = await CreateWindowWithProbeAsync().ConfigureAwait(true);
                var core = await ReadyCoreAsync(window).ConfigureAwait(true);

                await ShellWebView2ReportsDomHelper.LoginAsync(core, "manager", "1234", TimeSpan.FromSeconds(30))
                    .ConfigureAwait(true);
                using (var mgrPanel = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsDomHelper.BuildReportsPanelStateScript())
                           .ConfigureAwait(true))
                {
                    AssertManagerReportsPanelVisible(mgrPanel.RootElement);
                }

                // Re-login as operator in a fresh document navigation would be heavy; use HTTP cookie for
                // API 403 ground truth and a second window pass for DOM hidden panel.
            }
            finally
            {
                window?.Close();
            }
        }, TimeSpan.FromMinutes(2));

        _fixture.RunAsync(async () =>
        {
            MainWindow? window = null;
            try
            {
                window = await CreateWindowWithProbeAsync().ConfigureAwait(true);
                var core = await ReadyCoreAsync(window).ConfigureAwait(true);

                await ShellWebView2ReportsDomHelper.LoginAsync(core, "operator", "1111", TimeSpan.FromSeconds(30))
                    .ConfigureAwait(true);
                using (var opPanel = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsDomHelper.BuildReportsPanelStateScript())
                           .ConfigureAwait(true))
                {
                    AssertOperatorReportsPanelHidden(opPanel.RootElement);
                }

                // AC-1 HTTP 403 from Operator WebView2 session (page fetch with cookies).
                var dailyPath = "/api/operator/reports/income/daily?year=2038&month=6&day=15";
                var monthlyPath = "/api/operator/reports/income/monthly-days?year=1410&month=1";
                using (var dailyStatus = await EvalFetchStatusAsync(core, dailyPath).ConfigureAwait(true))
                {
                    Assert.Equal(403, dailyStatus.RootElement.GetProperty("status").GetInt32());
                }

                using (var monthlyStatus = await EvalFetchStatusAsync(core, monthlyPath).ConfigureAwait(true))
                {
                    Assert.Equal(403, monthlyStatus.RootElement.GetProperty("status").GetInt32());
                }
            }
            finally
            {
                window?.Close();
            }
        }, TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void webview2_reports_ac4_then_close_then_ac2_ac3_ac5_flow()
    {
        ShellWebView2ReportsDomHelper.EnsureWebView2RuntimePresent();
        ShellReportsSeedHttp.EnsureServerReachable();

        // ADJ-1(a): seed bills + gift while period open (HTTP).
        var seedTask = ShellReportsSeedHttp.SeedReportsFixtureAsync();
        seedTask.GetAwaiter().GetResult();
        var seed = seedTask.Result;
        var seeded = ShellReportsSeedHttp.ExpectedSeededIncome;

        _fixture.RunAsync(async () =>
        {
            MainWindow? window = null;
            try
            {
                window = await CreateWindowWithProbeAsync().ConfigureAwait(true);
                var core = await ReadyCoreAsync(window).ConfigureAwait(true);

                // Manager session for reports + close preview UI.
                await ShellWebView2ReportsDomHelper.LoginAsync(core, "manager", "1234", TimeSpan.FromSeconds(30))
                    .ConfigureAwait(true);

                using (var probeAfterLogin = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsOracle.BuildProbeSnapshotScript())
                           .ConfigureAwait(true))
                {
                    ShellWebView2ReportsOracle.AssertProbeHealthy(probeAfterLogin.RootElement);
                }

                // ADJ-1(b): AC-4 close preview while period still open.
                await ShellWebView2ReportsDomHelper.ClickAsync(core, "closePreviewBtn").ConfigureAwait(true);
                await ShellWebView2ReportsDomHelper.PollUntilAsync(
                        async () =>
                        {
                            using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                                    core, ShellWebView2ReportsDomHelper.BuildClosePreviewSnapshotScript())
                                .ConfigureAwait(true);
                            if (snap.RootElement.GetProperty("missing").GetBoolean())
                            {
                                return false;
                            }

                            return snap.RootElement.GetProperty("lines").GetArrayLength() >= 3;
                        },
                        TimeSpan.FromSeconds(30),
                        "close preview summary lines did not render")
                    .ConfigureAwait(true);

                var opCookie = await ShellReportsSeedHttp.LoginOperatorAsync().ConfigureAwait(true);
                using (var previewApi = await ShellReportsSeedHttp.GetClosePreviewAsync(opCookie).ConfigureAwait(true))
                {
                    await AssertClosePreviewDomMatchesApiAndSeed(core, previewApi.RootElement, seeded)
                        .ConfigureAwait(true);
                }

                // ADJ-1(c): close onto isolated working day (HTTP; ADJ-2 carry; ADJ-7 pending stays pending).
                await ShellReportsSeedHttp.CloseShiftStampingWorkingDayAsync(opCookie, seed.IsolatedWorkingDay)
                    .ConfigureAwait(true);

                var managerCookie = await ShellReportsSeedHttp.LoginManagerAsync().ConfigureAwait(true);
                using var dailyApi = await ShellReportsSeedHttp.GetDailyIncomeAsync(managerCookie, seed.IsolatedWorkingDay)
                    .ConfigureAwait(true);
                using var monthlyApi = await ShellReportsSeedHttp.GetMonthlyDaysAsync(
                        managerCookie, seed.IsolatedJalali.Year, seed.IsolatedJalali.Month)
                    .ConfigureAwait(true);

                // ADJ-1(d): AC-2 daily DOM parity (seed + API).
                await ShellWebView2ReportsDomHelper.SetJalaliInputsAndClickAsync(
                        core,
                        seed.IsolatedJalali.Year,
                        seed.IsolatedJalali.Month,
                        seed.IsolatedJalali.Day,
                        "dailyIncomeBtn")
                    .ConfigureAwait(true);
                await WaitForIncomeSummaryAsync(core, "ستون‌های درآمد").ConfigureAwait(true);
                await AssertDailyDomParityAsync(core, seeded, dailyApi.RootElement).ConfigureAwait(true);

                // AC-3 monthly + empty-month switch (ADJ-5 polling).
                await ShellWebView2ReportsDomHelper.SetJalaliInputsAndClickAsync(
                        core,
                        seed.IsolatedJalali.Year,
                        seed.IsolatedJalali.Month,
                        null,
                        "monthlyIncomeBtn")
                    .ConfigureAwait(true);
                var seededDayLabel = $"{seed.IsolatedJalali.Year}/{seed.IsolatedJalali.Month}/{seed.IsolatedJalali.Day}";
                await WaitForMonthWrapAsync(core, seededDayLabel).ConfigureAwait(true);
                await AssertMonthlyDomParityAsync(core, seeded, monthlyApi.RootElement, seededDayLabel)
                    .ConfigureAwait(true);

                // Empty month switch — poll until content reflects empty month (sequence guard).
                var emptyMarker = $"{seed.EmptyJalaliMonth.Year}/{seed.EmptyJalaliMonth.Month}/";
                await ShellWebView2ReportsDomHelper.SetJalaliInputsAndClickAsync(
                        core,
                        seed.EmptyJalaliMonth.Year,
                        seed.EmptyJalaliMonth.Month,
                        null,
                        "monthlyIncomeBtn")
                    .ConfigureAwait(true);
                await ShellWebView2ReportsDomHelper.PollUntilAsync(
                        async () =>
                        {
                            using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                                    core, ShellWebView2ReportsDomHelper.BuildReportsOutSnapshotScript())
                                .ConfigureAwait(true);
                            if (snap.RootElement.GetProperty("missing").GetBoolean())
                            {
                                return false;
                            }

                            if (snap.RootElement.GetProperty("month").ValueKind != JsonValueKind.Object)
                            {
                                return false;
                            }

                            var text = snap.RootElement.GetProperty("text").GetString() ?? "";
                            if (text.Contains(seededDayLabel, StringComparison.Ordinal))
                            {
                                return false;
                            }

                            foreach (var row in snap.RootElement.GetProperty("month").GetProperty("rows").EnumerateArray())
                            {
                                var day = row[0].GetString() ?? "";
                                if (day.StartsWith(emptyMarker, StringComparison.Ordinal))
                                {
                                    return true;
                                }
                            }

                            return false;
                        },
                        TimeSpan.FromSeconds(45),
                        "empty-month monthly table did not replace seeded month rows")
                    .ConfigureAwait(true);

                // Switch back to seeded month.
                await ShellWebView2ReportsDomHelper.SetJalaliInputsAndClickAsync(
                        core,
                        seed.IsolatedJalali.Year,
                        seed.IsolatedJalali.Month,
                        null,
                        "monthlyIncomeBtn")
                    .ConfigureAwait(true);
                await WaitForMonthWrapAsync(core, seededDayLabel).ConfigureAwait(true);
                await AssertMonthlyDomParityAsync(core, seeded, monthlyApi.RootElement, seededDayLabel)
                    .ConfigureAwait(true);

                // AC-5: fa/rtl + probe counters (ADJ-3 wrapped dialogs).
                using (var probe = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsOracle.BuildProbeSnapshotScript())
                           .ConfigureAwait(true))
                {
                    ShellWebView2ReportsOracle.AssertProbeHealthy(probe.RootElement);
                    Assert.Equal("fa", probe.RootElement.GetProperty("lang").GetString());
                    Assert.Equal("rtl", probe.RootElement.GetProperty("dir").GetString());
                    Assert.True(string.IsNullOrWhiteSpace(probe.RootElement.GetProperty("errorText").GetString()));
                }
            }
            finally
            {
                window?.Close();
            }
        }, TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void webview2_reports_oracle_parse_and_parity_helpers_accept_seed_echo()
    {
        // Pure oracle coverage (also used by Linux G2 RED demo harness).
        Assert.Equal(10_000, ShellWebView2ReportsOracle.ParseFormattedToman("10,000"));
        Assert.Equal(0, ShellWebView2ReportsOracle.ParseFormattedToman("—"));
        var seeded = ShellReportsSeedHttp.ExpectedSeededIncome;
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
        var cells = seeded.SummaryCells().Select(v => v.ToString("N0", CultureInfo.InvariantCulture)).ToList();
        ShellWebView2ReportsOracle.AssertSummaryParity(
            seeded,
            api.RootElement,
            ShellWebView2ReportsOracle.IncomeSummaryHeaders,
            cells);
    }

    private static async Task<MainWindow> CreateWindowWithProbeAsync()
    {
        var window = new MainWindow();
        var probeInstalled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        window.AfterWirePanelWebViewForTests = core =>
        {
            try
            {
                // ConfigureAwait(false): avoid STA deadlock while installing document-created probe
                // before the first NavigatePanel (ADJ-3 / AC-5).
                ShellWebView2ReportsDomHelper.InstallDocumentCreatedProbeAsync(core)
                    .ConfigureAwait(false)
                    .GetAwaiter()
                    .GetResult();
                probeInstalled.TrySetResult(true);
            }
            catch (Exception ex)
            {
                probeInstalled.TrySetException(ex);
            }
        };
        window.Show();
        await probeInstalled.Task.ConfigureAwait(true);
        return window;
    }

    private static async Task<CoreWebView2> ReadyCoreAsync(MainWindow window)
    {
        var wv = await ShellWebView2ReportsDomHelper.WaitForPanelWebViewAsync(window, TimeSpan.FromSeconds(60))
            .ConfigureAwait(true);
        var core = wv.CoreWebView2
            ?? throw new InvalidOperationException("Panel CoreWebView2 is null");
        await ShellWebView2ReportsDomHelper.WaitForOperatorDocumentAsync(core, TimeSpan.FromSeconds(60))
            .ConfigureAwait(true);
        return core;
    }

    private static void AssertManagerReportsPanelVisible(JsonElement panel)
    {
        Assert.False(panel.GetProperty("missing").GetBoolean());
        Assert.False(panel.GetProperty("hiddenClass").GetBoolean());
        Assert.Equal("گزارش‌های مدیریتی", panel.GetProperty("heading").GetString());
        var interactive = panel.GetProperty("interactive");
        foreach (var id in new[] { "dailyIncomeBtn", "monthlyIncomeBtn", "repJy", "repJm", "repJd", "reportsOut" })
        {
            Assert.True(interactive.GetProperty(id).GetBoolean(), id + " should be interactive");
        }
    }

    private static void AssertOperatorReportsPanelHidden(JsonElement panel)
    {
        Assert.False(panel.GetProperty("missing").GetBoolean());
        Assert.True(
            panel.GetProperty("hiddenClass").GetBoolean()
            || string.Equals(panel.GetProperty("display").GetString(), "none", StringComparison.OrdinalIgnoreCase),
            "operator #reportsPanel must remain hidden");
    }

    private static async Task<JsonDocument> EvalFetchStatusAsync(CoreWebView2 core, string path)
    {
        // ExecuteScriptAsync awaits returned promises from async scripts.
        var raw = ShellWebView2ReportsDomHelper.UnquoteWebViewScriptString(
            await core.ExecuteScriptAsync(ShellWebView2ReportsDomHelper.BuildOperatorFetchStatusScript(path))
                .ConfigureAwait(true));
        return JsonDocument.Parse(raw);
    }

    private static async Task AssertClosePreviewDomMatchesApiAndSeed(
        CoreWebView2 core,
        JsonElement previewApi,
        ShellWebView2ReportsOracle.SeededIncomeAmounts seeded)
    {
        using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                core, ShellWebView2ReportsDomHelper.BuildClosePreviewSnapshotScript())
            .ConfigureAwait(true);
        var lines = snap.RootElement.GetProperty("lines").EnumerateArray().ToDictionary(
            l => l.GetProperty("id").GetString() ?? "",
            l => l.GetProperty("text").GetString() ?? "");

        Assert.True(lines.ContainsKey("closePreviewPreviewLine"));
        Assert.True(lines.ContainsKey("closePreviewPendingCaption"));
        Assert.True(lines.ContainsKey("closePreviewReceivedCaption"));

        var expected = previewApi.GetProperty("expected");
        var pendingApi = expected.GetProperty("cardToCardPending").GetInt64();
        Assert.Equal(seeded.PendingCardToCardToman, pendingApi);
        Assert.Contains(
            "در انتظار تأیید: " + pendingApi.ToString("N0", CultureInfo.InvariantCulture),
            lines["closePreviewPendingCaption"],
            StringComparison.Ordinal);

        var giftApi = previewApi.GetProperty("giftIssuedToman").GetInt64();
        Assert.Equal(seeded.GiftIssuedToman, giftApi);
        Assert.Contains("هدیه داده‌شده", lines["closePreviewReceivedCaption"], StringComparison.Ordinal);
        Assert.Contains(
            giftApi.ToString("N0", CultureInfo.InvariantCulture),
            lines["closePreviewReceivedCaption"],
            StringComparison.Ordinal);

        var confirmed = expected.GetProperty("cardToCardConfirmedExpected").GetInt64();
        Assert.Equal(seeded.ReceivedCardToCardToman, confirmed);
        Assert.Contains(
            "کارت‌به‌کارت تأییدشده " + confirmed.ToString("N0", CultureInfo.InvariantCulture),
            lines["closePreviewPreviewLine"],
            StringComparison.Ordinal);

        // Pending must stay excluded from confirmed caption amount.
        Assert.DoesNotContain(
            "کارت‌به‌کارت تأییدشده " + pendingApi.ToString("N0", CultureInfo.InvariantCulture),
            lines["closePreviewPreviewLine"],
            StringComparison.Ordinal);
    }

    private static async Task WaitForIncomeSummaryAsync(CoreWebView2 core, string title)
    {
        await ShellWebView2ReportsDomHelper.PollUntilAsync(
                async () =>
                {
                    using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                            core, ShellWebView2ReportsDomHelper.BuildReportsOutSnapshotScript())
                        .ConfigureAwait(true);
                    if (snap.RootElement.GetProperty("missing").GetBoolean())
                    {
                        return false;
                    }

                    foreach (var table in snap.RootElement.GetProperty("tables").EnumerateArray())
                    {
                        if (string.Equals(table.GetProperty("title").GetString(), title, StringComparison.Ordinal)
                            && string.Equals(table.GetProperty("dir").GetString(), "rtl", StringComparison.Ordinal))
                        {
                            return table.GetProperty("rows").GetArrayLength() > 0;
                        }
                    }

                    return false;
                },
                TimeSpan.FromSeconds(45),
                "daily income summary table did not render")
            .ConfigureAwait(true);
    }

    private static async Task WaitForMonthWrapAsync(CoreWebView2 core, string seededDayLabel)
    {
        await ShellWebView2ReportsDomHelper.PollUntilAsync(
                async () =>
                {
                    using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                            core, ShellWebView2ReportsDomHelper.BuildReportsOutSnapshotScript())
                        .ConfigureAwait(true);
                    if (snap.RootElement.GetProperty("missing").GetBoolean())
                    {
                        return false;
                    }

                    if (snap.RootElement.GetProperty("month").ValueKind != JsonValueKind.Object)
                    {
                        return false;
                    }

                    var month = snap.RootElement.GetProperty("month");
                    if (!string.Equals(month.GetProperty("heading").GetString(), "درآمد روزبه‌روز ماه", StringComparison.Ordinal))
                    {
                        return false;
                    }

                    foreach (var row in month.GetProperty("rows").EnumerateArray())
                    {
                        if (string.Equals(row[0].GetString(), seededDayLabel, StringComparison.Ordinal))
                        {
                            return true;
                        }
                    }

                    return false;
                },
                TimeSpan.FromSeconds(45),
                "monthly day table did not show seeded day row")
            .ConfigureAwait(true);
    }

    private static async Task AssertDailyDomParityAsync(
        CoreWebView2 core,
        ShellWebView2ReportsOracle.SeededIncomeAmounts seeded,
        JsonElement dailyApi)
    {
        using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                core, ShellWebView2ReportsDomHelper.BuildReportsOutSnapshotScript())
            .ConfigureAwait(true);
        JsonElement? summary = null;
        foreach (var table in snap.RootElement.GetProperty("tables").EnumerateArray())
        {
            if (string.Equals(table.GetProperty("title").GetString(), "ستون‌های درآمد", StringComparison.Ordinal))
            {
                summary = table;
                break;
            }
        }

        Assert.True(summary.HasValue, "daily summary table missing");
        var headers = summary.Value.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        var cells = summary.Value.GetProperty("rows")[0].EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertNoMojibake(headers.Concat(cells));
        ShellWebView2ReportsOracle.AssertSummaryParity(seeded, dailyApi, headers, cells);

        foreach (var requiredTitle in new[] { "بر اساس ایستگاه", "بر اساس اپراتور", "کارت مقصد" })
        {
            Assert.Contains(
                snap.RootElement.GetProperty("tables").EnumerateArray(),
                t => string.Equals(t.GetProperty("title").GetString(), requiredTitle, StringComparison.Ordinal));
        }

        Assert.Equal("rtl", summary.Value.GetProperty("dir").GetString());
    }

    private static async Task AssertMonthlyDomParityAsync(
        CoreWebView2 core,
        ShellWebView2ReportsOracle.SeededIncomeAmounts seeded,
        JsonElement monthlyApi,
        string seededDayLabel)
    {
        using var snap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                core, ShellWebView2ReportsDomHelper.BuildReportsOutSnapshotScript())
            .ConfigureAwait(true);

        // Summary table vs monthlyIncome
        JsonElement? summary = null;
        foreach (var table in snap.RootElement.GetProperty("tables").EnumerateArray())
        {
            if (string.Equals(table.GetProperty("title").GetString(), "ستون‌های درآمد", StringComparison.Ordinal))
            {
                summary = table;
                break;
            }
        }

        Assert.True(summary.HasValue, "monthly summary table missing");
        var monthlyIncome = monthlyApi.GetProperty("monthlyIncome");
        var summaryHeaders = summary.Value.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        var summaryCells = summary.Value.GetProperty("rows")[0].EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertSummaryParity(seeded, monthlyIncome, summaryHeaders, summaryCells);

        var month = snap.RootElement.GetProperty("month");
        Assert.Equal("درآمد روزبه‌روز ماه", month.GetProperty("heading").GetString());
        Assert.Equal("rtl", month.GetProperty("dir").GetString());
        var headers = month.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertNoMojibake(headers);

        JsonElement? seededApiRow = null;
        foreach (var row in monthlyApi.GetProperty("rows").EnumerateArray())
        {
            var label = $"{row.GetProperty("jalaliYear").GetInt32()}/{row.GetProperty("jalaliMonth").GetInt32()}/{row.GetProperty("jalaliDay").GetInt32()}";
            if (label == seededDayLabel)
            {
                seededApiRow = row;
                break;
            }
        }

        Assert.True(seededApiRow.HasValue, "API monthly-days missing seeded day row");

        JsonElement? seededDomRow = null;
        foreach (var row in month.GetProperty("rows").EnumerateArray())
        {
            if (string.Equals(row[0].GetString(), seededDayLabel, StringComparison.Ordinal))
            {
                seededDomRow = row;
                break;
            }
        }

        Assert.True(seededDomRow.HasValue, "DOM monthly table missing seeded day row");
        var domCells = seededDomRow.Value.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertMonthDayRowParity(
            seeded,
            seededApiRow.Value,
            headers,
            domCells,
            seededDayLabel);

        // جمع totals row
        JsonElement? totalDom = null;
        foreach (var row in month.GetProperty("rows").EnumerateArray())
        {
            if (string.Equals(row[0].GetString(), "جمع", StringComparison.Ordinal))
            {
                totalDom = row;
                break;
            }
        }

        Assert.True(totalDom.HasValue, "DOM missing جمع row");
        var totalApi = monthlyApi.GetProperty("total");
        var totalCells = totalDom.Value.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertMonthDayRowParity(
            seeded,
            totalApi,
            headers,
            totalCells,
            "جمع");
    }
}
#endif
