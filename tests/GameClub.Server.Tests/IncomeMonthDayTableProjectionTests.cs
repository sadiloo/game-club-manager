using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

public sealed class IncomeMonthDayTableProjectionTests
{
    private static readonly string[] IncomeFieldNames =
    [
        "playToman",
        "buffetToman",
        "servicesToman",
        "roundingToman",
        "surchargeToman",
        "giftIssuedToman",
        "walletTopUpToman",
        "receivedMoneyToman",
        "receivedCashToman",
        "receivedCardReaderToman",
        "receivedCardToCardToman",
    ];

    [Theory]
    [InlineData(1405, 1)]
    [InlineData(1405, 2)]
    [InlineData(1405, 3)]
    [InlineData(1405, 4)]
    [InlineData(1405, 5)]
    [InlineData(1405, 6)]
    public void im11a_proj_month_length_months_1_through_6_are_31(int year, int month)
    {
        Assert.Equal(31, IncomeMonthDayTable.DaysInJalaliMonth(year, month));
    }

    [Theory]
    [InlineData(1405, 7)]
    [InlineData(1405, 8)]
    [InlineData(1405, 9)]
    [InlineData(1405, 10)]
    [InlineData(1405, 11)]
    public void im11a_proj_month_length_months_7_through_11_are_30(int year, int month)
    {
        Assert.Equal(30, IncomeMonthDayTable.DaysInJalaliMonth(year, month));
    }

    [Fact]
    public void im11a_proj_esfand_1403_is_30_days()
    {
        Assert.Equal(30, IncomeMonthDayTable.DaysInJalaliMonth(1403, 12));
    }

    [Theory]
    [InlineData(1404)]
    [InlineData(1405)]
    public void im11a_proj_esfand_1404_and_1405_are_29_days(int year)
    {
        Assert.Equal(29, IncomeMonthDayTable.DaysInJalaliMonth(year, 12));
    }

    [Fact]
    public void im11a_proj_zero_fill_produces_twelve_zero_amounts()
    {
        var monthly = new { days = Array.Empty<object>(), receivedCashToman = 0L };
        var pending = new IncomeMonthDayPending.MonthPending(
            new Dictionary<int, long>(), 0L);
        var projected = IncomeMonthDayTable.Project(monthly, pending, 1405, 8);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(projected));
        var row = doc.RootElement.GetProperty("rows")[15];
        foreach (var name in IncomeFieldNames)
        {
            Assert.Equal(0, row.GetProperty(name).GetInt64());
        }

        Assert.Equal(0, row.GetProperty("pendingCardToCardToman").GetInt64());
    }

    [Fact]
    public void im11a_proj_rows_ordered_jalali_day_1_through_n()
    {
        var monthly = new { days = Array.Empty<object>() };
        var pending = new IncomeMonthDayPending.MonthPending(
            new Dictionary<int, long>(), 0L);
        var projected = IncomeMonthDayTable.Project(monthly, pending, 1405, 7);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(projected));
        var rows = doc.RootElement.GetProperty("rows");
        Assert.Equal(30, rows.GetArrayLength());
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(i + 1, rows[i].GetProperty("jalaliDay").GetInt32());
        }
    }

    [Fact]
    public void im11a_proj_total_rollup_copies_eleven_fields_from_monthly()
    {
        var monthly = new
        {
            days = Array.Empty<object>(),
            playToman = 1L,
            buffetToman = 2L,
            servicesToman = 3L,
            roundingToman = 4L,
            surchargeToman = 5L,
            giftIssuedToman = 6L,
            walletTopUpToman = 7L,
            receivedMoneyToman = 8L,
            receivedCashToman = 9L,
            receivedCardReaderToman = 10L,
            receivedCardToCardToman = 11L,
        };
        var pending = new IncomeMonthDayPending.MonthPending(
            new Dictionary<int, long> { [16] = 20L }, 20L);
        var projected = IncomeMonthDayTable.Project(monthly, pending, 1405, 8);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(projected));
        var total = doc.RootElement.GetProperty("total");
        Assert.Equal(1, total.GetProperty("playToman").GetInt64());
        Assert.Equal(2, total.GetProperty("buffetToman").GetInt64());
        Assert.Equal(3, total.GetProperty("servicesToman").GetInt64());
        Assert.Equal(4, total.GetProperty("roundingToman").GetInt64());
        Assert.Equal(5, total.GetProperty("surchargeToman").GetInt64());
        Assert.Equal(6, total.GetProperty("giftIssuedToman").GetInt64());
        Assert.Equal(7, total.GetProperty("walletTopUpToman").GetInt64());
        Assert.Equal(8, total.GetProperty("receivedMoneyToman").GetInt64());
        Assert.Equal(9, total.GetProperty("receivedCashToman").GetInt64());
        Assert.Equal(10, total.GetProperty("receivedCardReaderToman").GetInt64());
        Assert.Equal(11, total.GetProperty("receivedCardToCardToman").GetInt64());

        Assert.Equal(20L, total.GetProperty("pendingCardToCardToman").GetInt64());
    }

    [Fact]
    public void im11a_proj_total_twelve_fields_equal_sum_of_rows()
    {
        var g16 = JalaliCalendar.ToGregorian(1405, 8, 16);
        var monthly = new
        {
            days = new[]
            {
                new
                {
                    workingDay = new { year = g16.Year, month = g16.Month, day = g16.Day },
                    playToman = 1L,
                    buffetToman = 2L,
                    servicesToman = 0L,
                    roundingToman = 0L,
                    surchargeToman = 0L,
                    giftIssuedToman = 0L,
                    walletTopUpToman = 0L,
                    receivedMoneyToman = 100_000L,
                    receivedCashToman = 60_000L,
                    receivedCardReaderToman = 40_000L,
                    receivedCardToCardToman = 0L,
                },
            },
            playToman = 1L,
            buffetToman = 2L,
            servicesToman = 0L,
            roundingToman = 0L,
            surchargeToman = 0L,
            giftIssuedToman = 0L,
            walletTopUpToman = 0L,
            receivedMoneyToman = 100_000L,
            receivedCashToman = 60_000L,
            receivedCardReaderToman = 40_000L,
            receivedCardToCardToman = 0L,
        };
        var pending = new IncomeMonthDayPending.MonthPending(
            new Dictionary<int, long> { [16] = 20L }, 20L);
        var projected = IncomeMonthDayTable.Project(monthly, pending, 1405, 8);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(projected));
        var rows = doc.RootElement.GetProperty("rows").EnumerateArray().ToList();
        var total = doc.RootElement.GetProperty("total");
        var amountNames = IncomeFieldNames.Concat(new[] { "pendingCardToCardToman" }).ToArray();
        foreach (var name in amountNames)
        {
            long sum = 0;
            foreach (var row in rows)
            {
                sum = MoneyMath.CheckedAdd(sum, row.GetProperty(name).GetInt64());
            }

            Assert.Equal(sum, total.GetProperty(name).GetInt64());
        }
    }
}