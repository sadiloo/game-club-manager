using GameClub.Billing;

namespace GameClub.Billing.Tests;

/// <summary>S51-15 O17 Q3=A unit killers (M-07, M-08).</summary>
public sealed class S51_15_WriteOffDiscountTests
{
    private static SessionCharge FlatGross100k()
    {
        var start = T.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(50);
        const long hourly = 120_000;
        const long minutes = 50;
        const long gross = 100_000;
        Assert.Equal(gross, MoneyMath.ChargeForMinutes(hourly, minutes, BillingPolicy.Default.Remainder));
        return new SessionCharge(
            "s-o17",
            [
                new PricedSlice(
                    "a",
                    "PC-1",
                    "g",
                    PlayMode.Online,
                    1,
                    start,
                    end,
                    minutes * 60,
                    minutes,
                    hourly,
                    RateSource.BaseTariff,
                    null,
                    gross),
            ],
            minutes * 60,
            minutes,
            gross);
    }

    [Fact]
    public void e16_m07_o17_covered_gross_discount_only()
    {
        var charge = FlatGross100k();
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 50_000),
            graceMinuteEnabled: false,
            discount: new SessionDiscount(LevelPercent: 10));
        // Q3=A covered-gross with ledger PercentOf (trunc): Net 50_000 → covered gross 55_555,
        // Discount 5_555, WriteOff 44_445 (criteria's 5_556/44_444 is the floating 50_000/0.9 ideal).
        Assert.Equal(50_000, settled.MoneyConsumedToman);
        Assert.Equal(5_555, settled.DiscountToman);
        Assert.Equal(44_445, settled.WriteOffToman);
        Assert.Equal(0, settled.UncoveredToman);
        Assert.Equal(0, settled.OmittedToman);
        Assert.Null(settled.Grace);
        Assert.Equal(0, settled.UpdatedAccount.MoneyBalanceToman);
        Assert.True(settled.DiscountToman < 10_000, "must not grant pre-O17 full-gross 10%");
        Assert.Equal(
            charge.TotalAmountToman,
            settled.MoneyConsumedToman + settled.DiscountToman + settled.WriteOffToman);
    }

    [Fact]
    public void e17_m08_writeoff_zero_full_balance_discount_unchanged()
    {
        var charge = FlatGross100k();
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 100_000),
            graceMinuteEnabled: false,
            discount: new SessionDiscount(LevelPercent: 10));
        Assert.Equal(0, settled.WriteOffToman);
        Assert.Equal(10_000, settled.DiscountToman);
        Assert.Equal(90_000, settled.MoneyConsumedToman);
        Assert.Equal(
            charge.TotalAmountToman,
            settled.MoneyConsumedToman + settled.DiscountToman);
    }

    [Fact]
    public void e16_o17_covered_gross_also_when_grace_minute_enabled()
    {
        // review B-1: GraceMinuteEnabled=true must still apply O17 (no discount on written-off portion).
        // Grace free minute (gross 2_000 / waived net 1_800) then O17 on the rest → 5_755 / 42_445
        // (grace=false baseline remains 5_555 / 44_445).
        var charge = FlatGross100k();
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 50_000),
            graceMinuteEnabled: true,
            discount: new SessionDiscount(LevelPercent: 10));
        Assert.Equal(50_000, settled.MoneyConsumedToman);
        Assert.Equal(5_755, settled.DiscountToman);
        Assert.Equal(42_445, settled.WriteOffToman);
        Assert.Equal(1_800, settled.Grace!.WaivedToman);
        Assert.Equal(0, settled.UncoveredToman);
        Assert.Equal(0, settled.OmittedToman);
        Assert.True(settled.DiscountToman < 10_000, "must not grant pre-O17 full-gross 10% under grace");
        Assert.Equal(
            charge.TotalAmountToman,
            settled.MoneyConsumedToman
                + settled.DiscountToman
                + settled.WriteOffToman
                + settled.Grace.WaivedToman);
    }
}
