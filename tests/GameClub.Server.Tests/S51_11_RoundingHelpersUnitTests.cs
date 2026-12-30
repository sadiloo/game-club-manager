using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

/// <summary>S51-11 unit killers M-01..M-05, M-10..M-13 (helpers / ValidatePayments / recording).</summary>
public sealed class S51_11_RoundingHelpersUnitTests
{
    private static readonly RoundingSettingsDto PDef = new(
        Enabled: true,
        StepToman: 5_000,
        Direction: "Up",
        ApplyToWallet: true,
        WalletMinBillToman: 5_000,
        AllowWalletShortBalanceDebt: true);

    private const string StalePreviewPersian = "تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.";

    [Fact]
    public void m01_to_payment_rounding_policy_forces_apply_to_wallet_false_lane1()
    {
        var policy = RoundingSettingsService.ToPaymentRoundingPolicy(PDef);
        Assert.True(policy.Enabled);
        Assert.Equal(5_000, policy.StepToman);
        Assert.Equal(RoundingDirection.Up, policy.Direction);
        Assert.False(policy.ApplyToWallet);
        Assert.Equal(5_000, policy.WalletMinBillToman);
        Assert.True(policy.AllowWalletShortBalanceDebt);
    }

    [Fact]
    public void m02_to_payment_rounding_policy_maps_disabled_and_flags()
    {
        var dto = new RoundingSettingsDto(
            Enabled: false,
            StepToman: 10_000,
            Direction: "Down",
            ApplyToWallet: false,
            WalletMinBillToman: 7_500,
            AllowWalletShortBalanceDebt: false);
        var policy = RoundingSettingsService.ToPaymentRoundingPolicy(dto);
        Assert.False(policy.Enabled);
        Assert.Equal(10_000, policy.StepToman);
        Assert.Equal(RoundingDirection.Down, policy.Direction);
        Assert.False(policy.ApplyToWallet);
        Assert.Equal(7_500, policy.WalletMinBillToman);
        Assert.False(policy.AllowWalletShortBalanceDebt);
    }

    [Fact]
    public void m03_compute_preview_token_changes_when_enabled_or_step_changes()
    {
        var billId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var frozen = new DateTime(2026, 6, 3, 10, 50, 0, DateTimeKind.Utc);
        var t1 = RoundingSettingsService.ComputePreviewToken(PDef, "session", billId, frozen, 91_667);
        var disabled = PDef with { Enabled = false };
        var t2 = RoundingSettingsService.ComputePreviewToken(disabled, "session", billId, frozen, 91_667);
        Assert.NotEqual(t1, t2);
        var step10k = PDef with { StepToman = 10_000 };
        var t3 = RoundingSettingsService.ComputePreviewToken(step10k, "session", billId, frozen, 91_667);
        Assert.NotEqual(t1, t3);
    }

    [Fact]
    public void m04_compute_preview_token_changes_when_unrounded_payable_changes()
    {
        var billId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var frozen = new DateTime(2026, 6, 3, 11, 0, 0, DateTimeKind.Utc);
        var a = RoundingSettingsService.ComputePreviewToken(PDef, "buffet", billId, frozen, 12_000);
        var b = RoundingSettingsService.ComputePreviewToken(PDef, "buffet", billId, frozen, 12_001);
        Assert.NotEqual(a, b);
        var same = RoundingSettingsService.ComputePreviewToken(PDef, "buffet", billId, frozen, 12_000);
        Assert.Equal(a, same);
        Assert.Equal(64, a.Length);
        Assert.Matches("^[0-9a-f]{64}$", a);
    }

    [Fact]
    public void m05_for_code_stale_preview_is_persian_pc1()
    {
        Assert.Equal(StalePreviewPersian, BillingExceptionUserMessages.ForCode("stale_preview"));
        Assert.Equal(
            BillingExceptionUserMessages.ForCode("stale_rounding_preview"),
            BillingExceptionUserMessages.ForCode("stale_preview"));
    }

