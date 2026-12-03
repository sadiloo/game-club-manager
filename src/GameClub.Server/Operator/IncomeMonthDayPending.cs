using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class IncomeMonthDayPending(AppDbContext db)
{
    public sealed record MonthPending(IReadOnlyDictionary<int, long> ByJalaliDay, long TotalToman);

    internal static (int Y1, int M1, int D1, int Y2, int M2, int D2) WorkingDayBounds(int jalaliYear, int jalaliMonth)
    {
        var daysInMonth = IncomeMonthDayTable.DaysInJalaliMonth(jalaliYear, jalaliMonth);
        var firstG = JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, 1);
        var lastG = JalaliCalendar.ToGregorian(jalaliYear, jalaliMonth, daysInMonth);
        return (firstG.Year, firstG.Month, firstG.Day, lastG.Year, lastG.Month, lastG.Day);
    }

    internal static string ExplainBoundedMonthQuerySql(AppDbContext db, int jalaliYear, int jalaliMonth)
        => BoundedMonthLines(db, jalaliYear, jalaliMonth).ToQueryString();

    internal static IQueryable<PaymentLineEntity> BoundedMonthLines(AppDbContext db, int jalaliYear, int jalaliMonth)
    {
        var (y1, m1, d1, y2, m2, d2) = WorkingDayBounds(jalaliYear, jalaliMonth);
        return db.PaymentLines.AsNoTracking()
            .Where(p =>
                p.Method == PaymentMethod.CardToCard
                && p.ConfirmationStatus == PaymentConfirmationStatus.Pending
                && p.Invoice != null
                && p.Invoice.Status != "void"
                && p.Invoice.WorkingDayYear != null
                && p.Invoice.WorkingDayMonth != null
                && p.Invoice.WorkingDayDay != null
                && (p.Invoice.WorkingDayYear > y1
                    || (p.Invoice.WorkingDayYear == y1
                        && (p.Invoice.WorkingDayMonth > m1
                            || (p.Invoice.WorkingDayMonth == m1 && p.Invoice.WorkingDayDay >= d1))))
                && (p.Invoice.WorkingDayYear < y2
                    || (p.Invoice.WorkingDayYear == y2
                        && (p.Invoice.WorkingDayMonth < m2
                            || (p.Invoice.WorkingDayMonth == m2 && p.Invoice.WorkingDayDay <= d2)))));
    }

    public async Task<MonthPending> QueryMonthAsync(int jalaliYear, int jalaliMonth, CancellationToken ct)
    {
        var lines = await BoundedMonthLines(db, jalaliYear, jalaliMonth)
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

        return new MonthPending(byDay, total);
    }
}