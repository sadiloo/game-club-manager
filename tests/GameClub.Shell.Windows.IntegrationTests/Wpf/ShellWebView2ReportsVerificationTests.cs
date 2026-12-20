#if NET48
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.ServiceProcess;
using System.Text.Json;
using System.Threading.Tasks;
using GameClub.Shell;
using GameClub.Shell.Shell;
using GameClub.Shell.Windows.IntegrationTests.Seams;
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
                var ready = await CreateReadyWindowWithProbeAsync().ConfigureAwait(true);
                window = ready.Window;
                var core = ready.Core;

                await ShellWebView2ReportsDomHelper.LoginAsync(core, "manager", "1234", TimeSpan.FromSeconds(30))
                    .ConfigureAwait(true);
                using (var mgrPanel = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsDomHelper.BuildReportsPanelStateScript())
                           .ConfigureAwait(true))
                {
                    AssertManagerReportsPanelVisible(mgrPanel.RootElement);
                }
            }
            finally
            {
                window?.Close();
                RestoreLiveServerSeams();
            }
        }, TimeSpan.FromMinutes(2));

        // Manager window closed above; open a fresh Operator session for AC-1 hide + 403 checks.
        _fixture.RunAsync(async () =>
        {
            MainWindow? window = null;
            try
            {
                var ready = await CreateReadyWindowWithProbeAsync().ConfigureAwait(true);
                window = ready.Window;
                var core = ready.Core;

                await ShellWebView2ReportsDomHelper.LoginAsync(core, "operator", "1111", TimeSpan.FromSeconds(30))
                    .ConfigureAwait(true);
                using (var opPanel = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsDomHelper.BuildReportsPanelStateScript())
                           .ConfigureAwait(true))
                {
                    AssertOperatorReportsPanelHidden(opPanel.RootElement);
                }

                // AC-1 HTTP 403 from Operator WebView2 session (R2-2 window-poll fetch).
                var dailyPath = "/api/operator/reports/income/daily?year=2038&month=6&day=15";
                var monthlyPath = "/api/operator/reports/income/monthly-days?year=1410&month=1";
                using (var dailyStatus = await ShellWebView2ReportsDomHelper.FetchStatusViaWindowPollAsync(
                               core, dailyPath, TimeSpan.FromSeconds(30))
                           .ConfigureAwait(true))
                {
                    Assert.Equal(403, dailyStatus.RootElement.GetProperty("status").GetInt32());
                }

                using (var monthlyStatus = await ShellWebView2ReportsDomHelper.FetchStatusViaWindowPollAsync(
                               core, monthlyPath, TimeSpan.FromSeconds(30))
                           .ConfigureAwait(true))
                {
                    Assert.Equal(403, monthlyStatus.RootElement.GetProperty("status").GetInt32());
                }
            }
            finally
            {
                window?.Close();
                RestoreLiveServerSeams();
            }
        }, TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void webview2_reports_ac4_then_close_then_ac2_ac3_ac5_flow()
    {
        ShellWebView2ReportsDomHelper.EnsureWebView2RuntimePresent();
        ShellReportsSeedHttp.EnsureServerReachable();

        // ADJ-1(a) + R2-6 snapshot: seed bills + gift while period open (HTTP).
        var seedTask = ShellReportsSeedHttp.SeedReportsFixtureAsync();
        seedTask.GetAwaiter().GetResult();
        var seed = seedTask.Result;
        var seeded = ShellReportsSeedHttp.ExpectedSeededIncome;
        var prior = seed.PriorSettings;

        _fixture.RunAsync(async () =>
        {
            MainWindow? window = null;
            try
            {
                var ready = await CreateReadyWindowWithProbeAsync().ConfigureAwait(true);
                window = ready.Window;
                var core = ready.Core;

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

                // ADJ-1(c): close onto isolated working day.
                await ShellReportsSeedHttp.CloseShiftStampingWorkingDayAsync(opCookie, seed.IsolatedWorkingDay)
                    .ConfigureAwait(true);

                var managerCookie = await ShellReportsSeedHttp.LoginManagerAsync().ConfigureAwait(true);
                using var dailyApi = await ShellReportsSeedHttp.GetDailyIncomeAsync(managerCookie, seed.IsolatedWorkingDay)
                    .ConfigureAwait(true);
                using var monthlyApi = await ShellReportsSeedHttp.GetMonthlyDaysAsync(
                        managerCookie, seed.IsolatedJalali.Year, seed.IsolatedJalali.Month)
                    .ConfigureAwait(true);

                // ADJ-1(d): AC-2 daily DOM parity (seed + API) + breakdowns (R2-4).
                await ShellWebView2ReportsDomHelper.SetJalaliInputsAndClickAsync(
                        core,
                        seed.IsolatedJalali.Year,
                        seed.IsolatedJalali.Month,
                        seed.IsolatedJalali.Day,
                        "dailyIncomeBtn")
                    .ConfigureAwait(true);
                await WaitForIncomeSummaryAsync(core, "ستون‌های درآمد").ConfigureAwait(true);
                await AssertDailyDomParityAsync(core, seeded, dailyApi.RootElement, seed.DestinationCardId)
                    .ConfigureAwait(true);

                // AC-3 monthly + empty-month switch (R2-5 zero totals).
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

                using (var emptyApi = await ShellReportsSeedHttp.GetMonthlyDaysAsync(
                               managerCookie, seed.EmptyJalaliMonth.Year, seed.EmptyJalaliMonth.Month)
                           .ConfigureAwait(true))
                {
                    await AssertEmptyMonthZeroTotalsAsync(core, emptyApi.RootElement).ConfigureAwait(true);
                }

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

                // AC-5: fa/rtl + probe counters + all tables rtl/mojibake (R2-4).
                using (var probe = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsOracle.BuildProbeSnapshotScript())
                           .ConfigureAwait(true))
                {
                    ShellWebView2ReportsOracle.AssertProbeHealthy(probe.RootElement);
                    Assert.Equal("fa", probe.RootElement.GetProperty("lang").GetString());
                    Assert.Equal("rtl", probe.RootElement.GetProperty("dir").GetString());
                    Assert.True(string.IsNullOrWhiteSpace(probe.RootElement.GetProperty("errorText").GetString()));
                }

                using (var finalSnap = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                               core, ShellWebView2ReportsDomHelper.BuildReportsOutSnapshotScript())
                           .ConfigureAwait(true))
                {
                    ShellWebView2ReportsOracle.AssertAllTablesRtlNoMojibake(finalSnap.RootElement);
                }
            }
            finally
            {
                window?.Close();
                RestoreLiveServerSeams();
                // R2-6: restore shiftsEnabled + gift cap (and re-open shift if needed).
                try
                {
                    ShellReportsSeedHttp.RestoreSettingsAsync(prior).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("R2-6 restore settings failed: " + ex.Message, ex);
                }
            }
        }, TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void webview2_reports_oracle_parse_and_parity_helpers_accept_seed_echo()
    {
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

    /// <summary>
    /// R3-1: fake service=Running + panel URI → live TestHost (no HTTP stubs for /operator/ or reports).
    /// </summary>
    private static void InstallLiveServerSeams()
    {
        FakeShellSeams.Install();
        FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
        FakeShellSeams.Http.Answers = true;
        FakeShellSeams.Http.OperatorPageOk = true;
        // Probe the real TestHost operator page (do not leave FakeHttpSeam stubbing panel probes).
        ShellSeams.HttpProbe = new ProductionHttpProbeSeam();
        var origin = ShellReportsSeedHttp.ServerBaseUrl;
        ShellSeams.PanelOriginOverride = origin;
        ShellSeams.PanelNavigationUrlOverride = origin + "/operator/";
        ShellSeams.HttpProbeUrlOverride = origin + "/operator/";
    }

    /// <summary>
    /// R3-1: restore production seams so later windows-shell-sta tests are unaffected.
    /// </summary>
    private static void RestoreLiveServerSeams()
    {
        FakeShellSeams.RestoreProduction();
        FakeShellSeams.ResetHarnessStatics();
    }

    /// <summary>
    /// R2-1: never block STA with GetResult inside AfterWirePanelWebViewForTests.
    /// R3-1/R3-2: wire FakeShellSeams to live TestHost; wait for initial /operator/ before Reload;
    /// await NavigationCompleted on Reload, then wait for operator document + probe.
    /// </summary>
    private static async Task<(MainWindow Window, CoreWebView2 Core)> CreateReadyWindowWithProbeAsync()
    {
        InstallLiveServerSeams();

        var window = new MainWindow();
        Task? installTask = null;
        window.AfterWirePanelWebViewForTests = core =>
        {
            // Fire-and-capture only — do not GetResult on the STA pump (R2-1).
            installTask = ShellWebView2ReportsDomHelper.InstallDocumentCreatedProbeAsync(core);
        };
        window.Show();

        var wv = await ShellWebView2ReportsDomHelper.WaitForPanelWebViewAsync(window, TimeSpan.FromSeconds(60))
            .ConfigureAwait(true);
        var core = wv.CoreWebView2
            ?? throw new InvalidOperationException("Panel CoreWebView2 is null");

        if (installTask is null)
        {
            throw new InvalidOperationException("document-created probe install was not started");
        }

        await installTask.ConfigureAwait(true);

        // R3-2 step 2: wait for MainWindow's real initial navigation to /operator/ (not data:).
        await ShellWebView2ReportsDomHelper.WaitForOperatorDocumentAsync(core, TimeSpan.FromSeconds(60))
            .ConfigureAwait(true);

        // R4: clear shared WebView2 cookies/storage before reload so login starts logged-out.
        await ShellWebView2ReportsDomHelper.ClearBrowserSessionAsync(core).ConfigureAwait(true);

        // R3-2 step 3: Reload only after initial /operator/, await NavigationCompleted, then re-wait.
        var navDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnNavCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            navDone.TrySetResult(e.IsSuccess);
        }

        core.NavigationCompleted += OnNavCompleted;
        try
        {
            core.Reload();
            var finished = await Task.WhenAny(navDone.Task, Task.Delay(TimeSpan.FromSeconds(60)))
                .ConfigureAwait(true);
            if (finished != navDone.Task)
            {
                throw new InvalidOperationException("Reload NavigationCompleted timed out after 60s");
            }

            if (!await navDone.Task.ConfigureAwait(true))
            {
                throw new InvalidOperationException("Reload NavigationCompleted reported IsSuccess=false");
            }
        }
        finally
        {
            core.NavigationCompleted -= OnNavCompleted;
        }

        await ShellWebView2ReportsDomHelper.WaitForOperatorDocumentAsync(core, TimeSpan.FromSeconds(60))
            .ConfigureAwait(true);

        using (var probe = await ShellWebView2ReportsDomHelper.EvalJsonAsync(
                       core, ShellWebView2ReportsOracle.BuildProbeSnapshotScript())
                   .ConfigureAwait(true))
        {
            ShellWebView2ReportsOracle.AssertProbeHealthy(probe.RootElement);
        }

        return (window, core);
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
        var received = previewApi.GetProperty("received");

        // R2-3: cash / card-reader expected + received vs seed + API + DOM.
        var cashExpectedApi = expected.GetProperty("cashExpected").GetInt64();
        var cardReaderExpectedApi = expected.GetProperty("cardReaderExpected").GetInt64();
        var cashReceivedApi = received.GetProperty("cashReceived").GetInt64();
        var cardReaderReceivedApi = received.GetProperty("cardReaderReceived").GetInt64();

        Assert.Equal(ShellReportsSeedHttp.ExpectedCashExpectedToman, cashExpectedApi);
        Assert.Equal(ShellReportsSeedHttp.ExpectedCardReaderExpectedToman, cardReaderExpectedApi);
        Assert.Equal(seeded.ReceivedCashToman, cashReceivedApi);
        Assert.Equal(seeded.ReceivedCardReaderToman, cardReaderReceivedApi);
        Assert.Equal(cashExpectedApi, cashReceivedApi);
        Assert.Equal(cardReaderExpectedApi, cardReaderReceivedApi);

        var cashFmt = cashExpectedApi.ToString("N0", CultureInfo.InvariantCulture);
        var cardFmt = cardReaderExpectedApi.ToString("N0", CultureInfo.InvariantCulture);
        Assert.Contains("نقد " + cashFmt, lines["closePreviewPreviewLine"], StringComparison.Ordinal);
        Assert.Contains("کارت‌خوان " + cardFmt, lines["closePreviewPreviewLine"], StringComparison.Ordinal);
        Assert.Contains("نقد " + cashFmt, lines["closePreviewReceivedCaption"], StringComparison.Ordinal);
        Assert.Contains("کارتخوان " + cardFmt, lines["closePreviewReceivedCaption"], StringComparison.Ordinal);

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

        // Gift must not inflate cash/card received (API + seed).
        Assert.Equal(seeded.ReceivedCashToman, cashReceivedApi);
        Assert.Equal(seeded.ReceivedCardReaderToman, cardReaderReceivedApi);
        Assert.NotEqual(cashReceivedApi + giftApi, cashReceivedApi);
        Assert.DoesNotContain(
            "نقد " + (cashReceivedApi + giftApi).ToString("N0", CultureInfo.InvariantCulture),
            lines["closePreviewReceivedCaption"],
            StringComparison.Ordinal);

        var confirmed = expected.GetProperty("cardToCardConfirmedExpected").GetInt64();
        Assert.Equal(seeded.ReceivedCardToCardToman, confirmed);
        Assert.Contains(
            "کارت‌به‌کارت تأییدشده " + confirmed.ToString("N0", CultureInfo.InvariantCulture),
            lines["closePreviewPreviewLine"],
            StringComparison.Ordinal);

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
        JsonElement dailyApi,
        string destinationCardId)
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

        ShellWebView2ReportsOracle.AssertAllTablesRtlNoMojibake(snap.RootElement);
        ShellWebView2ReportsOracle.AssertBreakdownParity(seeded, destinationCardId, dailyApi, snap.RootElement);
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

    private static async Task AssertEmptyMonthZeroTotalsAsync(CoreWebView2 core, JsonElement emptyMonthApi)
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

        Assert.True(summary.HasValue, "empty-month summary table missing");
        var monthlyIncome = emptyMonthApi.GetProperty("monthlyIncome");
        var summaryHeaders = summary.Value.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        var summaryCells = summary.Value.GetProperty("rows")[0].EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertSummaryParity(
            ShellWebView2ReportsOracle.ZeroAmounts,
            monthlyIncome,
            summaryHeaders,
            summaryCells);

        var month = snap.RootElement.GetProperty("month");
        Assert.Equal(JsonValueKind.Object, month.ValueKind);
        var headers = month.GetProperty("headers").EnumerateArray().Select(x => x.GetString() ?? "").ToList();

        JsonElement? totalDom = null;
        foreach (var row in month.GetProperty("rows").EnumerateArray())
        {
            if (string.Equals(row[0].GetString(), "جمع", StringComparison.Ordinal))
            {
                totalDom = row;
                break;
            }
        }

        Assert.True(totalDom.HasValue, "empty-month DOM missing جمع row");
        var totalCells = totalDom.Value.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        ShellWebView2ReportsOracle.AssertMonthDayRowParity(
            ShellWebView2ReportsOracle.ZeroAmounts,
            emptyMonthApi.GetProperty("total"),
            headers,
            totalCells,
            "جمع");
    }
}
#endif
