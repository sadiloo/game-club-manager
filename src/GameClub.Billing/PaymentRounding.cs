namespace GameClub.Billing;

/// <summary>
/// S51-09-aligned payment rounding settings for the unified engine (C1).
/// No <see cref="RoundingScope"/> — whole-bill only (Q3=A).
/// </summary>
public sealed record PaymentRoundingPolicy(
    bool Enabled,
    long StepToman,
    RoundingDirection Direction,
    bool ApplyToWallet,
    long WalletMinBillToman,
    bool AllowWalletShortBalanceDebt)
{
    /// <summary>Matches <c>BranchRoundingEntity</c> defaults.</summary>
    public static PaymentRoundingPolicy Default { get; } =
        new(true, 5_000, RoundingDirection.Up, true, 5_000, true);

    /// <summary>Enabled=false; other fields are ignored by <see cref="PaymentRounding.Round"/> (C2).</summary>
    public static PaymentRoundingPolicy Off { get; } =
        new(false, 5_000, RoundingDirection.Up, true, 5_000, true);
}

public enum PaymentRoundingMode
{
    CounterOnly = 0,
    BalanceOnly = 1,
    Mixed = 2,
}

public sealed record PaymentRoundingResult(
    long RoundedPayableToman,
    long RoundingDeltaToman,
    PaymentRoundingMode Mode);

/// <summary>
/// Pure whole-bill payment rounding (S51-10). Deterministic; no IO/clock.
/// </summary>
public static class PaymentRounding
{
    /// <summary>
    /// Mode from positive (&gt; 0) tenders only (C10). Empty / all-zero → <see cref="PaymentRoundingMode.CounterOnly"/> (N1).
    /// </summary>
    public static PaymentRoundingMode ClassifyMode(IReadOnlyList<Tender> tenders)
    {
        if (tenders is null)
        {
            throw new BillingException(BillingErrors.InvalidPayment, "Tenders are required.");
        }

        var hasCounter = false;
        var hasBalance = false;
        for (var i = 0; i < tenders.Count; i++)
        {
            if (tenders[i].AmountToman <= 0)
            {
                continue;
            }

            switch (tenders[i].Method)
            {
                case PaymentMethod.Cash:
                case PaymentMethod.CardReader:
                case PaymentMethod.CardToCard:
                    hasCounter = true;
                    break;
                case PaymentMethod.Wallet:
                case PaymentMethod.PcBalance:
                    hasBalance = true;
                    break;
            }
        }

        if (hasBalance && hasCounter)
        {
            return PaymentRoundingMode.Mixed;
        }

        if (hasBalance)
        {
            return PaymentRoundingMode.BalanceOnly;
        }

        return PaymentRoundingMode.CounterOnly;
    }

    public static PaymentRoundingResult RoundForTenders(
        long rawBillToman,
        PaymentRoundingPolicy policy,
        IReadOnlyList<Tender> tenders)
        => Round(rawBillToman, policy, ClassifyMode(tenders));

    /// <summary>Whole-bill rounded payable for the given mode (C2–C6, Q2).</summary>
    public static PaymentRoundingResult Round(
        long rawBillToman,
        PaymentRoundingPolicy policy,
        PaymentRoundingMode mode)
    {
        if (policy is null)
        {
            throw new BillingException(BillingErrors.InvalidPolicy, "Rounding policy is required.");
        }

        // N2: money / WalletMin guards even when Enabled=false.
        if (rawBillToman < 0)
        {
            throw new BillingException(BillingErrors.InvalidMoney, "Cannot round a negative amount.");
        }

        if (policy.WalletMinBillToman < 0)
        {
            throw new BillingException(BillingErrors.InvalidPolicy, "Wallet minimum bill cannot be negative.");
        }

        if (!policy.Enabled)
        {
            return new PaymentRoundingResult(rawBillToman, 0, mode);
        }

        if (policy.StepToman <= 0)
        {
            throw new BillingException(BillingErrors.InvalidPolicy, "Rounding step must be a positive number of toman.");
        }

        if (rawBillToman == 0)
        {
            return new PaymentRoundingResult(0, 0, mode);
        }

        // AC-1: BalanceOnly (Wallet / PcBalance) is never rounded.
        // AC-5: Mixed rounds whenever Enabled (WalletMin no longer gates Mixed).
        // AC-2: CounterOnly still rounds whenever Enabled.
        var shouldRound = mode switch
        {
            PaymentRoundingMode.CounterOnly => true,
            PaymentRoundingMode.BalanceOnly => false,
            PaymentRoundingMode.Mixed => true,
            _ => true,
        };

        if (!shouldRound)
        {
            return new PaymentRoundingResult(rawBillToman, 0, mode);
        }

        var (rounded, delta) = ApplyStep(rawBillToman, policy.StepToman, policy.Direction);
        return new PaymentRoundingResult(rounded, delta, mode);
    }

    private static (long Rounded, long Delta) ApplyStep(long amount, long step, RoundingDirection direction)
    {
        var rem = amount % step;
        if (rem == 0)
        {
            return (amount, 0);
        }

        var halfRoundsUp = rem >= (step / 2) + (step % 2 == 0 ? 0 : 1);
        long rounded = direction switch
        {
            RoundingDirection.Up => MoneyMath.CheckedAdd(amount, step - rem),
            RoundingDirection.Down => amount - rem,
            RoundingDirection.Nearest => halfRoundsUp
                ? MoneyMath.CheckedAdd(amount, step - rem)
                : amount - rem,
            _ => throw new BillingException(BillingErrors.InvalidPolicy, $"Unknown rounding direction '{direction}'."),
        };

        return (rounded, rounded - amount);
    }
}
