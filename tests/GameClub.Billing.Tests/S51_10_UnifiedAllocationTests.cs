using GameClub.Billing;

namespace GameClub.Billing.Tests;

/// <summary>S51-10 unified Allocate/Collect (E1–E28 outcomes + M-20..M-29 killers).</summary>
public class S51_10_UnifiedAllocationTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;
    private static readonly DateTimeOffset Issued = T.At(2026, 6, 3, 15, 0);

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

    private static PayableLine[] Line(long net, bool pc = false)
        => [new PayableLine(pc ? "pc" : "x", pc, true, net)];

    private static InvoiceRequest Req(long net, RoundingPolicy? legacy = null)
        => new(
            [new TimeChargeLine("t", net, null, null, null)],
            [],
            [],
            null,
            null,
            DiscountPolicy.Default,
            legacy ?? RoundingPolicy.Off,
            Issued);

    private static InvoiceRequest ReqPc(long net)
        => new(
            [new TimeChargeLine("pc", net, CafeFixture.ExampleNormal, null, null)],
            [],
            [],
            null,
            null,
            DiscountPolicy.Default,
            RoundingPolicy.Off,
            Issued);

    private static AllocationResult Pay(
        long net,
        Tender[] tenders,
        PaymentRoundingPolicy? policy = null,
        long walletBal = 1_000_000,
        DebtPolicy? debt = null,
        bool pcLine = false,
        WalletPocket? pcPocket = null)
    {
        var lines = Line(net, pcLine);
        return PaymentAllocator.Allocate(
            lines,
            tenders,
            policy ?? PDef,
            [new MemberWallet("m", walletBal, 0)],
            debt,
            pcPocket);
    }

    [Fact]
    public void e1_e2_e3_counter_only()
    {
        var e1 = Pay(49_500, [new Tender(PaymentMethod.Cash, 50_000)]);
        Assert.True(e1.IsValid);
        Assert.Equal(50_000, e1.PayableToman);
        Assert.Equal(500, e1.RoundingToman);
        Assert.Equal(0, e1.ShortRemainderToman);
        Assert.Equal(0, e1.LiftedTenderToman);

        var e2 = Pay(3_000, [new Tender(PaymentMethod.Cash, 5_000)]);
        Assert.Equal(5_000, e2.PayableToman);

        var e3 = Pay(3_000, [new Tender(PaymentMethod.CardReader, 5_000)], With(applyWallet: false));
        Assert.Equal(5_000, e3.PayableToman);
    }

    [Fact]
    public void e4_e5_full_wallet_rounds_m21()
    {
        var e4 = Pay(49_500, [new Tender(PaymentMethod.Wallet, 50_000, "m")], walletBal: 100_000);
        Assert.True(e4.IsValid);
        Assert.Equal(50_000, e4.PayableToman);
        Assert.Equal(50_000, e4.BalanceAppliedToman);
        Assert.Equal(500, e4.RoundingToman);
        Assert.Equal(0, e4.LiftedTenderToman);

        var e5 = Pay(91_667, [new Tender(PaymentMethod.Wallet, 95_000, "m")], walletBal: 100_000);
        Assert.True(e5.IsValid);
        Assert.Equal(95_000, e5.PayableToman);
        Assert.Equal(95_000, e5.BalanceAppliedToman);
    }

    [Fact]
    public void e6_pc_balance_follows_wallet_round()
    {
        var e6 = Pay(
            49_500,
            [new Tender(PaymentMethod.PcBalance, 50_000)],
            pcLine: true,
            pcPocket: new WalletPocket(100_000, 0));
        Assert.True(e6.IsValid);
        Assert.Equal(50_000, e6.PayableToman);
        Assert.Equal(50_000, e6.BalanceAppliedToman);
    }

    [Fact]
    public void e7_e14_balance_threshold_and_apply_wallet()
    {
        Assert.Equal(4_999, Pay(4_999, [new Tender(PaymentMethod.Wallet, 4_999, "m")]).PayableToman);
        Assert.Equal(
            4_999,
            Pay(4_999, [new Tender(PaymentMethod.PcBalance, 4_999)], pcLine: true, pcPocket: new WalletPocket(4_999, 0)).PayableToman);

        var e9 = Pay(5_000, [new Tender(PaymentMethod.Wallet, 10_000, "m")], With(step: 10_000, walletMin: 5_000));
        Assert.Equal(10_000, e9.PayableToman);

        Assert.Equal(10_000, Pay(5_001, [new Tender(PaymentMethod.Wallet, 10_000, "m")]).PayableToman);
        Assert.Equal(6_000, Pay(6_000, [new Tender(PaymentMethod.Wallet, 6_000, "m")], With(walletMin: 10_000)).PayableToman);
        Assert.Equal(5_000, Pay(4_000, [new Tender(PaymentMethod.Wallet, 5_000, "m")], With(walletMin: 3_000)).PayableToman);

        Assert.Equal(
            49_500,
            Pay(49_500, [new Tender(PaymentMethod.Wallet, 49_500, "m")], With(applyWallet: false)).PayableToman);
        Assert.Equal(
            49_500,
            Pay(49_500, [new Tender(PaymentMethod.PcBalance, 49_500)], With(applyWallet: false), pcLine: true, pcPocket: new WalletPocket(49_500, 0)).PayableToman);
    }

    [Fact]
    public void e15_e16_mixed_whole_bill_once_m20()
    {
        var e15 = Pay(
            149_850,
            [new Tender(PaymentMethod.Wallet, 50_001, "m"), new Tender(PaymentMethod.Cash, 99_999)],
            walletBal: 50_001);
        Assert.True(e15.IsValid, string.Join(";", e15.Errors.Select(e => e.Message)));
        Assert.Equal(150_000, e15.PayableToman);
        Assert.Equal(150, e15.RoundingToman);
        Assert.Equal(50_001, e15.BalanceAppliedToman);

        var e16 = Pay(
            12_000,
            [new Tender(PaymentMethod.Wallet, 1_000, "m"), new Tender(PaymentMethod.Cash, 14_000)],
            With(applyWallet: false),
            walletBal: 1_000);
        Assert.True(e16.IsValid);
        Assert.Equal(15_000, e16.PayableToman);
        Assert.Equal(3_000, e16.RoundingToman);
    }

    [Fact]
    public void e17_e21_mixed_under_threshold()
    {
        Assert.Equal(
            3_000,
            Pay(3_000, [new Tender(PaymentMethod.Wallet, 1_000, "m"), new Tender(PaymentMethod.Cash, 2_000)], walletBal: 1_000).PayableToman);
        Assert.Equal(
            4_000,
            Pay(4_000, [new Tender(PaymentMethod.Wallet, 1_000, "m"), new Tender(PaymentMethod.Cash, 3_000)], walletBal: 1_000).PayableToman);
        Assert.Equal(
            4_999,
            Pay(4_999, [new Tender(PaymentMethod.Wallet, 1_000, "m"), new Tender(PaymentMethod.Cash, 3_999)], With(applyWallet: false), walletBal: 1_000).PayableToman);

        var e20 = Pay(
            5_000,
            [new Tender(PaymentMethod.Wallet, 1_000, "m"), new Tender(PaymentMethod.Cash, 9_000)],
            With(step: 10_000, walletMin: 5_000),
            walletBal: 1_000);
        Assert.Equal(10_000, e20.PayableToman);

        var e21 = Pay(
            6_000,
            [new Tender(PaymentMethod.PcBalance, 2_000), new Tender(PaymentMethod.Cash, 4_000)],
            With(walletMin: 10_000),
            pcLine: true,
            pcPocket: new WalletPocket(2_000, 0));
        Assert.Equal(6_000, e21.PayableToman);
        Assert.Equal(0, e21.RoundingToman);
    }

    [Fact]
    public void e22_e23_po3_wallet_only_lift_m23()
    {
        var e22 = Pay(49_500, [new Tender(PaymentMethod.Wallet, 49_500, "m")], walletBal: 100_000);
        Assert.True(e22.IsValid, string.Join(";", e22.Errors.Select(e => e.Message)));
        Assert.Equal(50_000, e22.PayableToman);
        Assert.Equal(50_000, e22.BalanceAppliedToman);
        Assert.Equal(50_000, e22.LiftedTenderToman);
        Assert.Equal(0, e22.ShortRemainderToman);

        var e23 = Pay(12_345, [new Tender(PaymentMethod.Wallet, 14_000, "m")], walletBal: 100_000);
        Assert.True(e23.IsValid);
        Assert.Equal(15_000, e23.PayableToman);
        Assert.Equal(15_000, e23.BalanceAppliedToman);
        Assert.Equal(15_000, e23.LiftedTenderToman);
    }

    [Fact]
    public void e24_tender_below_raw_not_lifted_m24()
    {
        var e24 = Pay(49_500, [new Tender(PaymentMethod.Wallet, 49_499, "m")], walletBal: 100_000);
        Assert.False(e24.IsValid);
        Assert.Equal(0, e24.LiftedTenderToman);
        Assert.Equal(0, e24.ShortRemainderToman);
        Assert.Equal(50_000, e24.PayableToman);
        Assert.Equal(500, e24.RoundingToman);
    }

    [Fact]
    public void e25_short_balance_draws_full_spendable_m26_b2()
    {
        // tender in PO-3 band; S=49_700 < 50_000 → draw full S (not min(tender,S))
        var withTenderAtRaw = Pay(
            49_500,
            [new Tender(PaymentMethod.Wallet, 49_500, "m")],
            walletBal: 49_700,
            debt: DebtPolicy.None);
        Assert.False(withTenderAtRaw.IsValid);
        Assert.Equal(49_700, withTenderAtRaw.BalanceAppliedToman);
        Assert.Equal(300, withTenderAtRaw.ShortRemainderToman);
        Assert.Equal(50_000, withTenderAtRaw.PayableToman);

        var withTenderAbove = Pay(
            49_500,
            [new Tender(PaymentMethod.Wallet, 50_000, "m")],
            walletBal: 49_700,
            debt: DebtPolicy.None);
        Assert.False(withTenderAbove.IsValid);
        Assert.Equal(49_700, withTenderAbove.BalanceAppliedToman);
        Assert.Equal(300, withTenderAbove.ShortRemainderToman);
    }

    [Fact]
    public void e26_e27_e28_disabled_zero_directions()
    {
        Assert.Equal(49_500, Pay(49_500, [new Tender(PaymentMethod.Cash, 49_500)], PaymentRoundingPolicy.Off).PayableToman);
        Assert.Equal(0, Pay(0, [new Tender(PaymentMethod.Cash, 0)]).PayableToman);

        var nearest = Pay(47_500, [new Tender(PaymentMethod.Cash, 50_000)], With(dir: RoundingDirection.Nearest));
        Assert.Equal(50_000, nearest.PayableToman);
        var down = Pay(49_500, [new Tender(PaymentMethod.Cash, 45_000)], With(dir: RoundingDirection.Down));
        Assert.Equal(45_000, down.PayableToman);
    }

    [Fact]
    public void m22_down_caps_wallet_draw_at_rounded_payable()
    {
        var a = Pay(
            49_500,
            [new Tender(PaymentMethod.Wallet, 49_500, "m")],
            With(dir: RoundingDirection.Down),
            walletBal: 100_000);
        Assert.True(a.IsValid);
        Assert.Equal(45_000, a.PayableToman);
        Assert.Equal(45_000, a.BalanceAppliedToman);
        Assert.True(a.BalanceAppliedToman <= a.PayableToman);
    }

    [Fact]
    public void m25_pc_balance_only_does_not_po3_lift_q6()
    {
        var a = Pay(
            49_500,
            [new Tender(PaymentMethod.PcBalance, 49_500)],
            pcLine: true,
            pcPocket: new WalletPocket(100_000, 0));
        Assert.False(a.IsValid);
        Assert.Equal(0, a.LiftedTenderToman);
        Assert.Equal(50_000, a.PayableToman);
        Assert.Equal(49_500, a.BalanceAppliedToman);
    }

    [Fact]
    public void m27_q8_debt_room_enables_lift()
    {
        var a = Pay(
            49_500,
            [new Tender(PaymentMethod.Wallet, 49_500, "m")],
            walletBal: 49_700,
            debt: DebtPolicy.Limited(1_000));
        Assert.True(a.IsValid, string.Join(";", a.Errors.Select(e => e.Message)));
        Assert.Equal(50_000, a.LiftedTenderToman);
        Assert.Equal(0, a.ShortRemainderToman);
        Assert.Equal(50_000, a.BalanceAppliedToman);
    }

    [Fact]
    public void m28_rejected_carries_rounded_payable_c9()
    {
        var a = Pay(49_500, [new Tender(PaymentMethod.Cash, 40_000)]);
        Assert.False(a.IsValid);
        Assert.Equal(50_000, a.PayableToman);
        Assert.Equal(500, a.RoundingToman);
    }

    [Fact]
    public void m29_unified_collect_propagates_payable_when_invalid()
    {
        var (invoice, alloc) = InvoiceCalculator.Collect(
            Req(49_500),
            [new Tender(PaymentMethod.Cash, 40_000)],
            PDef);
        Assert.False(alloc.IsValid);
        Assert.Equal(50_000, alloc.PayableToman);
        Assert.Equal(500, alloc.RoundingToman);
        Assert.Equal(50_000, invoice.PayableToman);
        Assert.Equal(500, invoice.RoundingToman);
        Assert.Contains(invoice.Lines, l => l.Kind == InvoiceLineKind.Rounding && l.AmountToman == 500);
    }

    [Fact]
    public void e15_collect_valid_mixed()
    {
        var (invoice, alloc) = InvoiceCalculator.Collect(
            Req(149_850),
            [new Tender(PaymentMethod.Wallet, 50_001, "m"), new Tender(PaymentMethod.Cash, 99_999)],
            PDef,
            [new MemberWallet("m", 50_001, 0)]);
        Assert.True(alloc.IsValid);
        Assert.Equal(150_000, invoice.PayableToman);
        Assert.Equal(150, invoice.RoundingToman);
    }

    [Fact]
    public void wallet_plus_pc_balance_no_counter_does_not_lift_q6()
    {
        var lines = new[]
        {
            new PayableLine("pc", true, true, 30_000),
            new PayableLine("other", false, true, 19_500),
        };
        var a = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.PcBalance, 30_000), new Tender(PaymentMethod.Wallet, 19_500, "m")],
            PDef,
            [new MemberWallet("m", 100_000, 0)],
            DebtPolicy.None,
            new WalletPocket(100_000, 0));
        Assert.Equal(0, a.LiftedTenderToman);
        // 49_500 → 50_000 rounded; without lift, balance may be short of payable
        Assert.Equal(50_000, a.PayableToman);
    }

    [Fact]
    public void b1_pc_balance_never_pays_buffet_with_cash_covering_rest()
    {
        var lines = new[]
        {
            new PayableLine("pc-normal", true, true, 30_000),
            new PayableLine("buffet", false, false, 70_000),
        };
        var a = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.PcBalance, 50_000), new Tender(PaymentMethod.Cash, 70_000)],
            PaymentRoundingPolicy.Off,
            wallets: null,
            walletDebt: null,
            pcBalance: new WalletPocket(100_000, 0));
        Assert.True(a.IsValid, string.Join(";", a.Errors.Select(e => e.Message)));
        var pcTender = a.Tenders.Single(t => t.Method == PaymentMethod.PcBalance);
        Assert.Equal(30_000, pcTender.AmountToman);
        Assert.Equal(30_000, a.BalanceAppliedToman);
        Assert.Equal(100_000, a.PayableToman);
    }

    [Fact]
    public void b1_pc_balance_alone_cannot_cover_buffet_remainder()
    {
        var lines = new[]
        {
            new PayableLine("pc-normal", true, true, 30_000),
            new PayableLine("buffet", false, false, 70_000),
        };
        var a = PaymentAllocator.Allocate(
            lines,
            [new Tender(PaymentMethod.PcBalance, 100_000)],
            PaymentRoundingPolicy.Off,
            wallets: null,
            walletDebt: null,
            pcBalance: new WalletPocket(100_000, 0));
        Assert.False(a.IsValid);
        var pcTender = a.Tenders.Single(t => t.Method == PaymentMethod.PcBalance);
        Assert.Equal(30_000, pcTender.AmountToman);
        Assert.True(pcTender.AmountToman < 100_000);
    }

    [Fact]
    public void b2_wallet_debt_never_covers_pc_lines_cash_covers_pc()
    {
        var a = PaymentAllocator.Allocate(
            [
                new PayableLine("pc-normal", true, true, 30_000),
                new PayableLine("ps5", false, true, 30_000),
            ],
            [new Tender(PaymentMethod.Wallet, 60_000, "m"), new Tender(PaymentMethod.Cash, 30_000)],
            PaymentRoundingPolicy.Off,
            [new MemberWallet("m", 0, 0)],
            DebtPolicy.Unlimited);
        Assert.True(a.IsValid, string.Join(";", a.Errors.Select(e => e.Message)));
        Assert.Equal(30_000, a.Tenders.Single(t => t.Method == PaymentMethod.Wallet).AmountToman);
        Assert.Equal(-30_000, a.RemainingWallets.Single().BalanceToman);
        Assert.Equal(0, a.Shares.Where(s => s.LineIndex == 0).Sum(s => s.AmountToman));
        Assert.Equal(30_000, a.Shares.Where(s => s.LineIndex == 1).Sum(s => s.AmountToman));
    }

    [Fact]
    public void b2_wallet_debt_alone_cannot_cover_pc_only_line()
    {
        var a = PaymentAllocator.Allocate(
            [new PayableLine("pc-normal", true, true, 30_000)],
            [new Tender(PaymentMethod.Wallet, 30_000, "m")],
            PaymentRoundingPolicy.Off,
            [new MemberWallet("m", 0, 0)],
            DebtPolicy.Unlimited);
        Assert.False(a.IsValid);
        Assert.Equal(0, a.BalanceAppliedToman);
        Assert.Equal(0, a.Tenders.Single(t => t.Method == PaymentMethod.Wallet).AmountToman);
    }
}
