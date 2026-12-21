using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>Gap E / C6 — routes from OperatorShiftControllers.cs (preview) and OperatorReportsController.</summary>
[Collection("server")]
public sealed class S51_08_OpeningDebtReportingHttpTests(GameClubWebApplicationFactory factory)
{
    private static readonly string[] AcAmountFields =
    [
        "walletTopUpToman",
        "receivedCashToman",
        "receivedMoneyToman",
    ];

    private static async Task<Guid> CreateCustomerAsync(HttpClient client, string mobile)
    {
        var res = await client.PostAsJsonAsync("/api/operator/customers", new { name = "S51-08-rep", mobile });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static JsonElement RowForWorkingDay(JsonElement body, int year, int month, int day)
    {
        foreach (var row in body.GetProperty("rows").EnumerateArray())
        {
            var wd = row.GetProperty("workingDay");
            if (wd.GetProperty("year").GetInt32() == year
                && wd.GetProperty("month").GetInt32() == month
                && wd.GetProperty("day").GetInt32() == day)
            {
                return row;
            }
        }

        throw new Xunit.Sdk.XunitException($"No monthly-days row for workingDay {year}-{month}-{day}");
    }

    private static void AssertAmountFieldsEqual(JsonElement el, long expected)
    {
        foreach (var name in AcAmountFields)
        {
            Assert.Equal(expected, el.GetProperty(name).GetInt64());
        }
    }

    private static void AssertOtherDayAmountsZero(JsonElement body, int year, int month, int day)
    {
        foreach (var row in body.GetProperty("rows").EnumerateArray())
        {
            var wd = row.GetProperty("workingDay");
            if (wd.GetProperty("year").GetInt32() == year
                && wd.GetProperty("month").GetInt32() == month
                && wd.GetProperty("day").GetInt32() == day)
            {
                continue;
            }

            AssertAmountFieldsEqual(row, 0);
        }
    }

    [Fact]
    public async Task Opening_excluded_from_reports_then_topup_included_and_cu8_clamps()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);

        var debtorId = await CreateCustomerAsync(mgr, "09120802001");
        var creditId = await CreateCustomerAsync(mgr, "09120802002");
        (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{debtorId}/opening-balance",
            new { debtToman = 40_000L, giftToman = 5_000L })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{creditId}/opening-balance",
            new { realToman = 50_000L })).EnsureSuccessStatusCode();

        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Equal(0, preview.GetProperty("received").GetProperty("cashReceived").GetInt64());
        Assert.Equal(0, preview.GetProperty("received").GetProperty("cardReaderReceived").GetInt64());
        Assert.Equal(0, preview.GetProperty("giftIssuedToman").GetInt64());

        var cu8 = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/reports/wallet/cu8");
        Assert.Equal(50_000, cu8.GetProperty("realMoneyLiabilityToman").GetInt64());
        Assert.Equal(5_000, cu8.GetProperty("giftCreditLiabilityToman").GetInt64());
        Assert.Equal(0, cu8.GetProperty("giftsIssuedToman").GetInt64());

        // AC-4: before cash top-up, monthly-days must show no ghost opening amounts on jDay / total.
        var jDay = JalaliDate.FromGregorian(new LocalDate(2026, 6, 3));
        var monthDaysBefore = await mgr.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly-days?year={jDay.Year}&month={jDay.Month}");
        var jDayRowBefore = RowForWorkingDay(monthDaysBefore, 2026, 6, 3);
        AssertAmountFieldsEqual(jDayRowBefore, 0);
        AssertAmountFieldsEqual(monthDaysBefore.GetProperty("total"), 0);

        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{debtorId}/wallet/top-up",
            new { method = "Cash", amountToman = 25_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();

        var previewAfter = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Equal(25_000, previewAfter.GetProperty("received").GetProperty("cashReceived").GetInt64());

        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = 25_000L,
            actualCardReaderToman = 0L,
        })).EnsureSuccessStatusCode();

        var dailyAfter = await mgr.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/daily?year=2026&month=6&day=3");
        Assert.Equal(25_000, dailyAfter.GetProperty("walletTopUpToman").GetInt64());
        Assert.Equal(25_000, dailyAfter.GetProperty("receivedCashToman").GetInt64());
        Assert.Equal(0, dailyAfter.GetProperty("giftIssuedToman").GetInt64());

        var monthly = await mgr.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly?year={jDay.Year}&month={jDay.Month}");
        Assert.Equal(25_000, monthly.GetProperty("walletTopUpToman").GetInt64());

        // AC-5: replace ValueKind tautology with real post-close monthly-days amounts.
        var monthDays = await mgr.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly-days?year={jDay.Year}&month={jDay.Month}");
        var jDayRow = RowForWorkingDay(monthDays, 2026, 6, 3);
        var total = monthDays.GetProperty("total");
        AssertAmountFieldsEqual(jDayRow, 25_000);
        AssertAmountFieldsEqual(total, 25_000);
        Assert.Equal(
            monthly.GetProperty("walletTopUpToman").GetInt64(),
            total.GetProperty("walletTopUpToman").GetInt64());
        AssertOtherDayAmountsZero(monthDays, 2026, 6, 3);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var openingRows = await db.WalletLedger
            .Where(w => w.Kind == WalletLedgerKind.OpeningBalance)
            .ToListAsync();
        Assert.All(openingRows, r =>
        {
            Assert.Null(r.Method);
            Assert.Null(r.ShiftId);
            Assert.Null(r.WorkingDayYear);
        });
    }
}
