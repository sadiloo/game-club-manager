using GameClub.Billing;

namespace GameClub.Billing.Tests;

/// <summary>Lane 1 wallet-rounding removal + PC write-off cap (AC/E + M-01..M-10 killers).</summary>
public sealed class WalletRoundingWriteOffCapTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;

    private static PaymentRoundingPolicy With(
        bool? enabled = null,
        long? step = null,
        RoundingDirection? dir = null,
        bool? applyWallet = null,
        long? walletMin = null)
        => new(
            enabled ?? PDef.Enabled,
            step ?? PDef.StepToman,
            dir ?? PDef.Direction,
            applyWallet ?? PDef.ApplyToWallet,
            walletMin ?? PDef.WalletMinBillToman,
            PDef.AllowWalletShortBalanceDebt);

    private static SessionCharge FlatGross(long gross, long hourly = 120_000, long minutes = 50)
    {
        var start = T.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(minutes);
        Assert.Equal(gross, MoneyMath.ChargeForMinutes(hourly, minutes, BillingPolicy.Default.Remainder));
        return new SessionCharge(
            "s-cap",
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
    public void m01_ac1_balance_only_never_rounds()
    {
        var r1 = PaymentRounding.Round(91_667, PDef, PaymentRoundingMode.BalanceOnly);
        Assert.Equal(91_667, r1.RoundedPayableToman);
        Assert.Equal(0, r1.RoundingDeltaToman);
        var r2 = PaymentRounding.Round(12_345, PDef, PaymentRoundingMode.BalanceOnly);
        Assert.Equal(12_345, r2.RoundedPayableToman);
        Assert.Equal(0, r2.RoundingDeltaToman);
        Assert.Equal(17_000, PaymentRounding.Round(17_000, PDef, PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
        Assert.Equal(
            49_500,
            PaymentRounding.Round(49_500, With(applyWallet: true, walletMin: 0), PaymentRoundingMode.BalanceOnly)
                .RoundedPayableToman);
    }

    [Fact]
    public void m02_ac2_counter_only_still_rounds()
    {
        var r = PaymentRounding.Round(91_667, PDef, PaymentRoundingMode.CounterOnly);
        Assert.Equal(95_000, r.RoundedPayableToman);
        Assert.Equal(3_333, r.RoundingDeltaToman);
    }

    [Fact]
    public void m03_ac5_mixed_up_wallet_exact_counter_absorbs()
    {
        var lines = new PayableLine[] { new("t", false, true, 149_850) };
        var wallets = new[] { new MemberWallet("m", 200_000, 0) };
        var a = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.Wallet, 50_001, "m"), new Tender(PaymentMethod.Cash, 99_999)],
            PDef,
            wallets);
        Assert.True(a.IsValid);
        Assert.Equal(150_000, a.PayableToman);
        Assert.Equal(150, a.RoundingToman);
        Assert.Equal(50_001, a.BalanceAppliedToman);
        Assert.Equal(50_001, a.Tenders.First(t => t.Method == PaymentMethod.Wallet).AmountToman);
        Assert.Equal(99_999, a.Tenders.First(t => t.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public void m03_r1b3_balance_only_down_short_wallet_rejected_no_forgive()
    {
        // R1-B3: Cash 0 → BalanceOnly; Direction=Down must NOT forgive short wallet (AC-1).
        var policy = With(dir: RoundingDirection.Down, step: 5_000);
        var lines = new PayableLine[] { new("t", false, true, 12_000) };
        var wallets = new[] { new MemberWallet("m", 50_000, 0) };
        var a = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.Wallet, 11_000, "m"), new Tender(PaymentMethod.Cash, 0)],
            policy,
            wallets);
        Assert.False(a.IsValid);
        Assert.Equal(12_000, a.PayableToman);
        Assert.Equal(0, a.RoundingToman);
    }

    [Fact]
    public void m03_adj3_mixed_down_clamp_payable_equals_wallet_counter_zero()
    {
        // True Mixed (positive cash) + Down: walletExact > roundedWhole → lift payable, counterDue=0.
        // Cash tender equal to 0 effective: tender exactly the pre-clamp counter leftover is trimmed.
        var policy = With(dir: RoundingDirection.Down, step: 5_000);
        var lines = new PayableLine[] { new("t", false, true, 12_000) };
        var wallets = new[] { new MemberWallet("m", 50_000, 0) };
        // rounded Down = 10_000; wallet 8_000 → counterDue 2_000 (no lift). Keep a Mixed lift case:
        // wallet 11_000 > 10_000 → payableOut 11_000, counterDue 0; any positive cash is Q1-rejected.
        var rejected = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.Wallet, 11_000, "m"), new Tender(PaymentMethod.Cash, 5_000)],
            policy,
            wallets);
        Assert.False(rejected.IsValid);

        // Mixed Down without lift: wallet under rounded, cash covers remainder.
        var ok = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.Wallet, 6_000, "m"), new Tender(PaymentMethod.Cash, 4_000)],
            policy,
            wallets);
        Assert.True(ok.IsValid, string.Join(";", ok.Errors.Select(e => e.Message)));
        Assert.Equal(10_000, ok.PayableToman);
        Assert.Equal(6_000, ok.BalanceAppliedToman);
        Assert.Equal(-2_000, ok.RoundingToman);
    }

    [Fact]
    public void m03_adj3_mixed_down_clamp_rejects_positive_excess_cash_q1()
    {
        var policy = With(dir: RoundingDirection.Down, step: 5_000);
        var lines = new PayableLine[] { new("t", false, true, 12_000) };
        var wallets = new[] { new MemberWallet("m", 50_000, 0) };
        var a = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.Wallet, 11_000, "m"), new Tender(PaymentMethod.Cash, 5_000)],
            policy,
            wallets);
        Assert.False(a.IsValid);
    }

    [Theory]
    [InlineData(7_000, true, 5_000, 5_000, 2_000)]
    [InlineData(3_000, true, 5_000, 3_000, 0)]
    [InlineData(7_000, true, 0, 0, 7_000)]
    [InlineData(7_000, false, 5_000, 0, 7_000)]
    public void m06_m07_m08_writeoff_cap_math(
        long overshoot,
        bool enabled,
        long cap,
        long expectWriteOff,
        long expectExcess)
    {
        // Flat session where balance=0 so entire gross is overshoot.
        var hourly = 120_000L;
        var minutes = overshoot * 60 / hourly; // may not be integer — build charge with exact gross=overshoot
        var start = T.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(10);
        var charge = new SessionCharge(
            "s-os",
            [
                new PricedSlice(
                    "a", "PC-1", "g", PlayMode.Online, 1, start, end, 600, 10, hourly,
                    RateSource.BaseTariff, null, overshoot),
            ],
            600,
            10,
            overshoot);
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 0),
            graceMinuteEnabled: false,
            pcOvershootWriteOff: new PcOvershootWriteOffCap(enabled, cap));
        Assert.Equal(expectWriteOff, settled.WriteOffToman);
        Assert.Equal(expectExcess, settled.BilledOvershootExcessToman);
        Assert.Equal(
            charge.TotalAmountToman,
            settled.MoneyConsumedToman
                + settled.BilledOvershootExcessToman
                + settled.DiscountToman
                + settled.WriteOffToman
                + settled.OmittedToman
                + settled.UncoveredToman);
    }

    [Fact]
    public void m09_grace_enabled_tail_still_respects_cap()
    {
        var charge = FlatGross(100_000);
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 50_000),
            graceMinuteEnabled: true,
            discount: null,
            pcOvershootWriteOff: new PcOvershootWriteOffCap(true, 5_000));
        Assert.Equal(5_000, settled.WriteOffToman);
        // Flat overshoot session: afterGrace 100k − balance 50k → natural 50k; cap 5k → excess 45k.
        Assert.Equal(45_000, settled.BilledOvershootExcessToman);
        Assert.Equal(50_000, settled.MoneyConsumedToman);
        Assert.Equal(
            charge.TotalAmountToman,
            settled.MoneyConsumedToman
                + settled.BilledOvershootExcessToman
                + settled.DiscountToman
                + (settled.Grace?.WaivedToman ?? 0)
                + settled.WriteOffToman
                + settled.OmittedToman
                + settled.UncoveredToman);
    }

    [Fact]
    public void r1b2_discounted_net_covered_by_wallet_no_spurious_writeoff()
    {
        // gross 100k, 10% → net 90k, balance 95k, cap 5k → WriteOff MUST be 0.
        var charge = FlatGross(100_000);
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 95_000),
            graceMinuteEnabled: false,
            discount: new SessionDiscount(LevelPercent: 10),
            pcOvershootWriteOff: new PcOvershootWriteOffCap(true, 5_000));
        Assert.Equal(0, settled.WriteOffToman);
        Assert.Equal(0, settled.BilledOvershootExcessToman);
        Assert.Equal(10_000, settled.DiscountToman);
        Assert.Equal(90_000, settled.MoneyConsumedToman);
        Assert.Equal(5_000, settled.UpdatedAccount.MoneyBalanceToman);
    }

    [Fact]
    public void r1b2_multi_line_session_preserves_per_line_discount_groups()
    {
        var start = T.At(2026, 6, 3, 14, 0);
        var mid = start.AddMinutes(25);
        var end = start.AddMinutes(50);
        // Two 50k slices (different groups) totaling 100k; balance 50k; 10%; cap 5k → BA-2 A.
        var charge = new SessionCharge(
            "s-ml",
            [
                new PricedSlice(
                    "a", "PC-1", "g-online", PlayMode.Online, 1, start, mid, 25 * 60, 25, 120_000,
                    RateSource.BaseTariff, null, 50_000),
                new PricedSlice(
                    "b", "PC-1", "g-offline", PlayMode.Offline, 1, mid, end, 25 * 60, 25, 120_000,
                    RateSource.BaseTariff, null, 50_000),
            ],
            50 * 60,
            50,
            100_000);
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 50_000),
            graceMinuteEnabled: false,
            discount: new SessionDiscount(LevelPercent: 10),
            pcOvershootWriteOff: new PcOvershootWriteOffCap(true, 5_000));
        Assert.Equal(5_000, settled.WriteOffToman);
        Assert.Equal(9_500, settled.DiscountToman);
        Assert.Equal(50_000, settled.MoneyConsumedToman);
        Assert.Equal(35_500, settled.BilledOvershootExcessToman);
    }

    [Fact]
    public void m10_ba2_a_discount_on_post_writeoff_collectible_gross()
    {
        var charge = FlatGross(100_000);
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 50_000),
            graceMinuteEnabled: false,
            discount: new SessionDiscount(LevelPercent: 10),
            pcOvershootWriteOff: new PcOvershootWriteOffCap(true, 5_000));
        Assert.Equal(5_000, settled.WriteOffToman);
        Assert.Equal(9_500, settled.DiscountToman);
        Assert.Equal(50_000, settled.MoneyConsumedToman);
        Assert.Equal(35_500, settled.BilledOvershootExcessToman);
        Assert.Equal(
            100_000,
            settled.MoneyConsumedToman
                + settled.BilledOvershootExcessToman
                + settled.DiscountToman
                + settled.WriteOffToman);
    }

    [Fact]
    public void adj2_null_cap_keeps_unlimited_legacy_writeoff()
    {
        var charge = FlatGross(100_000);
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount("m", 50_000),
            graceMinuteEnabled: false,
            discount: new SessionDiscount(LevelPercent: 10),
            pcOvershootWriteOff: null);
        Assert.True(settled.WriteOffToman > 5_000);
        Assert.Equal(0, settled.BilledOvershootExcessToman);
    }
}
