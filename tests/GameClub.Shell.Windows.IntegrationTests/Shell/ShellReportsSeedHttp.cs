#if NET48
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GameClub.Shell.Windows.IntegrationTests.Shell;

/// <summary>
/// Live CheckpointServer HTTP helpers for WebView2 reports seeding (ADJ-1, ADJ-2, ADJ-4, ADJ-7).
/// Manager login is separate from <see cref="ShellCiHttp"/> operator login.
/// </summary>
internal static class ShellReportsSeedHttp
{
    internal const long BuffetTeaToman = 10_000;
    internal const long ServicesCustomToman = 90_000;
    internal const long BillCashToman = 40_000;
    internal const long BillCardReaderToman = 30_000;
    internal const long BillC2cConfirmedToman = 20_000;
    internal const long BillC2cPendingToman = 10_000;
    internal const long WalletCashTopUpToman = 15_000;
    internal const long WalletGiftToman = 5_000;

    internal static ShellWebView2ReportsOracle.SeededIncomeAmounts ExpectedSeededIncome { get; } =
        new(
            PlayToman: 0,
            BuffetToman: BuffetTeaToman,
            ServicesToman: ServicesCustomToman,
            RoundingToman: 0,
            SurchargeToman: 0,
            GiftIssuedToman: WalletGiftToman,
            WalletTopUpToman: WalletCashTopUpToman,
            ReceivedCashToman: BillCashToman + WalletCashTopUpToman,
            ReceivedCardReaderToman: BillCardReaderToman,
            ReceivedCardToCardToman: BillC2cConfirmedToman,
            PendingCardToCardToman: BillC2cPendingToman);

    /// <summary>
    /// Live <c>GameClub.Server.TestHost</c> origin (same as CI <c>CHECKPOINT_SERVER_URL</c>).
    /// Used by WebView2 reports tests to point <see cref="GameClub.Shell.Shell.ShellSeams"/> panel overrides
    /// at the real server — never stub <c>/operator/</c> or reports HTTP.
    /// </summary>
    internal static string ServerBaseUrl =>
        (Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL") ?? "http://127.0.0.1:5000").TrimEnd('/');

    private static string BaseUrl => ServerBaseUrl;

    private static string ApiKey =>
        Environment.GetEnvironmentVariable("GAMECLUB_API_KEY") ?? "ci-test-key";

    internal sealed record WorkingDay(int Year, int Month, int Day);

    internal sealed record JalaliDay(int Year, int Month, int Day);

    internal sealed record ServerSettingsSnapshot(
        bool ShiftsEnabled,
        long GiftCapMaxToman,
        int GiftCapMaxPercent);

    internal sealed record SeedContext(
        WorkingDay IsolatedWorkingDay,
        JalaliDay IsolatedJalali,
        JalaliDay EmptyJalaliMonth,
        string DestinationCardId,
        string StationIdHint,
        long PendingCardToCardToman,
        ServerSettingsSnapshot PriorSettings);

    /// <summary>Close-preview expected cash = bill cash + wallet cash top-up (opening float 0).</summary>
    internal static long ExpectedCashExpectedToman => BillCashToman + WalletCashTopUpToman;

    internal static long ExpectedCardReaderExpectedToman => BillCardReaderToman;

    public static void EnsureServerReachable()
    {
        if (!ShellCiHttp.TryGetStationsOk())
        {
            throw new InvalidOperationException(
                $"CheckpointServer not reachable at {BaseUrl} (set CHECKPOINT_SERVER_URL / GAMECLUB_API_KEY).");
        }
    }

    public static async Task<string> LoginManagerAsync()
        => await LoginAsync("manager", "1234").ConfigureAwait(false);

    public static async Task<string> LoginOperatorAsync()
        => await LoginAsync("operator", "1111").ConfigureAwait(false);

    public static async Task<ServerSettingsSnapshot> SnapshotSettingsAsync()
    {
        var manager = await LoginManagerAsync().ConfigureAwait(false);
        using var state = await GetJsonAuthedAsync("/api/operator/shift/state", manager).ConfigureAwait(false);
        var shiftsEnabled = state.RootElement.GetProperty("shiftsEnabled").GetBoolean();
        using var gift = await GetJsonAuthedAsync("/api/operator/members/settings/operator-gift-cap", manager)
            .ConfigureAwait(false);
        return new ServerSettingsSnapshot(
            shiftsEnabled,
            gift.RootElement.GetProperty("maxToman").GetInt64(),
            gift.RootElement.GetProperty("maxPercent").GetInt32());
    }

    public static async Task RestoreSettingsAsync(ServerSettingsSnapshot prior)
    {
        var manager = await LoginManagerAsync().ConfigureAwait(false);
        var op = await LoginOperatorAsync().ConfigureAwait(false);

        await PutJsonAsync(
                "/api/operator/members/settings/operator-gift-cap",
                manager,
                new { maxToman = prior.GiftCapMaxToman, maxPercent = prior.GiftCapMaxPercent })
            .ConfigureAwait(false);

        await PutJsonAsync(
                "/api/operator/shift/settings",
                manager,
                new { shiftsEnabled = prior.ShiftsEnabled })
            .ConfigureAwait(false);

        // If shifts stay enabled, leave a fresh open shift so later money ops avoid 409 no_open_shift (R2-6).
        if (prior.ShiftsEnabled)
        {
            try
            {
                await DiscardOpenShiftIfAnyAsync(op).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // No open shift / already closed — continue to open.
            }

            await PostJsonAsync("/api/operator/shift/open", op, new { openingFloatToman = 0 })
                .ConfigureAwait(false);
        }
    }

    public static async Task<JsonDocument> GetJsonAuthedAsync(string path, string cookie)
    {
        var req = CreateRequest(path, "GET");
        req.Headers["Cookie"] = cookie;
        return await ReadJsonAsync(req, path).ConfigureAwait(false);
    }

    public static async Task<int> FetchStatusFromOperatorCookieAsync(string path, string cookie)
    {
        var req = CreateRequest(path, "GET");
        req.Headers["Cookie"] = cookie;
        try
        {
            using var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false);
            return (int)resp.StatusCode;
        }
        catch (WebException ex) when (ex.Response is HttpWebResponse error)
        {
            return (int)error.StatusCode;
        }
    }

