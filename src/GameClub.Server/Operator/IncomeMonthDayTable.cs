using System.Data;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class IncomeMonthDayTable(
    OperatorReportingService reports,
    IncomeMonthDayPending pending,
    AppDbContext db,
    OperatorContext operatorContext,
    IIncomeMonthDayTableBuildCoordinator buildCoordinator)
{
    private static readonly string[] AmountPropertyNames =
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

    public static int DaysInJalaliMonth(int jalaliYear, int jalaliMonth)
    {
        ValidateJalaliMonth(jalaliYear, jalaliMonth);
        if (jalaliMonth <= 6)
        {
            return 31;
        }

        if (jalaliMonth <= 11)
        {
            return 30;
        }

        return JalaliCalendar.IsLeapYear(jalaliYear) ? 30 : 29;
    }

    private void EnsureAggregateReportAccess()
    {
        if (operatorContext.Role == UserRole.Operator)
        {
            throw new ApiException(
                StatusCodes.Status403Forbidden,
                "forbidden",
                "Operators cannot view aggregate financial reports.");
        }
    }

    public static void ValidateJalaliMonth(int jalaliYear, int jalaliMonth)
    {
        if (jalaliMonth is < 1 or > 12)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_month", "ماه نامعتبر است");
        }

        try
        {
            JalaliCalendar.EnsureExists(jalaliYear, jalaliMonth, 1);
            var lastDay = jalaliMonth <= 6 ? 31 : jalaliMonth <= 11 ? 30 : JalaliCalendar.IsLeapYear(jalaliYear) ? 30 : 29;
            JalaliCalendar.EnsureExists(jalaliYear, jalaliMonth, lastDay);
        }
        catch (BillingException)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_month", "ماه نامعتبر است");
        }
    }

    public async Task<object> BuildAsync(int jalaliYear, int jalaliMonth, CancellationToken ct)
    {
        EnsureAggregateReportAccess();
        ValidateJalaliMonth(jalaliYear, jalaliMonth);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var monthly = await reports.MonthlyIncomeAsync(jalaliYear, jalaliMonth, ct);
        await buildCoordinator.AfterMonthlyBeforePendingAsync(ct);
        var monthPending = await pending.QueryMonthAsync(jalaliYear, jalaliMonth, ct);
        await tx.CommitAsync(ct);
        var projected = Project(monthly, monthPending, jalaliYear, jalaliMonth);
        return projected;
    }

    public static object Project(object monthlyResponse, IncomeMonthDayPending.MonthPending pending, int jalaliYear, int jalaliMonth)
    {
        var daysInMonth = DaysInJalaliMonth(jalaliYear, jalaliMonth);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(monthlyResponse));
        var root = doc.RootElement;

        var dataByJalaliDay = new Dictionary<int, JsonElement>();
        if (root.TryGetProperty("days", out var daysProp) && daysProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var dayEl in daysProp.EnumerateArray())
            {
                if (!dayEl.TryGetProperty("workingDay", out var wd) || wd.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!wd.TryGetProperty("year", out var yEl) || !wd.TryGetProperty("month", out var mEl) || !wd.TryGetProperty("day", out var dEl))
                {
                    continue;
                }

                var jalali = JalaliDate.FromGregorian(new LocalDate(yEl.GetInt32(), mEl.GetInt32(), dEl.GetInt32()));
                if (jalali.Year == jalaliYear && jalali.Month == jalaliMonth)
                {
                    dataByJalaliDay[jalali.Day] = dayEl.Clone();
                }
            }
        }

        var rows = new List<object>();
        for (var jalaliDay = 1; jalaliDay <= daysInMonth; jalaliDay++)
        {
            var g = JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, jalaliDay);
            var workingDay = new { year = g.Year, month = g.Month, day = g.Day };
            var pendingToman = pending.ByJalaliDay.GetValueOrDefault(jalaliDay);

            if (dataByJalaliDay.TryGetValue(jalaliDay, out var src))
            {
                rows.Add(new
                {
                    jalaliYear,
                    jalaliMonth,
                    jalaliDay,
                    workingDay,
                    playToman = ReadLong(src, "playToman"),
                    buffetToman = ReadLong(src, "buffetToman"),
                    servicesToman = ReadLong(src, "servicesToman"),
                    roundingToman = ReadLong(src, "roundingToman"),
                    surchargeToman = ReadLong(src, "surchargeToman"),
                    giftIssuedToman = ReadLong(src, "giftIssuedToman"),
                    walletTopUpToman = ReadLong(src, "walletTopUpToman"),
                    receivedMoneyToman = ReadLong(src, "receivedMoneyToman"),
                    receivedCashToman = ReadLong(src, "receivedCashToman"),
                    receivedCardReaderToman = ReadLong(src, "receivedCardReaderToman"),
                    receivedCardToCardToman = ReadLong(src, "receivedCardToCardToman"),
                    pendingCardToCardToman = pendingToman,
                });
            }
            else
            {
                rows.Add(ZeroRow(jalaliYear, jalaliMonth, jalaliDay, workingDay, pendingToman));
            }
        }

        var total = new Dictionary<string, long>();
        foreach (var name in AmountPropertyNames)
        {
            total[name] = ReadLong(root, name);
        }

        total["pendingCardToCardToman"] = pending.TotalToman;

        return new
        {
            daysInMonth,
            rows,
            total,
            monthlyIncome = monthlyResponse,
        };
    }

    private static object ZeroRow(int jy, int jm, int jd, object workingDay, long pendingToman)
        => new
        {
            jalaliYear = jy,
            jalaliMonth = jm,
            jalaliDay = jd,
            workingDay,
            playToman = 0L,
            buffetToman = 0L,
            servicesToman = 0L,
            roundingToman = 0L,
            surchargeToman = 0L,
            giftIssuedToman = 0L,
            walletTopUpToman = 0L,
            receivedMoneyToman = 0L,
            receivedCashToman = 0L,
            receivedCardReaderToman = 0L,
            receivedCardToCardToman = 0L,
            pendingCardToCardToman = pendingToman,
        };

    private static long ReadLong(JsonElement el, string name)
        => el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt64() : 0L;
}