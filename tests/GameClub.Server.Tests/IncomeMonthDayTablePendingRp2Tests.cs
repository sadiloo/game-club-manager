using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class IncomeMonthDayTablePendingRp2Tests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task im11a_t14_pending_sql_bound_matches_legacy_over_rp2_fixtures()
    {
        await S3TestHelpers.ResetAsync(factory);
        await SeedRp2FixturesAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pending = scope.ServiceProvider.GetRequiredService<IncomeMonthDayPending>();

        var legacy = await IncomeMonthDayPendingLegacy.QueryMonthAsync(db, 1405, 8, CancellationToken.None);
        var bounded = await pending.QueryMonthAsync(1405, 8, CancellationToken.None);

        Assert.Equal(legacy.TotalToman, bounded.TotalToman);
        Assert.Equal(legacy.ByJalaliDay.Count, bounded.ByJalaliDay.Count);
        foreach (var (day, amount) in legacy.ByJalaliDay)
        {
            Assert.Equal(amount, bounded.ByJalaliDay[day]);
        }
    }

    [Fact]
    public async Task im11a_t15_pending_status_matrix_rp2_oracle()
    {
        await S3TestHelpers.ResetAsync(factory);
        await SeedRp2FixturesAsync();
        using var scope = factory.Services.CreateScope();
        var pending = scope.ServiceProvider.GetRequiredService<IncomeMonthDayPending>();
        var result = await pending.QueryMonthAsync(1405, 8, CancellationToken.None);

        Assert.Equal(1_500, result.ByJalaliDay.GetValueOrDefault(1));
        Assert.Equal(2_000, result.ByJalaliDay.GetValueOrDefault(30));
        Assert.Equal(3_500, result.TotalToman);
    }

    private async Task SeedRp2FixturesAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DestinationCards.Add(new DestinationCardEntity { Id = "im11a-card", Label = "IM11A" });
        var issued = factory.Clock.UtcNow.UtcDateTime;

        InvoiceEntity Inv(Guid id, long number, int gy, int gm, int gd, string status) => new()
        {
            Id = id,
            Number = number,
            Status = status,
            IssuedAtUtc = issued,
            BilledToUtc = issued,
            WorkingDayYear = gy,
            WorkingDayMonth = gm,
            WorkingDayDay = gd,
            BuffetGrossToman = 1,
            CollectibleToman = 1,
        };

        var inMonthDay1A = Inv(Guid.NewGuid(), 9_200_000_001, 2026, 10, 23, "confirmed");
        var inMonthDay1B = Inv(Guid.NewGuid(), 9_200_000_002, 2026, 10, 23, "confirmed");
        var inMonthDay30 = Inv(Guid.NewGuid(), 9_200_000_003, 2026, 11, 21, "confirmed");
        var strayOtherYear = Inv(Guid.NewGuid(), 9_200_000_004, 2025, 10, 23, "confirmed");
        var strayOutOfRange = Inv(Guid.NewGuid(), 9_200_000_005, 2026, 10, 22, "confirmed");
        var voidInv = Inv(Guid.NewGuid(), 9_200_000_006, 2026, 10, 23, "void");

        db.Invoices.AddRange(inMonthDay1A, inMonthDay1B, inMonthDay30, strayOtherYear, strayOutOfRange, voidInv);
        db.PaymentLines.AddRange(
            Line(inMonthDay1A.Id, 500, PaymentConfirmationStatus.Pending),
            Line(inMonthDay1B.Id, 1_000, PaymentConfirmationStatus.Pending),
            Line(inMonthDay30.Id, 2_000, PaymentConfirmationStatus.Pending),
            Line(strayOtherYear.Id, 256_000, PaymentConfirmationStatus.Pending),
            Line(strayOutOfRange.Id, 50_000, PaymentConfirmationStatus.Pending),
            Line(voidInv.Id, 16_000, PaymentConfirmationStatus.Pending),
            Line(inMonthDay1A.Id, 64_000, PaymentConfirmationStatus.Confirmed),
            Line(inMonthDay1B.Id, 32_000, PaymentConfirmationStatus.Rejected));

        await db.SaveChangesAsync();
    }

    private static PaymentLineEntity Line(Guid invoiceId, long amount, PaymentConfirmationStatus status) => new()
    {
        InvoiceId = invoiceId,
        Method = PaymentMethod.CardToCard,
        ConfirmationStatus = status,
        AmountToman = amount,
        DestinationCardId = "im11a-card",
        Reference = Guid.NewGuid().ToString("N")[..12],
    };
}