    public static async Task<SeedContext> SeedReportsFixtureAsync()
    {
        EnsureServerReachable();
        var prior = await SnapshotSettingsAsync().ConfigureAwait(false);
        var manager = await LoginManagerAsync().ConfigureAwait(false);
        var op = await LoginOperatorAsync().ConfigureAwait(false);

        await PutJsonAsync("/api/operator/shift/settings", manager, new { shiftsEnabled = true })
            .ConfigureAwait(false);

        // Discard any pre-existing open shift so our seed owns a clean period (ADJ-1 isolation).
        await DiscardOpenShiftIfAnyAsync(op).ConfigureAwait(false);

        var cardId = "wv2-card-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        await PutJsonAsync($"/api/operator/destination-cards/{cardId}", manager, new { label = "wv2" })
            .ConfigureAwait(false);
        await PutJsonAsync(
                "/api/operator/members/settings/operator-gift-cap",
                manager,
                new { maxToman = 500_000L, maxPercent = 100 })
            .ConfigureAwait(false);

        await PostJsonAsync("/api/operator/shift/open", op, new { openingFloatToman = 0 })
            .ConfigureAwait(false);

        // ADJ-1(a): settle real bills + gift while period open.
        await ConfirmBuffetSaleWithSplitPaymentsAsync(op, cardId).ConfigureAwait(false);
        await IssueWalletCashAndGiftAsync(op, manager).ConfigureAwait(false);

        // Isolated far-off Gregorian working day (stamped only by our close).
        var isolated = new WorkingDay(2038, 6, 15);
        var isolatedJalali = await GregorianToJalaliAsync(isolated).ConfigureAwait(false);
        var emptyMonth = isolatedJalali.Month == 12
            ? new JalaliDay(isolatedJalali.Year + 1, 1, 1)
            : new JalaliDay(isolatedJalali.Year, isolatedJalali.Month + 1, 1);

        return new SeedContext(
            isolated,
            isolatedJalali,
            emptyMonth,
            cardId,
            "wv2-rep",
            BillC2cPendingToman,
            prior);
    }

