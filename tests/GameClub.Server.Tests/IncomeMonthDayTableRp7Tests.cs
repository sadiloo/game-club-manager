using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class IncomeMonthDayTableRp7Tests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task im11a_t17_rp7_wallet_and_gift_columns_match_shift_income_on_jalali_day_10()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, false);

        var g = JalaliCalendar.ToGregorian(1405, 8, 10);
        factory.Clock.SetTehran(g.Year, g.Month, g.Day, 12, 0);

        var customerRes = await op.PostAsJsonAsync("/api/operator/customers", new { name = "rp7-im11a", mobile = "09127778888" });
        customerRes.EnsureSuccessStatusCode();
        var customerId = (await customerRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await manager.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 10_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();

        (await manager.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/gift",
            new { giftToman = 2_000L }))
            .EnsureSuccessStatusCode();

        await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = g.Year, month = g.Month, day = g.Day },
            actualCashToman = 10_000L,
            actualCardReaderToman = 0L,
        });

        var body = await manager.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/monthly-days?year=1405&month=8");
        var row = RowForJalaliDay(body, 10);
        Assert.Equal(10_000, row.GetProperty("walletTopUpToman").GetInt64());
        Assert.Equal(2_000, row.GetProperty("giftIssuedToman").GetInt64());
        Assert.Equal(10_000, row.GetProperty("receivedCashToman").GetInt64());
        Assert.Equal(10_000, row.GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(0, row.GetProperty("pendingCardToCardToman").GetInt64());

        var total = body.GetProperty("total");
        long sumWallet = 0;
        long sumGift = 0;
        long sumReceived = 0;
        long sumPending = 0;
        foreach (var r in body.GetProperty("rows").EnumerateArray())
        {
            sumWallet = MoneyMath.CheckedAdd(sumWallet, r.GetProperty("walletTopUpToman").GetInt64());
            sumGift = MoneyMath.CheckedAdd(sumGift, r.GetProperty("giftIssuedToman").GetInt64());
            sumReceived = MoneyMath.CheckedAdd(sumReceived, r.GetProperty("receivedMoneyToman").GetInt64());
            sumPending = MoneyMath.CheckedAdd(sumPending, r.GetProperty("pendingCardToCardToman").GetInt64());
        }

        Assert.Equal(total.GetProperty("walletTopUpToman").GetInt64(), sumWallet);
        Assert.Equal(total.GetProperty("giftIssuedToman").GetInt64(), sumGift);
        Assert.Equal(total.GetProperty("receivedMoneyToman").GetInt64(), sumReceived);
        Assert.Equal(total.GetProperty("pendingCardToCardToman").GetInt64(), sumPending);
    }

    private static JsonElement RowForJalaliDay(JsonElement body, int jalaliDay)
    {
        foreach (var row in body.GetProperty("rows").EnumerateArray())
        {
            if (row.GetProperty("jalaliDay").GetInt32() == jalaliDay)
            {
                return row;
            }
        }

        throw new Xunit.Sdk.XunitException($"No row for jalali day {jalaliDay}");
    }
}