using GameClub.Billing;

namespace GameClub.Billing.Tests;

/// <summary>S51-10 pure PaymentRounding engine (E-table + C2/C3/C10 + mutant killers M-01..M-19).</summary>
public class S51_10_PaymentRoundingTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;

    private static PaymentRoundingPolicy With(
        bool? enabled = null,
        long? step = null,
        RoundingDirection? dir = null,
        bool? applyWallet = null,
        long? walletMin = null,
        bool? allowDebt = null)
        => new(
            enabled ?? PDef.Enabled,
            step ?? PDef.StepToman,
            dir ?? PDef.Direction,
            applyWallet ?? PDef.ApplyToWallet,
            walletMin ?? PDef.WalletMinBillToman,
            allowDebt ?? PDef.AllowWalletShortBalanceDebt);

    [Fact]
    public void policy_default_and_off_match_c1()
    {
        Assert.True(PDef.Enabled);
        Assert.Equal(5_000, PDef.StepToman);
        Assert.Equal(RoundingDirection.Up, PDef.Direction);
        Assert.True(PDef.ApplyToWallet);
        Assert.Equal(5_000, PDef.WalletMinBillToman);
        Assert.True(PDef.AllowWalletShortBalanceDebt);
        Assert.False(PaymentRoundingPolicy.Off.Enabled);
    }

    [Fact]
    public void classify_mode_positive_tenders_and_zeros_n1_c10_m19()
    {
        Assert.Equal(PaymentRoundingMode.CounterOnly, PaymentRounding.ClassifyMode([]));
        Assert.Equal(PaymentRoundingMode.CounterOnly, PaymentRounding.ClassifyMode([new Tender(PaymentMethod.Cash, 0)]));
        Assert.Equal(PaymentRoundingMode.CounterOnly, PaymentRounding.ClassifyMode([new Tender(PaymentMethod.Cash, 3_000)]));
        Assert.Equal(PaymentRoundingMode.BalanceOnly, PaymentRounding.ClassifyMode([new Tender(PaymentMethod.Wallet, 1, "m")]));
        Assert.Equal(PaymentRoundingMode.BalanceOnly, PaymentRounding.ClassifyMode([new Tender(PaymentMethod.PcBalance, 4_999)]));
        Assert.Equal(
            PaymentRoundingMode.Mixed,
            PaymentRounding.ClassifyMode([new Tender(PaymentMethod.Wallet, 1, "m"), new Tender(PaymentMethod.Cash, 1)]));
        // M-19: zero wallet tender must not flip counter-only → mixed
        Assert.Equal(
            PaymentRoundingMode.CounterOnly,
            PaymentRounding.ClassifyMode([new Tender(PaymentMethod.Cash, 3_000), new Tender(PaymentMethod.Wallet, 0, "m")]));
    }

    [Fact]
    public void classify_pc_balance_is_balance_only_m18()
    {
        Assert.Equal(
            PaymentRoundingMode.BalanceOnly,
            PaymentRounding.ClassifyMode([new Tender(PaymentMethod.PcBalance, 4_999)]));
        var r = PaymentRounding.RoundForTenders(4_999, PDef, [new Tender(PaymentMethod.PcBalance, 4_999)]);
        Assert.Equal(4_999, r.RoundedPayableToman);
    }

    [Fact]
    public void c2_negative_raw_bill_m01()
    {
        var ex = Assert.Throws<BillingException>(() => PaymentRounding.Round(-1, PDef, PaymentRoundingMode.CounterOnly));
        Assert.Equal(BillingErrors.InvalidMoney, ex.Code);
    }

    [Fact]
    public void c2_enabled_false_exact_even_when_step_nonzero_m02_e26()
    {
        var r = PaymentRounding.Round(49_500, PaymentRoundingPolicy.Off, PaymentRoundingMode.CounterOnly);
        Assert.Equal(49_500, r.RoundedPayableToman);
        Assert.Equal(0, r.RoundingDeltaToman);
        Assert.Equal(49_500, PaymentRounding.Round(49_500, PaymentRoundingPolicy.Off, PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
        Assert.Equal(49_500, PaymentRounding.Round(49_500, PaymentRoundingPolicy.Off, PaymentRoundingMode.Mixed).RoundedPayableToman);
    }

    [Fact]
    public void c2_step_zero_when_enabled_invalid_policy_m03()
    {
        var ex = Assert.Throws<BillingException>(() =>
            PaymentRounding.Round(10_000, With(step: 0), PaymentRoundingMode.CounterOnly));
        Assert.Equal(BillingErrors.InvalidPolicy, ex.Code);
    }

    [Fact]
    public void c2_off_with_step_zero_still_exact_n2()
    {
        var offZeroStep = new PaymentRoundingPolicy(false, 0, RoundingDirection.Up, true, 5_000, true);
        var r = PaymentRounding.Round(10_000, offZeroStep, PaymentRoundingMode.CounterOnly);
        Assert.Equal(10_000, r.RoundedPayableToman);
        Assert.Equal(0, r.RoundingDeltaToman);
    }

    [Fact]
    public void c2_wallet_min_negative_even_when_disabled_m04_n2()
    {
        var ex = Assert.Throws<BillingException>(() =>
            PaymentRounding.Round(10_000, With(enabled: false, walletMin: -1), PaymentRoundingMode.BalanceOnly));
        Assert.Equal(BillingErrors.InvalidPolicy, ex.Code);
    }

    [Fact]
    public void c2_unknown_direction_m05()
    {
        var ex = Assert.Throws<BillingException>(() =>
            PaymentRounding.Round(49_500, With(dir: (RoundingDirection)99), PaymentRoundingMode.CounterOnly));
        Assert.Equal(BillingErrors.InvalidPolicy, ex.Code);
    }

    [Fact]
    public void c3_exact_multiple_delta_zero_m06()
    {
        var r = PaymentRounding.Round(50_000, PDef, PaymentRoundingMode.CounterOnly);
        Assert.Equal(50_000, r.RoundedPayableToman);
        Assert.Equal(0, r.RoundingDeltaToman);
    }

    [Fact]
    public void c3_down_and_nearest_e28_m07_m08()
    {
        var down = PaymentRounding.Round(49_500, With(dir: RoundingDirection.Down), PaymentRoundingMode.CounterOnly);
        Assert.Equal(45_000, down.RoundedPayableToman);
        Assert.Equal(-4_500, down.RoundingDeltaToman);

        var halfUp = PaymentRounding.Round(47_500, With(dir: RoundingDirection.Nearest), PaymentRoundingMode.CounterOnly);
        Assert.Equal(50_000, halfUp.RoundedPayableToman);
        Assert.Equal(2_500, halfUp.RoundingDeltaToman);

        var halfDown = PaymentRounding.Round(47_499, With(dir: RoundingDirection.Nearest), PaymentRoundingMode.CounterOnly);
        Assert.Equal(45_000, halfDown.RoundedPayableToman);
        Assert.Equal(-2_499, halfDown.RoundingDeltaToman);
    }

    [Fact]
    public void c3_nearest_odd_step_m09()
    {
        // Step=5, rem=2 → rem < (2 + 1) = 3 → round down to 5
        var r = PaymentRounding.Round(7, With(step: 5, dir: RoundingDirection.Nearest), PaymentRoundingMode.CounterOnly);
        Assert.Equal(5, r.RoundedPayableToman);
        Assert.Equal(-2, r.RoundingDeltaToman);
    }

    [Fact]
    public void c2_overflow_up_m10()
    {
        var ex = Assert.Throws<BillingException>(() =>
            PaymentRounding.Round(long.MaxValue - 1, PDef, PaymentRoundingMode.CounterOnly));
        Assert.Equal(BillingErrors.InvalidMoney, ex.Code);
    }

    [Fact]
    public void fu1_overflow_nearest_near_long_max()
    {
        // MaxValue % 10 == 7 ≥ half(10) → Nearest rounds up and overflows CheckedAdd.
        var ex = Assert.Throws<BillingException>(() =>
            PaymentRounding.Round(long.MaxValue, With(step: 10, dir: RoundingDirection.Nearest), PaymentRoundingMode.CounterOnly));
        Assert.Equal(BillingErrors.InvalidMoney, ex.Code);
    }

    [Fact]
    public void c4_counter_only_below_wallet_min_still_rounds_m11_e2()
    {
        var r = PaymentRounding.Round(3_000, PDef, PaymentRoundingMode.CounterOnly);
        Assert.Equal(5_000, r.RoundedPayableToman);
        Assert.Equal(2_000, r.RoundingDeltaToman);
        Assert.Equal(5_000, PaymentRounding.Round(3_000, With(applyWallet: false), PaymentRoundingMode.CounterOnly).RoundedPayableToman);
    }

    [Fact]
    public void c5_balance_only_apply_to_wallet_false_exact_m12_e13()
    {
        var r = PaymentRounding.Round(49_500, With(applyWallet: false), PaymentRoundingMode.BalanceOnly);
        Assert.Equal(49_500, r.RoundedPayableToman);
        Assert.Equal(0, r.RoundingDeltaToman);
    }

    [Fact]
    public void c5_balance_equal_wallet_min_never_rounds_lane1_ac1()
    {
        // Lane 1 AC-1: BalanceOnly never rounds (was S51-10 wallet-min round).
        var r = PaymentRounding.Round(5_000, With(step: 10_000, walletMin: 5_000), PaymentRoundingMode.BalanceOnly);
        Assert.Equal(5_000, r.RoundedPayableToman);
        Assert.Equal(0, r.RoundingDeltaToman);
    }

    [Fact]
    public void c5_dynamic_wallet_min_ignored_for_balance_only_lane1_ac1()
    {
        Assert.Equal(6_000, PaymentRounding.Round(6_000, With(walletMin: 10_000), PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
        Assert.Equal(4_000, PaymentRounding.Round(4_000, With(walletMin: 3_000), PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
    }

    [Fact]
    public void c6_mixed_under_wallet_min_still_rounds_lane1_ac5()
    {
        // Lane 1 AC-5: Mixed rounds whenever Enabled (WalletMin no longer gates).
        Assert.Equal(5_000, PaymentRounding.Round(4_000, PDef, PaymentRoundingMode.Mixed).RoundedPayableToman);
        Assert.Equal(5_000, PaymentRounding.Round(3_000, PDef, PaymentRoundingMode.Mixed).RoundedPayableToman);
        Assert.Equal(
            0,
            PaymentRounding.Round(4_000, With(dir: RoundingDirection.Down), PaymentRoundingMode.Mixed).RoundedPayableToman);
        Assert.Equal(
            4_000,
            PaymentRounding.Round(4_000, With(dir: RoundingDirection.Down), PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
    }

    [Fact]
    public void c6_mixed_equal_wallet_min_rounds_m16_e20()
    {
        var r = PaymentRounding.Round(5_000, With(step: 10_000, walletMin: 5_000), PaymentRoundingMode.Mixed);
        Assert.Equal(10_000, r.RoundedPayableToman);
    }

    [Fact]
    public void c6_mixed_ignores_apply_to_wallet_false_m17_e16()
    {
        var r = PaymentRounding.Round(12_000, With(applyWallet: false), PaymentRoundingMode.Mixed);
        Assert.Equal(15_000, r.RoundedPayableToman);
        Assert.Equal(3_000, r.RoundingDeltaToman);
    }

    [Fact]
    public void e1_e27_zero_and_idempotency()
    {
        Assert.Equal(50_000, PaymentRounding.Round(49_500, PDef, PaymentRoundingMode.CounterOnly).RoundedPayableToman);
        var zero = PaymentRounding.Round(0, PDef, PaymentRoundingMode.CounterOnly);
        Assert.Equal(0, zero.RoundedPayableToman);
        Assert.Equal(0, zero.RoundingDeltaToman);
        var once = PaymentRounding.Round(49_500, PDef, PaymentRoundingMode.CounterOnly);
        var again = PaymentRounding.Round(once.RoundedPayableToman, PDef, PaymentRoundingMode.CounterOnly);
        Assert.Equal(once.RoundedPayableToman, again.RoundedPayableToman);
        Assert.Equal(0, again.RoundingDeltaToman);
    }

    [Fact]
    public void step_one_always_exact()
    {
        var p = With(step: 1);
        Assert.Equal(12_345, PaymentRounding.Round(12_345, p, PaymentRoundingMode.CounterOnly).RoundedPayableToman);
    }

    [Fact]
    public void wallet_min_zero_balance_only_stays_exact_lane1_ac1()
    {
        var p = With(walletMin: 0);
        Assert.Equal(1, PaymentRounding.Round(1, p, PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
    }

    [Fact]
    public void e4_e7_e10_balance_never_rounds_lane1_ac1()
    {
        Assert.Equal(49_500, PaymentRounding.Round(49_500, PDef, PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
        Assert.Equal(4_999, PaymentRounding.Round(4_999, PDef, PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
        Assert.Equal(5_001, PaymentRounding.Round(5_001, PDef, PaymentRoundingMode.BalanceOnly).RoundedPayableToman);
    }
}
