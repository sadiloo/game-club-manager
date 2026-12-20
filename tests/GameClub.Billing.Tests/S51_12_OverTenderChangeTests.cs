using GameClub.Billing;

namespace GameClub.Billing.Tests;

/// <summary>S51-12 O34/Q1/Q5 unit killers (M-01..M-06) + O33 lift regression.</summary>
public sealed class S51_12_OverTenderChangeTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;

    private static AllocationResult Allocate(
        long net,
        Tender[] tenders,
        long walletBal = 1_000_000)
        => PaymentAllocator.Allocate(
            [new PayableLine("x", false, true, net)],
            tenders,
            PDef,
            [new MemberWallet("m", walletBal, 0)]);

    [Fact]
    public void e1_m01_split_all_cash_over_change_5000_effective_cash_15000()
    {
        var split = PaymentSplitter.Split(15_000, [new Tender(PaymentMethod.Cash, 20_000)]);
        Assert.True(split.IsValid);
        Assert.Equal(5_000, split.ChangeToman);
        Assert.Equal(15_000, split.Tenders.Single(t => t.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public void e3_m02_split_card_over_rejected()
    {
        var split = PaymentSplitter.Split(15_000, [new Tender(PaymentMethod.CardReader, 20_000)]);
        Assert.False(split.IsValid);
        Assert.Contains(split.Errors, e => e.Code == PaymentErrors.SumMismatch);
        Assert.Equal(0, split.ChangeToman);
    }

    [Fact]
    public void e6_m02_split_card_over_with_cash_still_rejected_when_noncash_exceeds()
    {
        var split = PaymentSplitter.Split(
            15_000,
            [new Tender(PaymentMethod.CardReader, 16_000), new Tender(PaymentMethod.Cash, 4_000)]);
        Assert.False(split.IsValid);
        Assert.Contains(split.Errors, e => e.Code == PaymentErrors.SumMismatch);
    }

    [Fact]
    public void e15b_m03_split_q1_noncash_covers_100_percent_plus_cash_rejected()
    {
        var split = PaymentSplitter.Split(
            50_000,
            [new Tender(PaymentMethod.CardReader, 50_000), new Tender(PaymentMethod.Cash, 5_000)]);
        Assert.False(split.IsValid);
        Assert.Equal(0, split.ChangeToman);
    }

    [Fact]
    public void e2_m04_m06_allocate_mixed_wallet_cash_over_effective_cash_1000()
    {
        var alloc = Allocate(
            49_500,
            [new Tender(PaymentMethod.Wallet, 49_000, "m"), new Tender(PaymentMethod.Cash, 5_000)],
            walletBal: 100_000);
        Assert.True(alloc.IsValid);
        Assert.Equal(50_000, alloc.PayableToman);
        Assert.Equal(4_000, alloc.ChangeToman);
        Assert.Equal(49_000, alloc.Tenders.Single(t => t.Method == PaymentMethod.Wallet).AmountToman);
        Assert.Equal(1_000, alloc.Tenders.Single(t => t.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public void e5_m05_allocate_wallet_plus_card_over_rejected()
    {
        var alloc = Allocate(
            49_500,
            [new Tender(PaymentMethod.Wallet, 49_000, "m"), new Tender(PaymentMethod.CardReader, 5_000)],
            walletBal: 100_000);
        Assert.False(alloc.IsValid);
        Assert.Equal(0, alloc.ChangeToman);
    }

    [Fact]
    public void e7_m05_allocate_wallet_only_above_rounded_rejected()
    {
        var alloc = Allocate(
            49_500,
            [new Tender(PaymentMethod.Wallet, 55_000, "m")],
            walletBal: 100_000);
        Assert.False(alloc.IsValid);
    }

    [Fact]
    public void e15b_m05_allocate_q1_mixed_wallet_exact_cash_absorbs_uplift_lane1_ba1()
    {
        // Lane 1 BA-1: Mixed wallet budget is exact; cash absorbs rounding uplift (O34).
        // Old Q1 "wallet covers 100% + cash" no longer applies when BalanceOnly rounding is gone.
        var alloc = Allocate(
            49_500,
            [new Tender(PaymentMethod.Wallet, 50_000, "m"), new Tender(PaymentMethod.Cash, 5_000)],
            walletBal: 100_000);
        Assert.True(alloc.IsValid);
        Assert.Equal(50_000, alloc.PayableToman);
        Assert.Equal(49_500, alloc.Tenders.Single(t => t.Method == PaymentMethod.Wallet).AmountToman);
        Assert.Equal(500, alloc.Tenders.Single(t => t.Method == PaymentMethod.Cash).AmountToman);
        Assert.Equal(4_500, alloc.ChangeToman);
    }

    [Fact]
    public void e1_m06_allocate_all_cash_over_trims_tender_result()
    {
        var alloc = Allocate(12_345, [new Tender(PaymentMethod.Cash, 20_000)]);
        Assert.True(alloc.IsValid);
        Assert.Equal(15_000, alloc.PayableToman);
        Assert.Equal(5_000, alloc.ChangeToman);
        Assert.Equal(15_000, alloc.Tenders.Single(t => t.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public void e8_po3_wallet_lift_gone_over_tender_rejected_lane1_ac1()
    {
        // Lane 1 AC-1: BalanceOnly stays exact — tender above exact is over-tender reject (no PO-3 lift).
        var alloc = Allocate(
            12_345,
            [new Tender(PaymentMethod.Wallet, 14_000, "m")],
            walletBal: 100_000);
        Assert.False(alloc.IsValid);
        Assert.Equal(12_345, alloc.PayableToman);
        Assert.Equal(0, alloc.LiftedTenderToman);
        Assert.Equal(0, alloc.ChangeToman);
    }
}
