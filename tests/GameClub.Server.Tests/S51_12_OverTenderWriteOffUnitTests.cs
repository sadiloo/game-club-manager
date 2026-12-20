using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

/// <summary>S51-12/15 unit killers M-09..M-14 (composer matrix, recording, ValidatePayments).</summary>
public sealed class S51_12_OverTenderWriteOffUnitTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;
    private static readonly PaymentRoundingPolicy PDefNoWallet =
        PDef with { ApplyToWallet = false };
    private static readonly BranchRatesSnapshot Rates =
        new(PilotSeed.CreateCard(), PilotSeed.CounterRounding);

    private static BranchMemberSettingsEntity Settings(bool applyDiscountsToPc = false)
        => new()
        {
            GraceMinuteEnabled = false,
            ApplyDiscountsToPc = applyDiscountsToPc,
            LevelLadderJson = MemberSettingsMapper.SerializeLadder(LevelLadder.Default),
            // ADJ-2: branch default Cap=0 means no write-off; legacy full write-off needs a high cap.
            PcOvershootWriteOffEnabled = true,
            PcOvershootWriteOffCapToman = 1_000_000_000,
        };

    private static CustomerMemberEntity Member(Guid id, long realToman, long lifetimePlayMinutes = 0)
        => new()
        {
            CustomerId = id,
            RealToman = realToman,
            BasisRealToman = realToman,
            LifetimePlayMinutes = lifetimePlayMinutes,
        };

    /// <summary>PC overshoot: gross 100_000 (50 min @ 120k/h), balance 50_000, O17 → disc 5_555 / wo 44_445.</summary>
    private static SessionCharge O17Gross100kCharge()
    {
        var start = TehranTime.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(50);
        return new SessionCharge(
            "s-o17",
            [
                new PricedSlice(
                    "a",
                    "PC-1",
                    PilotSeed.PcNormalGroupId,
                    PlayMode.Online,
                    1,
                    start,
                    end,
                    50 * 60,
                    50,
                    120_000,
                    RateSource.BaseTariff,
                    null,
                    100_000),
            ],
            50 * 60,
            50,
            100_000);
    }

    private static MemberBillResult ComputeO17WriteOff(
        Guid customerId,
        IReadOnlyList<Tender>? tenders,
        IReadOnlyList<OpenSaleLineEntity>? saleLines = null)
        => MemberBillComposer.Compute(
            O17Gross100kCharge(),
            Rates,
            saleLines ?? [],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 50).UtcDateTime,
            customerId,
            Member(customerId, realToman: 50_000, lifetimePlayMinutes: 6_000),
            Settings(applyDiscountsToPc: true),
            StationKind.Pc,
            PDef,
            previewTenders: tenders);

    private static OpenSaleLineEntity ServiceLine(long amountToman)
        => new()
        {
            CatalogItemId = CatalogSeed.CustomServiceId,
            Kind = SaleLineKind.Service,
            Quantity = 1,
            UnitPriceToman = amountToman,
            LineTotalToman = amountToman,
            CatalogItem = new CatalogItemEntity
            {
                Id = CatalogSeed.CustomServiceId,
                CategoryId = CatalogSeed.ServicesCategoryId,
                Name = "svc",
                Kind = CatalogProductKind.ServiceCustom,
                UnitPriceToman = 0,
            },
        };

    /// <summary>PC overshoot: gross 2_000, wallet 500 → write-off 1_500; +15_000 service = 15_500 exact.</summary>
    private static SessionCharge OvershootCharge()
    {
        var start = TehranTime.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(1);
        return new SessionCharge(
            "s-wo",
            [
                new PricedSlice(
                    "a",
                    "PC-1",
                    PilotSeed.PcNormalGroupId,
                    PlayMode.Online,
                    1,
                    start,
                    end,
                    60,
                    1,
                    120_000,
                    RateSource.BaseTariff,
                    null,
                    2_000),
            ],
            60,
            1,
            2_000);
    }

    private static MemberBillResult ComputeWriteOff(
        Guid customerId,
        PaymentRoundingPolicy policy,
        IReadOnlyList<Tender>? tenders,
        long memberBalance = 500)
        => MemberBillComposer.Compute(
            OvershootCharge(),
            Rates,
            [ServiceLine(15_000)],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 1).UtcDateTime,
            customerId,
            Member(customerId, memberBalance),
            Settings(),
            StationKind.Pc,
            policy,
            previewTenders: tenders);

    private static OperatorBillService CreateBillServiceForValidate()
        => (OperatorBillService)System.Runtime.CompilerServices.RuntimeHelpers
            .GetUninitializedObject(typeof(OperatorBillService));

    /// <summary>
    /// Lane 1 BA-2 A + high-cap full write-off: discount on post-write-off collectible gross
    /// (50_000 × 10% = 5_000 → net 45_000). Composer must not double-apply level on collect.
    /// </summary>
    [Fact]
    public void e16_c11_o17_writeoff_wallet_and_mixed_tenders_ba2_no_double_discount()
    {
        var customerId = Guid.Parse("a51a0016-0000-0000-0000-000000000016");
        var empty = ComputeO17WriteOff(customerId, tenders: null);
        Assert.Contains(empty.InvoicePreview.Lines, l => l.Kind == InvoiceLineKind.WriteOff);
        Assert.Equal(45_000, empty.CollectibleToman);
        Assert.Equal(5_000, empty.DiscountToman);
        Assert.Equal(50_000, empty.PlaySettlement!.WriteOffToman);
        Assert.Equal(
            100_000,
            empty.CollectibleToman + empty.DiscountToman + empty.PlaySettlement.WriteOffToman);

        var walletOnly = ComputeO17WriteOff(
            customerId,
            [new Tender(PaymentMethod.Wallet, 45_000, customerId.ToString())]);
        Assert.Equal(45_000, walletOnly.CollectibleToman);
        Assert.Equal(5_000, walletOnly.DiscountToman);
        Assert.Equal(50_000, walletOnly.PlaySettlement!.WriteOffToman);
        Assert.Equal(0, walletOnly.Allocation!.ChangeToman);
        Assert.Equal(
            100_000,
            walletOnly.CollectibleToman + walletOnly.DiscountToman + walletOnly.PlaySettlement.WriteOffToman);

        var mixedExact = ComputeO17WriteOff(
            customerId,
            [
                new Tender(PaymentMethod.Wallet, 30_000, customerId.ToString()),
                new Tender(PaymentMethod.Cash, 15_000),
            ]);
        Assert.Equal(45_000, mixedExact.CollectibleToman);
        Assert.Equal(5_000, mixedExact.DiscountToman);
        Assert.Equal(0, mixedExact.Allocation!.ChangeToman);

        var mixedOver = ComputeO17WriteOff(
            customerId,
            [
                new Tender(PaymentMethod.Wallet, 30_000, customerId.ToString()),
                new Tender(PaymentMethod.Cash, 20_000),
            ]);
        Assert.Equal(45_000, mixedOver.CollectibleToman);
        Assert.Equal(5_000, mixedOver.DiscountToman);
        Assert.Equal(5_000, mixedOver.Allocation!.ChangeToman);

        // Buffet add-on stays payable on top; PC slice still not double-discounted.
        var withBuffet = ComputeO17WriteOff(
            customerId,
            [
                new Tender(PaymentMethod.Wallet, 45_000, customerId.ToString()),
                new Tender(PaymentMethod.Cash, 15_000),
            ],
            saleLines: [ServiceLine(15_000)]);
        Assert.Equal(60_000, withBuffet.CollectibleToman);
        Assert.Equal(5_000, withBuffet.DiscountToman);
        Assert.Equal(50_000, withBuffet.PlaySettlement!.WriteOffToman);
    }

    [Fact]
    public void e10_m09_writeoff_all_cash_apply_to_wallet_rounds_to_20000()
    {
        var customerId = Guid.Parse("a51a0009-0000-0000-0000-000000000009");
        var result = ComputeWriteOff(
            customerId,
            PDef,
            [new Tender(PaymentMethod.Cash, 20_000)]);
        Assert.Contains(result.InvoicePreview.Lines, l => l.Kind == InvoiceLineKind.WriteOff);
        Assert.Equal(20_000, result.CollectibleToman);
        Assert.Equal(4_500, result.RoundingToman);
    }

    [Fact]
    public void e10b_m12_writeoff_empty_tenders_stays_exact_15500()
    {
        var customerId = Guid.Parse("a51a0012-0000-0000-0000-000000000012");
        var result = ComputeWriteOff(customerId, PDef, tenders: null);
        Assert.Equal(15_500, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void e12_m10_writeoff_mixed_wallet_cash_stays_exact()
    {
        var customerId = Guid.Parse("a51a0010-0000-0000-0000-000000000010");
        var result = ComputeWriteOff(
            customerId,
            PDef,
            [
                new Tender(PaymentMethod.Wallet, 500, customerId.ToString()),
                new Tender(PaymentMethod.Cash, 15_000),
            ],
            memberBalance: 500);
        Assert.Equal(15_500, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void e12b_m10_writeoff_wallet_only_stays_exact_q4()
    {
        // Shared wallet: balance 500 → PC write-off; wallet-only tender 500 keeps exact (Q4).
        var customerId = Guid.Parse("a51a0010-0000-0000-0000-00000000001b");
        var result = MemberBillComposer.Compute(
            OvershootCharge(),
            Rates,
            [],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 1).UtcDateTime,
            customerId,
            Member(customerId, 500),
            Settings(),
            StationKind.Pc,
            PDef,
            previewTenders: [new Tender(PaymentMethod.Wallet, 500, customerId.ToString())]);
        Assert.Contains(result.InvoicePreview.Lines, l => l.Kind == InvoiceLineKind.WriteOff);
        Assert.Equal(500, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void e14_m11_writeoff_all_cash_apply_to_wallet_false_stays_exact()
    {
        var customerId = Guid.Parse("a51a0011-0000-0000-0000-000000000011");
        var result = ComputeWriteOff(
            customerId,
            PDefNoWallet,
            [new Tender(PaymentMethod.Cash, 15_500)]);
        Assert.Equal(15_500, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void e1_m13_build_payment_lines_walkin_cash_over_effective_15000()
    {
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [new OperatorBillService.PaymentInput("Cash", 20_000, null, null)],
            allocation: null,
            customerId: null,
            collectibleToman: 15_000);
        Assert.Single(lines);
        Assert.Equal(PaymentMethod.Cash, lines[0].Method);
        Assert.Equal(15_000, lines[0].AmountToman);
    }

    [Fact]
    public void e2_m13_build_payment_lines_member_alloc_effective_cash_1000()
    {
        var customerId = Guid.Parse("a51a0013-0000-0000-0000-000000000013");
        var alloc = new AllocationResult(
            IsValid: true,
            ExactNetToman: 49_500,
            BalanceAppliedToman: 49_000,
            CounterExactToman: 1_000,
            RoundingToman: 500,
            PayableToman: 50_000,
            CounterRemainderByLine: [1_000],
            Shares: [],
            Tenders:
            [
                new TenderResult(0, PaymentMethod.Wallet, 49_000, customerId.ToString(), 0, 49_000, true),
                new TenderResult(1, PaymentMethod.Cash, 1_000, null, 0, 0, true),
            ],
            Errors: [],
            RemainingWallets: [],
            ShortRemainderToman: 0,
            LiftedTenderToman: 0,
            ChangeToman: 4_000);
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [
                new OperatorBillService.PaymentInput("Wallet", 49_000, null, null),
                new OperatorBillService.PaymentInput("Cash", 5_000, null, null),
            ],
            alloc,
            customerId,
            collectibleToman: 50_000);
        Assert.Equal(2, lines.Count);
        Assert.Equal(49_000, lines.Single(l => l.Method == PaymentMethod.Wallet).AmountToman);
        Assert.Equal(1_000, lines.Single(l => l.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public void e2_m14_validate_payments_accepts_mixed_cash_over_with_change()
    {
        var customerId = Guid.Parse("a51a0014-0000-0000-0000-000000000014");
        var alloc = new AllocationResult(
            IsValid: true,
            ExactNetToman: 49_500,
            BalanceAppliedToman: 49_000,
            CounterExactToman: 1_000,
            RoundingToman: 500,
            PayableToman: 50_000,
            CounterRemainderByLine: [1_000],
            Shares: [],
            Tenders:
            [
                new TenderResult(0, PaymentMethod.Wallet, 49_000, customerId.ToString(), 0, 49_000, true),
                new TenderResult(1, PaymentMethod.Cash, 1_000, null, 0, 0, true),
            ],
            Errors: [],
            RemainingWallets: [],
            ChangeToman: 4_000);
        var detail = new MemberBillResult(
            UnroundedPayableToman: 49_500,
            RoundingToman: 500,
            CollectibleToman: 50_000,
            SurchargeToman: 0,
            TimeGrossToman: 49_500,
            BuffetGrossToman: 0,
            ServicesGrossToman: 0,
            DiscountToman: 0,
            BilledToUtc: DateTime.UtcNow,
            InvoicePreview: new Invoice([], 49_500, 0, 0, 0, 49_500, 500, 50_000, null),
            Allocation: alloc,
            PlaySettlement: null,
            PricingUsed: null);
        var bills = CreateBillServiceForValidate();
        bills.ValidatePayments(
            50_000,
            [
                new OperatorBillService.PaymentInput("Wallet", 49_000, null, null),
                new OperatorBillService.PaymentInput("Cash", 5_000, null, null),
            ],
            detail,
            customerId);
    }

    [Fact]
    public void resolve_change_toman_from_allocation_and_split()
    {
        var alloc = new AllocationResult(
            true, 15_000, 0, 15_000, 0, 15_000, [], [], [], [], [], ChangeToman: 5_000);
        Assert.Equal(5_000, OperatorBillService.ResolveChangeToman(alloc, 15_000, [
            new OperatorBillService.PaymentInput("Cash", 20_000, null, null),
        ], null));

        Assert.Equal(5_000, OperatorBillService.ResolveChangeToman(null, 15_000, [
            new OperatorBillService.PaymentInput("Cash", 20_000, null, null),
        ], null));

        // QA FU-2: invalid/zero-change allocation must short-circuit to 0 (never PaymentSplitter.Split).
        var invalidAlloc = new AllocationResult(
            false, 15_000, 0, 15_000, 0, 15_000, [], [], [], [], [], ChangeToman: 0);
        Assert.Equal(0, OperatorBillService.ResolveChangeToman(invalidAlloc, 15_000, [
            new OperatorBillService.PaymentInput("Cash", 20_000, null, null),
        ], null));
    }
}
