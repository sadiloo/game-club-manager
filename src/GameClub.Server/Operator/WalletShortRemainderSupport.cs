using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Operator;

public static class WalletShortRemainderSupport
{
    public static void RejectSettleDebtIfForbidden(
        bool settleShortRemainderAsDebt,
        bool allowWalletShortBalanceDebt,
        BillAmounts? amounts = null)
    {
        if (settleShortRemainderAsDebt && !allowWalletShortBalanceDebt)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "payment_invalid",
                "Short wallet remainder debt settlement is disabled by branch rounding settings.")
            {
                Extras = amounts is null
                    ? null
                    : new Dictionary<string, object>
                    {
                        ["unroundedPayableToman"] = amounts.UnroundedPayableToman,
                        ["roundingToman"] = amounts.RoundingToman,
                        ["collectibleToman"] = amounts.CollectibleToman,
                    },
            };
        }
    }

    public static DebtPolicy ResolveWalletDebtPolicy(
        BranchMemberSettingsEntity settings,
        PaymentRoundingPolicy paymentRounding,
        bool settleShortRemainderAsDebt)
        => settleShortRemainderAsDebt && paymentRounding.AllowWalletShortBalanceDebt
            ? MemberSettingsMapper.LoadDebtPolicy(settings)
            : DebtPolicy.None;

    public static DebtPolicy ResolveEffectiveWalletDebtPolicy(
        BranchMemberSettingsEntity settings,
        PaymentRoundingPolicy paymentRounding,
        bool settleShortRemainderAsDebt,
        bool hasRoundingUplift)
        => hasRoundingUplift || settleShortRemainderAsDebt
            ? ResolveWalletDebtPolicy(settings, paymentRounding, settleShortRemainderAsDebt)
            : MemberSettingsMapper.LoadDebtPolicy(settings);

    public static long GetShortRemainderToman(AllocationResult? allocation)
        => allocation is { ShortRemainderToman: > 0 } ? allocation.ShortRemainderToman : 0L;

    public static long GetShortRemainderToman(MemberBillResult? detail)
        => GetShortRemainderToman(detail?.Allocation);
}
