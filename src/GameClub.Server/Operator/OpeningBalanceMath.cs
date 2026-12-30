using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Operator;

/// <summary>Pure opening-balance money validation and ledger-delta resolution (S51-08).</summary>
public static class OpeningBalanceMath
{
    public readonly record struct OpeningMoneyPlan(
        long RealDeltaToman,
        long GiftDeltaToman,
        bool WriteLedger);

    /// <summary>
    /// Pre-lock C2 shape checks. Throws ApiException 400.
    /// Does not touch HasOpeningBalance / DB.
    /// </summary>
    public static void ValidateRequestShape(
        long? realToman,
        long? giftToman,
        long? debtToman,
        long? lifetimeHours,
        string? levelName)
    {
        if (lifetimeHours is < 0)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_opening",
                "Lifetime hours cannot be negative.");
        }

        if (lifetimeHours is not null && levelName is not null)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_opening",
                "Enter play hours or level, not both.");
        }

        var hasMoneyFields = realToman is not null || giftToman is not null || debtToman is not null;
        if (!hasMoneyFields && lifetimeHours is null && levelName is null)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_opening",
                "Enter opening amounts or play hours.");
        }
    }

    /// <summary>
    /// Pre-lock C2 money rules + Q1=A resolution of ledger deltas.
    /// Assumes money fields already passed OperatorStrictMoneyJson (C3).
    /// </summary>
    public static OpeningMoneyPlan ResolveMoneyPlan(
        long? realToman,
        long? giftToman,
        long? debtToman)
    {
        if (giftToman is < 0)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_gift",
                "Opening gift cannot be negative.");
        }

        if (debtToman is < 0)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_opening",
                "Opening debt cannot be negative.");
        }

        if (debtToman is > 0 && realToman is not null && realToman != 0)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_opening",
                "Opening cannot include both real money and debt.");
        }

        long realDelta;
        if (debtToman is long debt && debt > 0)
        {
            realDelta = -debt;
        }
        else if (realToman is long real)
        {
            realDelta = real;
        }
        else
        {
            realDelta = 0;
        }

        var giftDelta = giftToman ?? 0;
        return new OpeningMoneyPlan(realDelta, giftDelta, realDelta != 0 || giftDelta != 0);
    }
}
