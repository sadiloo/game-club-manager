using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;

namespace GameClub.Server.Tests;

/// <summary>S51-11 unit killers M-06..M-09, M-12 (MemberBillComposer).</summary>
public sealed class S51_11_MemberBillComposerUnitTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;
    private static readonly BranchRatesSnapshot RatesWithLegacyRounding =
        new(PilotSeed.CreateCard(), PilotSeed.CounterRounding);

    private static BranchMemberSettingsEntity Settings(bool grace = false, long? debtFloor = null)
        => new()
        {
            GraceMinuteEnabled = grace,
            WalletDebtFloorToman = debtFloor,
            ApplyDiscountsToPc = false,
            // ADJ-2: Cap=0 disables write-off; keep legacy full write-off for overshoot cases.
            PcOvershootWriteOffEnabled = true,
            PcOvershootWriteOffCapToman = 1_000_000_000,
        };

    private static CustomerMemberEntity Member(Guid id, long realToman)
        => new() { CustomerId = id, RealToman = realToman, BasisRealToman = realToman };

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
                Name = "سفارشی",
                Kind = CatalogProductKind.ServiceCustom,
                UnitPriceToman = 0,
            },
        };

    private static SessionCharge ConsoleCharge(long amountToman, long minutes = 50)
    {
        var start = TehranTime.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(minutes);
        return new SessionCharge(
            "s-console",
            [
                new PricedSlice(
                    "a",
                    "PS5-1",
                    GameTimerReference.Ps5GroupId,
                    PlayMode.Offline,
                    1,
                    start,
                    end,
                    minutes * 60,
                    minutes,
                    110_000,
                    RateSource.BaseTariff,
                    null,
                    amountToman),
            ],
            minutes * 60,
            minutes,
            amountToman);
    }

    private static SessionCharge PcCharge(long amountToman, long minutes)
    {
        var start = TehranTime.At(2026, 6, 3, 14, 0);
        var end = start.AddMinutes(minutes);
        return new SessionCharge(
            "s-pc",
            [
                new PricedSlice(
                    "a",
                    "PC-1",
                    PilotSeed.PcNormalGroupId,
                    PlayMode.Online,
                    1,
                    start,
                    end,
                    minutes * 60,
                    minutes,
                    PilotSeed.PcNormalHourly,
                    RateSource.BaseTariff,
                    null,
                    amountToman),
            ],
            minutes * 60,
            minutes,
            amountToman);
    }

    [Fact]
    public void m06_pc_member_no_tender_raw_17k_stays_exact_lane1_ac1()
    {
        var customerId = Guid.Parse("dddddddd-0000-0000-0000-000000000006");
        var result = MemberBillComposer.Compute(
            PcCharge(17_000, 13),
            RatesWithLegacyRounding,
            [],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 13).UtcDateTime,
            customerId,
            Member(customerId, 100_000),
            Settings(grace: false),
            StationKind.Pc,
            PDef,
            previewTenders: null);
        Assert.Equal(17_000, result.UnroundedPayableToman);
        Assert.Equal(17_000, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void m07_mixed_w50001_cash99999_raw_149850_collectible_150000()
    {
        var customerId = Guid.Parse("eeeeeeee-0000-0000-0000-000000000007");
        var tenders = new Tender[]
        {
            new(PaymentMethod.Wallet, 50_001, customerId.ToString()),
            new(PaymentMethod.Cash, 99_999),
        };
        var result = MemberBillComposer.Compute(
            ConsoleCharge(149_850),
            RatesWithLegacyRounding,
            [],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 50).UtcDateTime,
            customerId,
            Member(customerId, 50_001),
            Settings(),
            StationKind.Console,
            PDef,
            previewTenders: tenders);
        Assert.Equal(149_850, result.UnroundedPayableToman);
        Assert.Equal(150_000, result.CollectibleToman);
        Assert.Equal(150, result.RoundingToman);
        Assert.NotNull(result.Allocation);
        Assert.True(result.Allocation!.IsValid);
    }

    [Fact]
    public void m08_empty_tenders_payment_rounding_off_ignores_legacy_rates_rounding()
    {
        var result = MemberBillComposer.Compute(
            ConsoleCharge(91_667),
            RatesWithLegacyRounding,
            [],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 50).UtcDateTime,
            customerId: null,
            member: null,
            Settings(),
            StationKind.Console,
            PaymentRoundingPolicy.Off,
            previewTenders: null);
        Assert.Equal(91_667, result.UnroundedPayableToman);
        Assert.Equal(91_667, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void m09_compute_buffet_only_never_rounds_lane1_ac3()
    {
        var customerId = Guid.Parse("ffffffff-0000-0000-0000-000000000009");
        var policy = new PaymentRoundingPolicy(
            true,
            5_000,
            RoundingDirection.Up,
            ApplyToWallet: true,
            WalletMinBillToman: 5_000,
            AllowWalletShortBalanceDebt: true);
        var tenders = new Tender[]
        {
            new(PaymentMethod.Wallet, 1_000, customerId.ToString()),
            new(PaymentMethod.Cash, 14_000),
        };
        var result = MemberBillComposer.ComputeBuffetOnly(
            [ServiceLine(12_000)],
            RatesWithLegacyRounding,
            customerId,
            Member(customerId, 1_000),
            Settings(),
            policy,
            tenders);
        Assert.Equal(12_000, result.UnroundedPayableToman);
        Assert.Equal(12_000, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void m12_short_balance_debt_policy_none_exposes_short_remainder_300()
    {
        var customerId = Guid.Parse("12121212-0000-0000-0000-000000000012");
        var tenders = new Tender[]
        {
            new(PaymentMethod.Wallet, 50_000, customerId.ToString()),
        };
        var result = MemberBillComposer.ComputeBuffetOnly(
            [ServiceLine(49_500)],
            RatesWithLegacyRounding,
            customerId,
            Member(customerId, 49_700),
            Settings(debtFloor: -50_000),
            PDef,
            tenders,
            settleShortRemainderAsDebt: false);
        // Lane 1 AC-3: buffet-only never rounds — short-remainder uplift from rounding is gone.
        Assert.Equal(49_500, result.UnroundedPayableToman);
        Assert.Equal(49_500, result.CollectibleToman);
        Assert.NotNull(result.Allocation);
        Assert.Equal(0, result.Allocation!.ShortRemainderToman);
        Assert.Equal(0, WalletShortRemainderSupport.GetShortRemainderToman(result));
    }

    /// <summary>R1-B1: Cap=0 (WriteOff=0) still bills BilledOvershootExcessToman on collect path.</summary>
    [Fact]
    public void r1b1_cap_zero_still_surfaces_billed_overshoot_excess_on_collect()
    {
        var customerId = Guid.Parse("b1b1b1b1-0000-0000-0000-0000000000b1");
        var settings = new BranchMemberSettingsEntity
        {
            GraceMinuteEnabled = false,
            ApplyDiscountsToPc = true,
            LevelLadderJson = MemberSettingsMapper.SerializeLadder(LevelLadder.Default),
            PcOvershootWriteOffEnabled = true,
            PcOvershootWriteOffCapToman = 0,
        };
        var member = new CustomerMemberEntity
        {
            CustomerId = customerId,
            RealToman = 50_000,
            BasisRealToman = 50_000,
            LifetimePlayMinutes = 6_000,
        };
        var tenders = new Tender[]
        {
            new(PaymentMethod.Wallet, 50_000, customerId.ToString()),
            new(PaymentMethod.Cash, 40_000),
        };
        var result = MemberBillComposer.Compute(
            PcCharge(100_000, 50),
            RatesWithLegacyRounding,
            [],
            surchargeToman: 0,
            billedToUtc: TehranTime.At(2026, 6, 3, 14, 50).UtcDateTime,
            customerId,
            member,
            settings,
            StationKind.Pc,
            PDef with { ApplyToWallet = false },
            previewTenders: tenders);
        Assert.NotNull(result.PlaySettlement);
        Assert.Equal(0, result.PlaySettlement!.WriteOffToman);
        Assert.Equal(40_000, result.PlaySettlement.BilledOvershootExcessToman);
        Assert.Equal(10_000, result.PlaySettlement.DiscountToman);
        Assert.Equal(90_000, result.UnroundedPayableToman);
        Assert.Equal(90_000, result.CollectibleToman);
        // ComposePcOvershoot path (Customer=null) — must not re-apply level onto MoneyDraws (45k leak).
        Assert.Equal(90_000, result.InvoicePreview.PayableToman);
        Assert.NotNull(result.Allocation);
        Assert.True(result.Allocation!.IsValid);
        Assert.Equal(50_000, result.Allocation.BalanceAppliedToman);
    }
}
