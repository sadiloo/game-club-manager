using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Tests;

/// <summary>Pure unit tests for S51-08 OpeningBalanceMath + pinned domain killers (M-01..M-17). No HTTP/DB.</summary>
public sealed class S51_08_OpeningBalanceMathTests
{
    private static void AssertApi(ApiException ex, int status, string code)
    {
        Assert.Equal(status, ex.Status);
        Assert.Equal(code, ex.Code);
    }

    [Fact]
    public void ValidateRequestShape_lifetimeHours_negative_throws_invalid_opening()
    {
        var ex = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ValidateRequestShape(null, null, null, -1, null));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_opening");
    }

    [Fact]
    public void ValidateRequestShape_hours_and_level_throws_invalid_opening()
    {
        var ex = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ValidateRequestShape(null, null, null, 10, "Gold"));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_opening");
    }

    [Fact]
    public void ValidateRequestShape_all_null_throws_invalid_opening_zero_real_ok()
    {
        var empty = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ValidateRequestShape(null, null, null, null, null));
        AssertApi(empty, StatusCodes.Status400BadRequest, "invalid_opening");
        OpeningBalanceMath.ValidateRequestShape(0, null, null, null, null);
    }

    [Fact]
    public void ResolveMoneyPlan_negative_gift_throws_invalid_gift()
    {
        var ex = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ResolveMoneyPlan(null, -1, null));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_gift");
    }

    [Fact]
    public void ResolveMoneyPlan_negative_debt_throws_invalid_opening()
    {
        var ex = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ResolveMoneyPlan(null, null, -1));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_opening");
    }

    [Fact]
    public void ResolveMoneyPlan_negative_real_plus_debt_throws_invalid_opening()
    {
        var ex = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ResolveMoneyPlan(-10_000, null, 5_000));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_opening");
    }

    [Fact]
    public void ResolveMoneyPlan_positive_real_plus_debt_throws_invalid_opening()
    {
        var ex = Assert.Throws<ApiException>(() =>
            OpeningBalanceMath.ResolveMoneyPlan(10_000, null, 5_000));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_opening");
    }

    [Fact]
    public void ResolveMoneyPlan_debt_returns_negative_real_delta_including_MaxToman()
    {
        var plan = OpeningBalanceMath.ResolveMoneyPlan(null, null, 40_000);
        Assert.Equal(-40_000, plan.RealDeltaToman);
        Assert.Equal(0, plan.GiftDeltaToman);
        Assert.True(plan.WriteLedger);

        var max = OpeningBalanceMath.ResolveMoneyPlan(null, null, OperatorMoneyValidation.MaxToman);
        Assert.Equal(-OperatorMoneyValidation.MaxToman, max.RealDeltaToman);
        Assert.True(max.WriteLedger);
    }

    [Fact]
    public void ResolveMoneyPlan_debt_and_gift_keeps_separate_pockets_q1a()
    {
        var plan = OpeningBalanceMath.ResolveMoneyPlan(null, 5_000, 10_000);
        Assert.Equal(-10_000, plan.RealDeltaToman);
        Assert.Equal(5_000, plan.GiftDeltaToman);
        Assert.True(plan.WriteLedger);
    }

    [Fact]
    public void ResolveMoneyPlan_zero_opening_write_ledger_false()
    {
        var a = OpeningBalanceMath.ResolveMoneyPlan(null, null, 0);
        Assert.Equal(0, a.RealDeltaToman);
        Assert.Equal(0, a.GiftDeltaToman);
        Assert.False(a.WriteLedger);

        var b = OpeningBalanceMath.ResolveMoneyPlan(0, 0, null);
        Assert.Equal(0, b.RealDeltaToman);
        Assert.Equal(0, b.GiftDeltaToman);
        Assert.False(b.WriteLedger);
    }

    [Fact]
    public void ResolveMoneyPlan_gift_only_write_ledger_true()
    {
        var plan = OpeningBalanceMath.ResolveMoneyPlan(null, 5_000, 0);
        Assert.Equal(0, plan.RealDeltaToman);
        Assert.Equal(5_000, plan.GiftDeltaToman);
        Assert.True(plan.WriteLedger);
    }

    [Fact]
    public void ResolveMoneyPlan_positive_real_and_negative_real_alone()
    {
        var pos = OpeningBalanceMath.ResolveMoneyPlan(50_000, null, null);
        Assert.Equal(50_000, pos.RealDeltaToman);
        Assert.True(pos.WriteLedger);

        var neg = OpeningBalanceMath.ResolveMoneyPlan(-40_000, null, null);
        Assert.Equal(-40_000, neg.RealDeltaToman);
        Assert.True(neg.WriteLedger);
    }

    [Theory]
    [InlineData(50_000L)]
    [InlineData(-40_000L)]
    public void ResolveMoneyPlan_nonzero_real_with_explicit_zero_debt_keeps_real(long realToman)
    {
        // AC-1 / AC-2 (Issue #99 FU-1): debtToman == 0 must not zero real (kills Q-01 / Q-02).
        var plan = OpeningBalanceMath.ResolveMoneyPlan(realToman, null, 0);
        Assert.Equal(realToman, plan.RealDeltaToman);
        Assert.Equal(0, plan.GiftDeltaToman);
        Assert.True(plan.WriteLedger);
    }

    [Fact]
    public void ParseOptionalMoney_rejects_below_negative_MaxToman_accepts_MaxToman()
    {
        // 16-digit magnitude: digit cap and/or MaxToman bound must reject (M-12).
        using var tooLow = JsonDocument.Parse((-1_000_000_000_000_000L).ToString());
        var ex = Assert.Throws<ApiException>(() =>
            OperatorStrictMoneyJson.ParseOptionalMoney(tooLow.RootElement));
        AssertApi(ex, StatusCodes.Status400BadRequest, "invalid_money");

        using var ok = JsonDocument.Parse((-OperatorMoneyValidation.MaxToman).ToString());
        Assert.Equal(-OperatorMoneyValidation.MaxToman, OperatorStrictMoneyJson.ParseOptionalMoney(ok.RootElement));

        // Positive overflow twin (digits > 15 path).
        using var tooHigh = JsonDocument.Parse((1_000_000_000_000_000L).ToString());
        var exHi = Assert.Throws<ApiException>(() =>
            OperatorStrictMoneyJson.ParseOptionalMoney(tooHigh.RootElement));
        AssertApi(exHi, StatusCodes.Status400BadRequest, "invalid_money");
    }

    [Fact]
    public void ApplyRealTopUp_clears_debt_partial_exact_and_over()
    {
        // Non-zero prior basis: debt-clearance branch must preserve BasisReal while still indebted (M-13).
        // Skipping the branch and Add()+RefreshSpendBasis would zero BasisReal when Real stays negative.
        var pocket = new WalletPocket(-40_000, 0, 7_000, 0, 0, 0);

        var partial = MemberWalletMapper.ApplyRealTopUp(pocket, 25_000);
        Assert.Equal(-15_000, partial.RealToman);
        Assert.Equal(7_000, partial.BasisRealToman);

        var exact = MemberWalletMapper.ApplyRealTopUp(pocket, 40_000);
        Assert.Equal(0, exact.RealToman);

        var over = MemberWalletMapper.ApplyRealTopUp(new WalletPocket(-40_000, 0, 0, 0, 0, 0), 60_000);
        Assert.Equal(20_000, over.RealToman);
        Assert.Equal(20_000, over.BasisRealToman);
    }

    [Fact]
    public void ApplyGiftTopUp_does_not_pay_real_debt()
    {
        var pocket = new WalletPocket(-40_000, 0, 0, 0, 0, 0);
        var after = MemberWalletMapper.ApplyGiftTopUp(pocket, 5_000);
        Assert.Equal(-40_000, after.RealToman);
        Assert.Equal(5_000, after.GiftToman);
    }

    [Fact]
    public void ValidateGiftNotBlockedByDebt_exact_clearance_allows_gift()
    {
        WalletGiftCapMath.ValidateGiftNotBlockedByDebt(-40_000, 40_000, 4_000);
    }

    [Fact]
    public void ValidateGiftNotBlockedByDebt_partial_clearance_blocks_gift()
    {
        var ex = Assert.Throws<ApiException>(() =>
            WalletGiftCapMath.ValidateGiftNotBlockedByDebt(-40_000, 30_000, 3_000));
        AssertApi(ex, StatusCodes.Status409Conflict, "gift_not_allowed_with_debt");
    }

    [Fact]
    public void SumWalletTopUpReceived_ignores_OpeningBalance_even_with_cash_method()
    {
        var rows = new[]
        {
            new WalletLedgerEntryEntity
            {
                Kind = WalletLedgerKind.OpeningBalance,
                RealDeltaToman = 50_000,
                Method = PaymentMethod.Cash,
            },
            new WalletLedgerEntryEntity
            {
                Kind = WalletLedgerKind.TopUpReal,
                RealDeltaToman = 25_000,
                Method = PaymentMethod.Cash,
            },
        };

        var totals = ShiftIncomeMath.SumWalletTopUpReceived(rows);
        Assert.Equal(25_000, totals.Cash);
        Assert.Equal(0, totals.CardReader);
        Assert.Equal(0, totals.CardToCardConfirmed);
    }
}
