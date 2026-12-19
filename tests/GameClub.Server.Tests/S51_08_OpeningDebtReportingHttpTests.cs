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
    private static async Task<Guid> CreateCustomerAsync(HttpClient client, string mobile)
    {
        var res = await client.PostAsJsonAsync("/api/operator/customers", new { name = "S51-08-rep", mobile });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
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

        var jDay = JalaliDate.FromGregorian(new LocalDate(2026, 6, 3));
        var monthly = await mgr.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly?year={jDay.Year}&month={jDay.Month}");
        Assert.Equal(25_000, monthly.GetProperty("walletTopUpToman").GetInt64());

        var monthDays = await mgr.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/income/monthly-days?year={jDay.Year}&month={jDay.Month}");
        Assert.True(monthDays.ValueKind is JsonValueKind.Object or JsonValueKind.Array);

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