    [Fact]
    public void m10_counter_payment_recording_uses_lifted_tender_amount_and_real_gift()
    {
        var alloc = new AllocationResult(
            IsValid: true,
            ExactNetToman: 49_500,
            BalanceAppliedToman: 50_000,
            CounterExactToman: 0,
            RoundingToman: 500,
            PayableToman: 50_000,
            CounterRemainderByLine: [],
            Shares: [],
            Tenders:
            [
                new TenderResult(
                    Index: 0,
                    Method: PaymentMethod.Wallet,
                    AmountToman: 50_000,
                    MemberId: "m1",
                    GiftDrawnToman: 10_000,
                    RealDrawnToman: 40_000,
                    Accepted: true),
            ],
            Errors: [],
            RemainingWallets: [],
            ShortRemainderToman: 0,
            LiftedTenderToman: 50_000);
        var customerId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
        var lines = CounterPaymentRecording.BuildPaymentLines(
            [new OperatorBillService.PaymentInput("Wallet", 49_500, null, null)],
            alloc,
            customerId);
        Assert.Single(lines);
        Assert.Equal(PaymentMethod.Wallet, lines[0].Method);
        Assert.Equal(50_000, lines[0].AmountToman);
        Assert.Equal(40_000, lines[0].WalletRealDrawnToman);
        Assert.Equal(10_000, lines[0].WalletGiftDrawnToman);
        Assert.Equal(customerId, lines[0].WalletCustomerId);
    }

    [Fact]
    public void m11_reject_settle_debt_if_forbidden_throws_400()
    {
        var ex = Assert.Throws<ApiException>(() =>
            WalletShortRemainderSupport.RejectSettleDebtIfForbidden(true, false));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal("payment_invalid", ex.Code);
    }

    [Fact]
    public void m11_reject_settle_debt_allowed_or_flag_false_does_not_throw()
    {
        WalletShortRemainderSupport.RejectSettleDebtIfForbidden(false, false);
        WalletShortRemainderSupport.RejectSettleDebtIfForbidden(true, true);
        WalletShortRemainderSupport.RejectSettleDebtIfForbidden(false, true);
    }

    [Fact]
    public void m13_validate_payments_po3_lift_accepts_w49500_when_lifted_equals_payable()
    {
        var customerId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
        var alloc = new AllocationResult(
            IsValid: true,
            ExactNetToman: 49_500,
            BalanceAppliedToman: 50_000,
            CounterExactToman: 0,
            RoundingToman: 500,
            PayableToman: 50_000,
            CounterRemainderByLine: [],
            Shares: [],
            Tenders:
            [
                new TenderResult(0, PaymentMethod.Wallet, 50_000, customerId.ToString(), 0, 50_000, true),
            ],
            Errors: [],
            RemainingWallets: [],
            ShortRemainderToman: 0,
            LiftedTenderToman: 50_000);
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
            InvoicePreview: new Invoice(
                [],
                49_500,
                0,
                0,
                0,
                49_500,
                500,
                50_000,
                null),
            Allocation: alloc,
            PlaySettlement: null,
            PricingUsed: null);
        var bills = CreateBillServiceForValidate();
        bills.ValidatePayments(
            50_000,
            [new OperatorBillService.PaymentInput("Wallet", 49_500, null, null)],
            detail,
            customerId);
    }

    [Fact]
    public void m13_validate_payments_rejects_wallet_below_raw_bill()
    {
        var customerId = Guid.Parse("cccccccc-0000-0000-0000-000000000003");
        var alloc = new AllocationResult(
            IsValid: false,
            ExactNetToman: 49_500,
            BalanceAppliedToman: 0,
            CounterExactToman: 0,
            RoundingToman: 500,
            PayableToman: 50_000,
            CounterRemainderByLine: [],
            Shares: [],
            Tenders: [],
            Errors: [new PaymentError("payment_invalid", "Tender below raw.")],
            RemainingWallets: [],
            ShortRemainderToman: 0,
            LiftedTenderToman: 0);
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
        var ex = Assert.Throws<ApiException>(() =>
            bills.ValidatePayments(
                50_000,
                [new OperatorBillService.PaymentInput("Wallet", 49_499, null, null)],
                detail,
                customerId,
                new BillAmounts(49_500, 500, 50_000, 0, 49_500, 0, 0, DateTime.UtcNow, 0, detail)));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal("payment_invalid", ex.Code);
        Assert.NotNull(ex.Extras);
        Assert.Equal(50_000L, Convert.ToInt64(ex.Extras!["collectibleToman"]));
        Assert.Equal(500L, Convert.ToInt64(ex.Extras["roundingToman"]));
    }

    /// <summary>
    /// ValidatePayments is instance but does not use injected fields for the PO-3 path.
    /// </summary>
    private static OperatorBillService CreateBillServiceForValidate()
        => (OperatorBillService)System.Runtime.CompilerServices.RuntimeHelpers
            .GetUninitializedObject(typeof(OperatorBillService));
}