    public static async Task<JsonDocument> GetClosePreviewAsync(string operatorCookie)
        => await GetJsonAuthedAsync("/api/operator/shift/close/preview", operatorCookie).ConfigureAwait(false);

    public static async Task CloseShiftStampingWorkingDayAsync(string operatorCookie, WorkingDay day)
    {
        using var preview = await GetClosePreviewAsync(operatorCookie).ConfigureAwait(false);
        var root = preview.RootElement;
        var expected = root.GetProperty("expected");
        var cashExpected = expected.GetProperty("cashExpected").GetInt64();
        var cardReaderExpected = expected.GetProperty("cardReaderExpected").GetInt64();
        var pending = expected.GetProperty("cardToCardPending").GetInt64();
        if (pending <= 0)
        {
            throw new InvalidOperationException(
                "ADJ-7: expected non-zero pending card-to-card at close time, got " + pending);
        }

        var sessionActions = new List<object>();
        foreach (var session in root.GetProperty("openSessions").EnumerateArray())
        {
            // ADJ-2: always carry foreign (and any) open sessions — never settle.
            sessionActions.Add(new
            {
                sessionId = session.GetProperty("sessionId").GetGuid(),
                action = "carry",
            });
        }

        try
        {
            await PostJsonAsync(
                    "/api/operator/shift/close",
                    operatorCookie,
                    new
                    {
                        workingDay = new { year = day.Year, month = day.Month, day = day.Day },
                        actualCashToman = cashExpected,
                        actualCardReaderToman = cardReaderExpected,
                        discrepancyExplanation = (string?)null,
                        sessionActions,
                    })
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // ADJ-7: never swallow close failure.
            throw new InvalidOperationException(
                $"ADJ-7: shift/close failed while pending C2C={pending} still pending: {ex.Message}",
                ex);
        }
    }

    public static async Task<JsonDocument> GetDailyIncomeAsync(string managerCookie, WorkingDay day)
        => await GetJsonAuthedAsync(
                $"/api/operator/reports/income/daily?year={day.Year}&month={day.Month}&day={day.Day}",
                managerCookie)
            .ConfigureAwait(false);

    public static async Task<JsonDocument> GetMonthlyDaysAsync(string managerCookie, int jalaliYear, int jalaliMonth)
        => await GetJsonAuthedAsync(
                $"/api/operator/reports/income/monthly-days?year={jalaliYear}&month={jalaliMonth}",
                managerCookie)
            .ConfigureAwait(false);

    public static async Task<JalaliDay> GregorianToJalaliAsync(WorkingDay day)
    {
        using var doc = await GetJsonAuthedAsync(
                $"/api/operator/shift/gregorian/{day.Year}/{day.Month}/{day.Day}",
                await LoginManagerAsync().ConfigureAwait(false))
            .ConfigureAwait(false);
        return new JalaliDay(
            doc.RootElement.GetProperty("year").GetInt32(),
            doc.RootElement.GetProperty("month").GetInt32(),
            doc.RootElement.GetProperty("day").GetInt32());
    }

