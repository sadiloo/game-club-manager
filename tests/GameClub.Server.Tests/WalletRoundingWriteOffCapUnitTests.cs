using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;

namespace GameClub.Server.Tests;

/// <summary>Non-DB killers M-04, M-05, M-11 (buffet exact, force ApplyToWallet false, previewToken cap).</summary>
public sealed class WalletRoundingWriteOffCapUnitTests
{
    private static readonly PaymentRoundingPolicy PDef = PaymentRoundingPolicy.Default;
    private static readonly BranchRatesSnapshot Rates = new(PilotSeed.CreateCard(), PilotSeed.CounterRounding);

    private static readonly RoundingSettingsDto RoundDto = new(
        Enabled: true,
        StepToman: 5_000,
        Direction: "Up",
        ApplyToWallet: true,
        WalletMinBillToman: 5_000,
        AllowWalletShortBalanceDebt: true);

    private static BranchMemberSettingsEntity Settings()
        => new()
        {
            LevelLadderJson = "[]",
            GraceMinuteEnabled = true,
            ApplyDiscountsToPc = false,
            PcOvershootWriteOffEnabled = true,
            PcOvershootWriteOffCapToman = 0,
        };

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

    [Fact]
    public void m04_buffet_only_12_345_all_cash_stays_exact()
    {
        var result = MemberBillComposer.ComputeBuffetOnly(
            [ServiceLine(12_345)],
            Rates,
            customerId: null,
            member: null,
            Settings(),
            PDef,
            previewTenders: [new Tender(PaymentMethod.Cash, 15_000)]);
        Assert.Equal(12_345, result.UnroundedPayableToman);
        Assert.Equal(12_345, result.CollectibleToman);
        Assert.Equal(0, result.RoundingToman);
    }

    [Fact]
    public void m05_to_payment_rounding_policy_forces_apply_to_wallet_false()
    {
        var policy = RoundingSettingsService.ToPaymentRoundingPolicy(RoundDto with { ApplyToWallet = true });
        Assert.False(policy.ApplyToWallet);
    }

    [Fact]
    public void m02_preview_token_differs_by_customer_id()
    {
        var billId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var frozen = new DateTime(2026, 6, 3, 10, 50, 0, DateTimeKind.Utc);
        var customerA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var customerB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var withA = RoundingSettingsService.ComputePreviewToken(
            RoundDto, "buffet", billId, frozen, 50_000, true, 0, customerA);
        var withB = RoundingSettingsService.ComputePreviewToken(
            RoundDto, "buffet", billId, frozen, 50_000, true, 0, customerB);
        var withNull = RoundingSettingsService.ComputePreviewToken(
            RoundDto, "buffet", billId, frozen, 50_000, true, 0, null);
        Assert.NotEqual(withA, withB);
        Assert.NotEqual(withA, withNull);
        Assert.NotEqual(withB, withNull);
    }

    [Fact]
    public void m11_preview_token_includes_writeoff_cap_fields()
    {
        var billId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var frozen = new DateTime(2026, 6, 3, 10, 50, 0, DateTimeKind.Utc);
        var tCap5 = RoundingSettingsService.ComputePreviewToken(
            RoundDto, "session", billId, frozen, 91_667, true, 5_000);
        var tCap0 = RoundingSettingsService.ComputePreviewToken(
            RoundDto, "session", billId, frozen, 91_667, true, 0);
        var tDisabled = RoundingSettingsService.ComputePreviewToken(
            RoundDto, "session", billId, frozen, 91_667, false, 5_000);
        Assert.NotEqual(tCap5, tCap0);
        Assert.NotEqual(tCap5, tDisabled);
        Assert.Equal(64, tCap5.Length);
    }
}
