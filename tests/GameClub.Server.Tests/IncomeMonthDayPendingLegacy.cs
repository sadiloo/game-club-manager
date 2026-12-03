using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Tests;

/// <summary>Pre-F4 in-memory month filter (parity oracle only).</summary>
internal static class IncomeMonthDayPendingLegacy
{
    public static async Task<IncomeMonthDayPending.MonthPending> QueryMonthAsync(
        AppDbContext db,
        int jalaliYear,
        int jalaliMonth,
        CancellationToken ct)
    {
        var lines = await db.PaymentLines.AsNoTracking()
            .Where(p =>
                p.Method == PaymentMethod.CardToCard
                && p.ConfirmationStatus == PaymentConfirmationStatus.Pending
                && p.Invoice != null
                && p.Invoice.Status != "void"
                && p.Invoice.WorkingDayYear != null
                && p.Invoice.WorkingDayMonth != null
                && p.Invoice.WorkingDayDay != null)
            .Select(p => new
            {
                p.AmountToman,
                p.Invoice!.WorkingDayYear,
                p.Invoice.WorkingDayMonth,
                p.Invoice.WorkingDayDay,
            })
            .ToListAsync(ct);

        var byDay = new Dictionary<int, long>();
        long total = 0;
        foreach (var line in lines)
        {
            if (line.WorkingDayYear is not int y || line.WorkingDayMonth is not int m || line.WorkingDayDay is not int d)
            {
                continue;
            }

            var jalali = JalaliDate.FromGregorian(new LocalDate(y, m, d));
            if (jalali.Year != jalaliYear || jalali.Month != jalaliMonth)
            {
                continue;
            }

            byDay[jalali.Day] = MoneyMath.CheckedAdd(byDay.GetValueOrDefault(jalali.Day), line.AmountToman);
            total = MoneyMath.CheckedAdd(total, line.AmountToman);
        }

        return new IncomeMonthDayPending.MonthPending(byDay, total);
    }
}