    private static async Task DiscardOpenShiftIfAnyAsync(string operatorCookie)
    {
        JsonDocument preview;
        try
        {
            preview = await GetClosePreviewAsync(operatorCookie).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("409", StringComparison.Ordinal)
                                                   || ex.Message.Contains("no_open_shift", StringComparison.Ordinal))
        {
            return;
        }

        using (preview)
        {
            var root = preview.RootElement;
            if (!root.TryGetProperty("shiftId", out var shiftId) || shiftId.ValueKind == JsonValueKind.Null)
            {
                return;
            }

            var expected = root.GetProperty("expected");
            var cashExpected = expected.GetProperty("cashExpected").GetInt64();
            var cardReaderExpected = expected.GetProperty("cardReaderExpected").GetInt64();
            var sessionActions = new List<object>();
            foreach (var session in root.GetProperty("openSessions").EnumerateArray())
            {
                sessionActions.Add(new
                {
                    sessionId = session.GetProperty("sessionId").GetGuid(),
                    action = "carry",
                });
            }

            await PostJsonAsync(
                    "/api/operator/shift/close",
                    operatorCookie,
                    new
                    {
                        workingDay = new { year = 2090, month = 1, day = 2 },
                        actualCashToman = cashExpected,
                        actualCardReaderToman = cardReaderExpected,
                        discrepancyExplanation = cashExpected == 0 && cardReaderExpected == 0
                            ? null
                            : "wv2-reports discard prior shift",
                        sessionActions,
                    })
                .ConfigureAwait(false);
        }
    }

    private static async Task ConfirmBuffetSaleWithSplitPaymentsAsync(string opCookie, string cardId)
    {
        using var start = await PostJsonAsync("/api/operator/buffet-only/start", opCookie, null)
            .ConfigureAwait(false);
        var openSaleId = start.RootElement.GetProperty("openSaleId").GetGuid();

        await PostJsonAsync(
                $"/api/operator/buffet-only/{openSaleId}/lines",
                opCookie,
                new { catalogItemId = "tea" })
            .ConfigureAwait(false);
        await PostJsonAsync(
                $"/api/operator/buffet-only/{openSaleId}/lines",
                opCookie,
                new { catalogItemId = "custom-service", customAmountToman = ServicesCustomToman })
            .ConfigureAwait(false);

        await PostJsonAsync($"/api/operator/buffet-only/{openSaleId}/checkout", opCookie, null)
            .ConfigureAwait(false);

        var total = BuffetTeaToman + ServicesCustomToman;
        if (total != BillCashToman + BillCardReaderToman + BillC2cConfirmedToman + BillC2cPendingToman)
        {
            throw new InvalidOperationException("seed payment split does not sum to buffet total");
        }

        await PostJsonAsync(
                $"/api/operator/buffet-only/{openSaleId}/confirm",
                opCookie,
                new
                {
                    payments = new object[]
                    {
                        new { method = "Cash", amountToman = BillCashToman },
                        new { method = "CardReader", amountToman = BillCardReaderToman },
                        new
                        {
                            method = "CardToCard",
                            amountToman = BillC2cConfirmedToman,
                            destinationCardId = cardId,
                            reference = "wv2-c2c-ok",
                        },
                        new
                        {
                            method = "CardToCard",
                            amountToman = BillC2cPendingToman,
                            destinationCardId = cardId,
                            reference = "wv2-c2c-pend",
                        },
                    },
                })
            .ConfigureAwait(false);

        // Confirm exactly one C2C line; leave pending amount pending (ADJ-7).
        using var pendingDoc = await GetJsonAuthedAsync("/api/operator/payments/pending-card-to-card", opCookie)
            .ConfigureAwait(false);
        long? confirmId = null;
        foreach (var row in pendingDoc.RootElement.EnumerateArray())
        {
            var amount = row.GetProperty("amountToman").GetInt64();
            var dest = row.TryGetProperty("destinationCardId", out var d) ? d.GetString() : null;
            if (amount != BillC2cConfirmedToman
                || !string.Equals(dest, cardId, StringComparison.Ordinal))
            {
                continue;
            }

            // ListPendingCardToCardAsync serializes record Id as camelCase "id".
            if (row.TryGetProperty("id", out var idEl))
            {
                confirmId = idEl.GetInt64();
            }
            else if (row.TryGetProperty("paymentLineId", out var pl))
            {
                confirmId = pl.GetInt64();
            }

            break;
        }

        if (confirmId is null)
        {
            throw new InvalidOperationException(
                "Could not locate pending C2C line to confirm (expected amount "
                + BillC2cConfirmedToman + ").");
        }

        await PostJsonAsync($"/api/operator/payments/{confirmId.Value}/confirm", opCookie, null)
            .ConfigureAwait(false);
    }

    private static async Task IssueWalletCashAndGiftAsync(string opCookie, string managerCookie)
    {
        var mobile = "09" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture).Substring(0, 9);
        using var created = await PostJsonAsync(
                "/api/operator/customers",
                opCookie,
                new { name = "wv2-rep", mobile })
            .ConfigureAwait(false);
        var customerId = created.RootElement.GetProperty("id").GetGuid();

        await PostJsonAsync(
                $"/api/operator/members/customers/{customerId}/wallet/top-up",
                opCookie,
                new
                {
                    method = "Cash",
                    amountToman = WalletCashTopUpToman,
                    giftToman = WalletGiftToman,
                    commandId = Guid.NewGuid(),
                })
            .ConfigureAwait(false);
        _ = managerCookie;
    }

    private static async Task<string> LoginAsync(string username, string pin)
    {
        var req = CreateRequest("/api/operator/auth/login", "POST");
        req.ContentType = "application/json";
        var payload = Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { username, pin }));
        req.ContentLength = payload.Length;
        using (var s = await req.GetRequestStreamAsync().ConfigureAwait(false))
        {
            await s.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
        }

        using var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false);
        var setCookie = resp.Headers["Set-Cookie"];
        if (string.IsNullOrWhiteSpace(setCookie))
        {
            throw new InvalidOperationException(username + " login missing cookie");
        }

        var semi = setCookie.IndexOf(';');
        return semi > 0 ? setCookie.Substring(0, semi) : setCookie;
    }

    private static HttpWebRequest CreateRequest(string path, string method)
    {
        var req = (HttpWebRequest)WebRequest.Create(BaseUrl + path);
        req.Method = method;
        req.Timeout = 30_000;
        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        if (!path.StartsWith("/api/operator/", StringComparison.Ordinal)
            || path.StartsWith("/api/stations", StringComparison.Ordinal)
            || path.StartsWith("/api/sessions", StringComparison.Ordinal))
        {
            // Operator cookie routes do not need the API key; kiosk routes do.
        }

        if (path.StartsWith("/api/stations", StringComparison.Ordinal)
            || path.StartsWith("/api/sessions", StringComparison.Ordinal))
        {
            req.Headers["X-Api-Key"] = ApiKey;
        }

        return req;
    }

    private static async Task<JsonDocument> PostJsonAsync(string path, string cookie, object? body)
    {
        var req = CreateRequest(path, "POST");
        req.Headers["Cookie"] = cookie;
        if (body is null)
        {
            req.ContentLength = 0;
        }
        else
        {
            req.ContentType = "application/json";
            var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body));
            req.ContentLength = payload.Length;
            using var s = await req.GetRequestStreamAsync().ConfigureAwait(false);
            await s.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
        }

        return await ReadJsonAsync(req, path).ConfigureAwait(false);
    }

    private static async Task PutJsonAsync(string path, string cookie, object body)
    {
        var req = CreateRequest(path, "PUT");
        req.Headers["Cookie"] = cookie;
        req.ContentType = "application/json";
        var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body));
        req.ContentLength = payload.Length;
        using (var s = await req.GetRequestStreamAsync().ConfigureAwait(false))
        {
            await s.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
        }

        using var doc = await ReadJsonAsync(req, path).ConfigureAwait(false);
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpWebRequest req, string path)
    {
        try
        {
            using var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false);
            using var stream = resp.GetResponseStream();
            if (stream is null)
            {
                return JsonDocument.Parse("{}");
            }

            using var reader = new StreamReader(stream);
            var text = await reader.ReadToEndAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(text))
            {
                return JsonDocument.Parse("{}");
            }

            return JsonDocument.Parse(text);
        }
        catch (WebException ex) when (ex.Response is HttpWebResponse error)
        {
            using var stream = error.GetResponseStream();
            using var reader = stream is null ? null : new StreamReader(stream);
            var body = reader is null ? "" : await reader.ReadToEndAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"{req.Method} {path} failed: {(int)error.StatusCode} {error.StatusDescription}; body={body}",
                ex);
        }
    }
}
#endif
