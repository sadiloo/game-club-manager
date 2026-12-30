namespace GameClub.Billing;

public enum PaymentMethod
{
    Cash = 0,
    CardReader = 1,
    CardToCard = 2,
    Wallet = 3,

    /// <summary>The PC money balance. It can pay PC time lines only, and it is never rounded.</summary>
    PcBalance = 4,
}

/// <summary>
/// A member id plus the one <see cref="WalletPocket"/> that holds gift and real credit.
/// </summary>
public sealed class MemberWallet
{
    public MemberWallet(string memberId, long realCreditToman, long giftCreditToman)
        : this(memberId, new WalletPocket(realCreditToman, giftCreditToman))
    {
    }

    public MemberWallet(string memberId, WalletPocket pocket)
    {
        MemberId = memberId;
        Pocket = pocket;
    }

    public string MemberId { get; }

    public WalletPocket Pocket { get; }

    public long RealCreditToman => Pocket.RealToman;

    public long GiftCreditToman => Pocket.GiftToman;

    public long BalanceToman => Pocket.TotalToman;

    public long DebtToman => Pocket.DebtToman;

    public WalletPocket ToPocket() => Pocket;

    public static MemberWallet FromPocket(string memberId, WalletPocket pocket) => new(memberId, pocket);
}

public sealed record Tender(PaymentMethod Method, long AmountToman, string? MemberId = null);

public static class PaymentErrors
{
    public const string SumMismatch = "sum_mismatch";
    public const string NegativeAmount = "negative_amount";
    public const string UnknownMethod = "unknown_method";
    public const string WalletMissingMember = "wallet_missing_member";
    public const string UnknownWallet = "unknown_wallet";
    public const string InsufficientWallet = "insufficient_wallet";
    public const string PcBalanceNoPcLine = "pc_balance_no_pc_line";
}

public sealed record PaymentError(string Code, string Message);

public sealed record MethodTotal(PaymentMethod Method, long AmountToman);

public sealed record TenderResult(
    int Index,
    PaymentMethod Method,
    long AmountToman,
    string? MemberId,
    long GiftDrawnToman,
    long RealDrawnToman,
    bool Accepted);

public sealed record SplitPayment(
    bool IsValid,
    long PayableToman,
    long TenderedToman,
    long DifferenceToman,
    IReadOnlyList<PaymentError> Errors,
    IReadOnlyList<MethodTotal> MethodTotals,
    IReadOnlyList<TenderResult> Tenders,
    IReadOnlyList<MemberWallet> RemainingWallets,
    long ChangeToman = 0);

public static class PaymentSplitter
{
    /// <summary>
    /// Splits a payable total. Wallet debt defaults to <see cref="DebtPolicy.None"/>:
    /// a tender that would push the pocket below zero is refused. Pass
    /// <see cref="DebtPolicy.Unlimited"/> or <see cref="DebtPolicy.Limited"/> when a
    /// branch has allowed console or table debt.
    /// </summary>
    public static SplitPayment Split(
        long payableToman,
        IReadOnlyList<Tender> tenders,
        IReadOnlyList<MemberWallet>? wallets = null,
        DebtPolicy? walletDebt = null)
    {
        if (payableToman < 0)
        {
            throw new BillingException(BillingErrors.InvalidMoney, "Payable total cannot be negative.");
        }

        if (tenders is null)
        {
            throw new BillingException(BillingErrors.InvalidPayment, "Tenders are required.");
        }

        walletDebt ??= DebtPolicy.None;
        var errors = new List<PaymentError>();
        var balances = new Dictionary<string, WalletPocket>(StringComparer.Ordinal);
        foreach (var wallet in wallets ?? [])
        {
            if (string.IsNullOrWhiteSpace(wallet.MemberId))
            {
                throw new BillingException(BillingErrors.InvalidPayment, "Wallet member id is required.");
            }

            if (wallet.GiftCreditToman < 0)
            {
                throw new BillingException(BillingErrors.InvalidMoney, $"Wallet '{wallet.MemberId}' has negative gift credit. Debt is carried on real credit.");
            }

            if (!Bcl.TryAdd(balances, wallet.MemberId, wallet.ToPocket()))
            {
                throw new BillingException(BillingErrors.InvalidPayment, $"Duplicate wallet '{wallet.MemberId}'.");
            }
        }

        long tendered = 0;
        var results = new List<TenderResult>(tenders.Count);
        for (var i = 0; i < tenders.Count; i++)
        {
            var tender = tenders[i];
            if (tender.AmountToman < 0)
            {
                errors.Add(new PaymentError(PaymentErrors.NegativeAmount, $"Tender {i} is negative."));
                results.Add(new TenderResult(i, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false));
                continue;
            }

            tendered = MoneyMath.CheckedAdd(tendered, tender.AmountToman);
            if (tender.Method != PaymentMethod.Wallet)
            {
                results.Add(new TenderResult(i, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, true));
                continue;
            }

            if (tender.MemberId is not string memberId || string.IsNullOrWhiteSpace(memberId))
            {
                errors.Add(new PaymentError(PaymentErrors.WalletMissingMember, $"Tender {i} is a wallet payment without a member."));
                results.Add(new TenderResult(i, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false));
                continue;
            }

            if (!balances.TryGetValue(memberId, out var balance))
            {
                errors.Add(new PaymentError(PaymentErrors.UnknownWallet, $"No wallet for member '{memberId}'."));
                results.Add(new TenderResult(i, tender.Method, tender.AmountToman, memberId, 0, 0, false));
                continue;
            }

            if (!balance.TrySpend(tender.AmountToman, walletDebt, out var updated, out var giftDrawn, out var realDrawn))
            {
                errors.Add(new PaymentError(
                    PaymentErrors.InsufficientWallet,
                    $"Wallet '{tender.MemberId}' cannot cover {tender.AmountToman} toman."));
                results.Add(new TenderResult(i, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false));
                continue;
            }

            balances[memberId] = updated;
            results.Add(new TenderResult(i, tender.Method, tender.AmountToman, memberId, giftDrawn, realDrawn, true));
        }

        var difference = tendered - payableToman;
        long changeToman = 0;
        if (errors.Count == 0)
        {
            var resolved = CashChange.Resolve(payableToman, results);
            if (!resolved.IsValid)
            {
                errors.Add(new PaymentError(
                    PaymentErrors.SumMismatch,
                    $"Tendered {tendered} toman against payable {payableToman} (difference {difference})."));
            }
            else
            {
                changeToman = resolved.ChangeToman;
                if (changeToman > 0)
                {
                    for (var i = 0; i < results.Count; i++)
                    {
                        var r = results[i];
                        if (r.Method == PaymentMethod.Cash && resolved.EffectiveCashByIndex.TryGetValue(r.Index, out var effective))
                        {
                            results[i] = r with { AmountToman = effective };
                        }
                    }
                }
            }
        }

        var totals = results
            .GroupBy(result => result.Method)
            .Select(group => new MethodTotal(group.Key, MoneyMath.CheckedSum(group.Select(result => result.AmountToman))))
            .OrderBy(total => total.Method)
            .ToArray();

        var remaining = new List<MemberWallet>(balances.Count);
        foreach (var pair in balances)
        {
            remaining.Add(MemberWallet.FromPocket(pair.Key, pair.Value));
        }

        remaining.Sort((left, right) => string.CompareOrdinal(left.MemberId, right.MemberId));

        return new SplitPayment(
            errors.Count == 0,
            payableToman,
            tendered,
            difference,
            errors,
            totals,
            results,
            remaining,
            changeToman);
    }
}

/// <summary>
/// O34 / Q1 cash over-tender resolution. Non-cash above payable is rejected; cash excess becomes change
/// with effective cash capped to payable − nonCash. Q1 rejects cash when non-cash already equals payable.
/// </summary>
internal static class CashChange
{
    internal readonly record struct Resolution(
        bool IsValid,
        long ChangeToman,
        IReadOnlyDictionary<int, long> EffectiveCashByIndex);

    internal static Resolution Resolve(long payableToman, IReadOnlyList<TenderResult> results)
    {
        long cash = 0;
        long nonCash = 0;
        var cashIndexes = new List<int>();
        foreach (var result in results)
        {
            if (!result.Accepted || result.AmountToman <= 0)
            {
                continue;
            }

            if (result.Method == PaymentMethod.Cash)
            {
                cash = MoneyMath.CheckedAdd(cash, result.AmountToman);
                cashIndexes.Add(result.Index);
            }
            else
            {
                nonCash = MoneyMath.CheckedAdd(nonCash, result.AmountToman);
            }
        }

        var tendered = MoneyMath.CheckedAdd(cash, nonCash);
        if (tendered == payableToman)
        {
            return new Resolution(true, 0, new Dictionary<int, long>());
        }

        if (tendered < payableToman)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        if (nonCash > payableToman)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        if (nonCash == payableToman && cash > 0)
        {
            // Q1=A: redundant cash when non-cash already covers 100%.
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        var excess = tendered - payableToman;
        if (cash < excess)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        var effectiveCashTotal = payableToman - nonCash;
        if (effectiveCashTotal <= 0)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        var effectiveByIndex = TrimCashFromEnd(results, cashIndexes, effectiveCashTotal);
        return new Resolution(true, excess, effectiveByIndex);
    }

    /// <summary>Counter remainder form used by unified Allocate (wallet already applied).</summary>
    internal static Resolution ResolveCounter(
        long counterDue,
        IReadOnlyList<TenderResult> results)
    {
        long cash = 0;
        long nonCashCounter = 0;
        var cashIndexes = new List<int>();
        foreach (var result in results)
        {
            if (result is null || !result.Accepted || result.AmountToman <= 0)
            {
                continue;
            }

            if (result.Method == PaymentMethod.Cash)
            {
                cash = MoneyMath.CheckedAdd(cash, result.AmountToman);
                cashIndexes.Add(result.Index);
            }
            else if (result.Method is PaymentMethod.CardReader or PaymentMethod.CardToCard)
            {
                nonCashCounter = MoneyMath.CheckedAdd(nonCashCounter, result.AmountToman);
            }
        }

        var counterTendered = MoneyMath.CheckedAdd(cash, nonCashCounter);
        if (counterTendered == counterDue)
        {
            return new Resolution(true, 0, new Dictionary<int, long>());
        }

        if (counterTendered < counterDue)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        if (nonCashCounter > counterDue)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        if (counterDue == 0 && cash > 0)
        {
            // Q1 when balance already covered payable.
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        var excess = counterTendered - counterDue;
        if (cash < excess)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        var effectiveCashTotal = counterDue - nonCashCounter;
        if (effectiveCashTotal <= 0)
        {
            return new Resolution(false, 0, new Dictionary<int, long>());
        }

        var effectiveByIndex = TrimCashFromEnd(results, cashIndexes, effectiveCashTotal);
        return new Resolution(true, excess, effectiveByIndex);
    }

    private static Dictionary<int, long> TrimCashFromEnd(
        IReadOnlyList<TenderResult> results,
        List<int> cashIndexes,
        long effectiveCashTotal)
    {
        var map = new Dictionary<int, long>();
        long remaining = effectiveCashTotal;
        for (var i = cashIndexes.Count - 1; i >= 0; i--)
        {
            var index = cashIndexes[i];
            var raw = results[index].AmountToman;
            var take = raw < remaining ? raw : remaining;
            map[index] = take;
            remaining -= take;
        }

        return map;
    }
}

/// <summary>
/// Real and gift credit of one pocket. Debt sits on real credit. Gift credit does not go negative.
/// Draws use a cumulative floor of <c>totalDrawn × initialGift / initialTotal</c> so a series of
/// small draws takes the same gift as one draw of the sum. Anything beyond the positive balance
/// is debt on real credit.
/// </summary>
public readonly record struct WalletPocket
{
    public WalletPocket(long realToman, long giftToman)
        : this(
            realToman,
            giftToman,
            realToman > 0 ? realToman : 0,
            giftToman > 0 ? giftToman : 0,
            0,
            0)
    {
    }

    public WalletPocket(
        long realToman,
        long giftToman,
        long basisRealToman,
        long basisGiftToman,
        long positiveDrawnToman,
        long giftDrawnFromBasisToman)
    {
        RealToman = realToman;
        GiftToman = giftToman;
        BasisRealToman = basisRealToman;
        BasisGiftToman = basisGiftToman;
        PositiveDrawnToman = positiveDrawnToman;
        GiftDrawnFromBasisToman = giftDrawnFromBasisToman;
    }

    public long RealToman { get; }

    public long GiftToman { get; }

    public long BasisRealToman { get; }

    public long BasisGiftToman { get; }

    public long PositiveDrawnToman { get; }

    public long GiftDrawnFromBasisToman { get; }

    public long TotalToman => RealToman + GiftToman;

    public long DebtToman => TotalToman < 0 ? -TotalToman : 0;

    /// <summary>How much this pocket can spend under <paramref name="debt"/>, including the positive balance.</summary>
    public long SpendRoom(DebtPolicy debt) => Capacity(TotalToman, debt);

    /// <summary>
    /// Spends <paramref name="amount"/>. The positive part keeps the original gift ratio.
    /// Anything beyond that is debt on real credit, down to <paramref name="debt"/>.
    /// A spend that would pass the floor is rejected whole.
    /// </summary>
    public bool TrySpend(long amount, DebtPolicy debt, out WalletPocket updated, out long giftDrawn, out long realDrawn)
    {
        var capacity = Capacity(TotalToman, debt);
        if (amount < 0 || amount > capacity)
        {
            updated = this;
            giftDrawn = 0;
            realDrawn = 0;
            return false;
        }

        var positiveGift = GiftToman > 0 ? GiftToman : 0;
        var positiveReal = RealToman > 0 ? RealToman : 0;
        var positive = positiveGift + positiveReal;
        var fromPositive = amount < positive ? amount : positive;
        var debtPart = amount - fromPositive;
        var basis = BasisGiftToman + BasisRealToman;
        long giftTake;
        if (fromPositive == 0 || basis <= 0 || BasisGiftToman <= 0)
        {
            giftTake = positiveReal == 0 && positiveGift > 0 ? fromPositive : 0;
        }
        else if (BasisRealToman <= 0)
        {
            giftTake = fromPositive;
        }
        else
        {
            var totalAfter = PositiveDrawnToman + fromPositive;
            var giftShould = MoneyMath.MulDiv(totalAfter, BasisGiftToman, basis);
            giftTake = giftShould - GiftDrawnFromBasisToman;
            if (giftTake < 0)
            {
                giftTake = 0;
            }

            if (giftTake > fromPositive)
            {
                giftTake = fromPositive;
            }

            if (giftTake > positiveGift)
            {
                giftTake = positiveGift;
            }

            var positiveRealTake = fromPositive - giftTake;
            if (positiveRealTake > positiveReal)
            {
                giftTake = fromPositive - (positiveReal > 0 ? positiveReal : 0);
                if (giftTake < 0)
                {
                    giftTake = 0;
                }

                if (giftTake > positiveGift)
                {
                    giftTake = positiveGift;
                }
            }
        }

        var realTake = fromPositive - giftTake + debtPart;
        if (debt.MaxDebtToman == 0)
        {
            var floor = RealToman < 0 ? RealToman : 0;
            if (RealToman - realTake < floor)
            {
                updated = this;
                giftDrawn = 0;
                realDrawn = 0;
                return false;
            }
        }
        if (GiftToman - giftTake < 0)
        {
            updated = this;
            giftDrawn = 0;
            realDrawn = 0;
            return false;
        }

        updated = new WalletPocket(
            RealToman - realTake,
            GiftToman - giftTake,
            BasisRealToman,
            BasisGiftToman,
            PositiveDrawnToman + fromPositive,
            GiftDrawnFromBasisToman + giftTake);
        giftDrawn = giftTake;
        realDrawn = realTake;
        return true;
    }

    private static long Capacity(long balance, DebtPolicy debt)
    {
        if (debt.MaxDebtToman is null)
        {
            return long.MaxValue;
        }

        if (debt.MaxDebtToman == 0)
        {
            return balance > 0 ? balance : 0;
        }

        var maxDebt = debt.MaxDebtToman.Value;
        if (balance >= 0)
        {
            return MoneyMath.CheckedAdd(balance, maxDebt);
        }

        var owed = -balance;
        return owed >= maxDebt ? 0 : maxDebt - owed;
    }
}

/// <summary>
/// One invoice line after grace and discounts. <see cref="NetToman"/> is the amount a payer may cover.
/// A PC balance may cover a line only when <see cref="IsPcTime"/> is true.
/// </summary>
public sealed record PayableLine(string? GroupId, bool IsPcTime, bool IsTimeCharge, long NetToman);

public sealed record LineShare(int LineIndex, int TenderIndex, PaymentMethod Method, long AmountToman);

/// <summary>
/// Exact balance shares, then one rounding of the counter remainder.
/// Wallet and PC amounts are never rounded. A zero counter remainder is not lifted to the step.
/// </summary>
public sealed record AllocationResult(
    bool IsValid,
    long ExactNetToman,
    long BalanceAppliedToman,
    long CounterExactToman,
    long RoundingToman,
    long PayableToman,
    IReadOnlyList<long> CounterRemainderByLine,
    IReadOnlyList<LineShare> Shares,
    IReadOnlyList<TenderResult> Tenders,
    IReadOnlyList<PaymentError> Errors,
    IReadOnlyList<MemberWallet> RemainingWallets,
    long ShortRemainderToman = 0,
    long LiftedTenderToman = 0,
    long ChangeToman = 0);

/// <summary>
/// Pipeline after the invoice net is known: PC balance, then wallet, each pro rata by largest remainder
/// (a tie goes to the earlier line), then one rounding of what the counter still owes.
/// </summary>
public static class PaymentAllocator
{
    public static AllocationResult Allocate(
        IReadOnlyList<PayableLine> lines,
        IReadOnlyList<Tender> tenders,
        RoundingPolicy rounding,
        IReadOnlyList<MemberWallet>? wallets = null,
        DebtPolicy? walletDebt = null,
        WalletPocket? pcBalance = null)
    {
        if (lines is null)
        {
            throw new BillingException(BillingErrors.InvalidInvoice, "Invoice lines are required.");
        }

        if (tenders is null)
        {
            throw new BillingException(BillingErrors.InvalidPayment, "Tenders are required.");
        }

        walletDebt ??= DebtPolicy.None;
        var remaining = new long[lines.Count];
        long exact = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].NetToman < 0)
            {
                throw new BillingException(BillingErrors.InvalidMoney, "A line net cannot be negative.");
            }

            remaining[i] = lines[i].NetToman;
            exact = MoneyMath.CheckedAdd(exact, lines[i].NetToman);
        }

        var pockets = new Dictionary<string, WalletPocket>(StringComparer.Ordinal);
        foreach (var wallet in wallets ?? [])
        {
            if (string.IsNullOrWhiteSpace(wallet.MemberId))
            {
                throw new BillingException(BillingErrors.InvalidPayment, "Wallet member id is required.");
            }

            if (wallet.GiftCreditToman < 0)
            {
                throw new BillingException(BillingErrors.InvalidMoney, $"Wallet '{wallet.MemberId}' has negative gift credit.");
            }

            if (!Bcl.TryAdd(pockets, wallet.MemberId, wallet.ToPocket()))
            {
                throw new BillingException(BillingErrors.InvalidPayment, $"Duplicate wallet '{wallet.MemberId}'.");
            }
        }

        var shares = new List<LineShare>();
        var results = new TenderResult[tenders.Count];
        var errors = new List<PaymentError>();
        var order = BalanceFirst(tenders);
        foreach (var index in order)
        {
            var tender = tenders[index];
            if (tender.AmountToman < 0)
            {
                errors.Add(new PaymentError(PaymentErrors.NegativeAmount, $"Tender {index} is negative."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false);
                continue;
            }

            if (tender.Method is PaymentMethod.Cash or PaymentMethod.CardReader or PaymentMethod.CardToCard)
            {
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, true);
                continue;
            }

            if (tender.Method == PaymentMethod.PcBalance)
            {
                var coverable = Coverable(lines, remaining, PcTimeOnly);
                if (coverable == 0 && tender.AmountToman > 0)
                {
                    errors.Add(new PaymentError(PaymentErrors.PcBalanceNoPcLine, "PC balance cannot pay an invoice with no PC time line."));
                    results[index] = new TenderResult(index, tender.Method, 0, tender.MemberId, 0, 0, false);
                    continue;
                }

                var pcPocket = pcBalance ?? new WalletPocket(tender.AmountToman, 0);
                var pcOffer = tender.AmountToman < coverable ? tender.AmountToman : coverable;
                var pcPositive = pcPocket.TotalToman > 0 ? pcPocket.TotalToman : 0;
                var pcDraw = pcOffer < pcPositive ? pcOffer : pcPositive;
                long pcGift = 0;
                long pcReal = 0;
                if (pcDraw > 0)
                {
                    if (!pcPocket.TrySpend(pcDraw, DebtPolicy.None, out var pcUpdated, out pcGift, out pcReal))
                    {
                        pcDraw = 0;
                        pcGift = 0;
                        pcReal = 0;
                    }
                    else
                    {
                        pcBalance = pcUpdated;
                        AllocateProRata(lines, remaining, index, tender.Method, pcDraw, PcTimeOnly, shares);
                    }
                }

                results[index] = new TenderResult(index, tender.Method, pcDraw, tender.MemberId, pcGift, pcReal, pcDraw > 0 || tender.AmountToman == 0);
                continue;
            }

            if (tender.Method != PaymentMethod.Wallet)
            {
                errors.Add(new PaymentError(PaymentErrors.UnknownMethod, $"Tender {index} has an unknown method."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false);
                continue;
            }

            if (tender.MemberId is not string memberId || string.IsNullOrWhiteSpace(memberId))
            {
                errors.Add(new PaymentError(PaymentErrors.WalletMissingMember, $"Tender {index} is a wallet payment without a member."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false);
                continue;
            }

            if (!pockets.TryGetValue(memberId, out var pocket))
            {
                errors.Add(new PaymentError(PaymentErrors.UnknownWallet, $"No wallet for member '{memberId}'."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, memberId, 0, 0, false);
                continue;
            }

            var offer = tender.AmountToman;
            var positive = pocket.TotalToman > 0 ? pocket.TotalToman : 0;
            var allCoverable = Coverable(lines, remaining, _ => true);
            var positiveDraw = offer < positive ? offer : positive;
            if (positiveDraw > allCoverable)
            {
                positiveDraw = allCoverable;
            }

            var simulated = (long[])remaining.Clone();
            if (positiveDraw > 0)
            {
                AllocateProRata(lines, simulated, index, tender.Method, positiveDraw, _ => true, []);
            }

            long nonPcLeft = 0;
            for (var line = 0; line < lines.Count; line++)
            {
                if (!lines[line].IsPcTime)
                {
                    nonPcLeft = MoneyMath.CheckedAdd(nonPcLeft, simulated[line]);
                }
            }

            var room = pocket.SpendRoom(walletDebt);
            var debtRoom = room == long.MaxValue ? offer : room - positiveDraw;
            if (debtRoom < 0)
            {
                debtRoom = 0;
            }

            var debtWant = offer - positiveDraw;
            var debtDraw = debtWant < nonPcLeft ? debtWant : nonPcLeft;
            if (debtDraw > debtRoom)
            {
                debtDraw = debtRoom;
            }

            var draw = positiveDraw + debtDraw;
            if (!pocket.TrySpend(draw, walletDebt, out var updated, out var gift, out var real))
            {
                errors.Add(new PaymentError(PaymentErrors.InsufficientWallet, $"Wallet '{memberId}' cannot cover {draw} toman."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, memberId, 0, 0, false);
                continue;
            }

            pockets[memberId] = updated;
            if (positiveDraw > 0)
            {
                AllocateProRata(lines, remaining, index, tender.Method, positiveDraw, _ => true, shares);
            }

            if (debtDraw > 0)
            {
                AllocateProRata(lines, remaining, index, tender.Method, debtDraw, line => !line.IsPcTime, shares);
            }

            results[index] = new TenderResult(index, tender.Method, draw, memberId, gift, real, true);
        }

        long counterTime = 0;
        long counterOther = 0;
        var counterByLine = new long[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            counterByLine[i] = remaining[i];
            if (lines[i].IsTimeCharge)
            {
                counterTime = MoneyMath.CheckedAdd(counterTime, remaining[i]);
            }
            else
            {
                counterOther = MoneyMath.CheckedAdd(counterOther, remaining[i]);
            }
        }

        var counterExact = MoneyMath.CheckedAdd(counterTime, counterOther);
        long roundingDelta = 0;
        long counterRounded = counterExact;
        if (rounding.Enabled && counterExact > 0)
        {
            if (rounding.Scope == RoundingScope.TimeChargesOnly)
            {
                var (roundedTime, delta) = MoneyMath.Round(counterTime, rounding);
                roundingDelta = delta;
                counterRounded = MoneyMath.CheckedAdd(roundedTime, counterOther);
            }
            else
            {
                (counterRounded, roundingDelta) = MoneyMath.Round(counterExact, rounding);
            }
        }

        long balanceApplied = 0;
        long counterTendered = 0;
        foreach (var result in results)
        {
            if (result is null || !result.Accepted)
            {
                continue;
            }

            if (result.Method is PaymentMethod.Cash or PaymentMethod.CardReader or PaymentMethod.CardToCard)
            {
                counterTendered = MoneyMath.CheckedAdd(counterTendered, result.AmountToman);
            }
            else
            {
                balanceApplied = MoneyMath.CheckedAdd(balanceApplied, result.AmountToman);
            }
        }

        if (counterTendered != counterRounded)
        {
            errors.Add(new PaymentError(
                PaymentErrors.SumMismatch,
                $"Counter tenders {counterTendered} toman against rounded remainder {counterRounded}."));
        }

        var payable = MoneyMath.CheckedAdd(balanceApplied, counterRounded);
        var remainingWallets = new List<MemberWallet>();
        foreach (var pair in pockets)
        {
            remainingWallets.Add(MemberWallet.FromPocket(pair.Key, pair.Value));
        }

        remainingWallets.Sort((left, right) => string.CompareOrdinal(left.MemberId, right.MemberId));
        var tenderList = new List<TenderResult>();
        foreach (var result in results)
        {
            if (result is not null)
            {
                tenderList.Add(result);
            }
        }

        return new AllocationResult(
            errors.Count == 0,
            exact,
            balanceApplied,
            counterExact,
            roundingDelta,
            payable,
            counterByLine,
            shares,
            tenderList,
            errors,
            remainingWallets,
            ShortRemainderToman: 0,
            LiftedTenderToman: 0);
    }

    /// <summary>
    /// Unified whole-bill payment allocation (S51-10). Rounds the payable once, then
    /// applies balance and counter tenders against RoundedPayable (never rounds the cash remainder alone).
    /// </summary>
    public static AllocationResult Allocate(
        IReadOnlyList<PayableLine> lines,
        IReadOnlyList<Tender> tenders,
        PaymentRoundingPolicy rounding,
        IReadOnlyList<MemberWallet>? wallets = null,
        DebtPolicy? walletDebt = null,
        WalletPocket? pcBalance = null)
    {
        if (lines is null)
        {
            throw new BillingException(BillingErrors.InvalidInvoice, "Invoice lines are required.");
        }

        if (tenders is null)
        {
            throw new BillingException(BillingErrors.InvalidPayment, "Tenders are required.");
        }

        if (rounding is null)
        {
            throw new BillingException(BillingErrors.InvalidPolicy, "Rounding policy is required.");
        }

        walletDebt ??= DebtPolicy.None;
        var remaining = new long[lines.Count];
        long exact = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].NetToman < 0)
            {
                throw new BillingException(BillingErrors.InvalidMoney, "A line net cannot be negative.");
            }

            remaining[i] = lines[i].NetToman;
            exact = MoneyMath.CheckedAdd(exact, lines[i].NetToman);
        }

        var mode = PaymentRounding.ClassifyMode(tenders);
        var round = PaymentRounding.Round(exact, rounding, mode);
        var roundedPayable = round.RoundedPayableToman;
        var roundingDelta = round.RoundingDeltaToman;

        var pockets = new Dictionary<string, WalletPocket>(StringComparer.Ordinal);
        foreach (var wallet in wallets ?? Array.Empty<MemberWallet>())
        {
            if (string.IsNullOrWhiteSpace(wallet.MemberId))
            {
                throw new BillingException(BillingErrors.InvalidPayment, "Wallet member id is required.");
            }

            if (wallet.GiftCreditToman < 0)
            {
                throw new BillingException(BillingErrors.InvalidMoney, $"Wallet '{wallet.MemberId}' has negative gift credit.");
            }

            if (!Bcl.TryAdd(pockets, wallet.MemberId, wallet.ToPocket()))
            {
                throw new BillingException(BillingErrors.InvalidPayment, $"Duplicate wallet '{wallet.MemberId}'.");
            }
        }

        var hasPosWallet = false;
        var hasPosPc = false;
        var hasPosCounter = false;
        for (var i = 0; i < tenders.Count; i++)
        {
            if (tenders[i].AmountToman <= 0)
            {
                continue;
            }

            switch (tenders[i].Method)
            {
                case PaymentMethod.Wallet:
                    hasPosWallet = true;
                    break;
                case PaymentMethod.PcBalance:
                    hasPosPc = true;
                    break;
                case PaymentMethod.Cash:
                case PaymentMethod.CardReader:
                case PaymentMethod.CardToCard:
                    hasPosCounter = true;
                    break;
            }
        }

        var walletOnly = hasPosWallet && !hasPosPc && !hasPosCounter;
        long liftedTenderToman = 0;
        long shortRemainderToman = 0;
        long balanceApplied = 0;

        var shares = new List<LineShare>();
        var results = new TenderResult[tenders.Count];
        var errors = new List<PaymentError>();
        var order = BalanceFirst(tenders);
        foreach (var index in order)
        {
            var tender = tenders[index];
            if (tender.AmountToman < 0)
            {
                errors.Add(new PaymentError(PaymentErrors.NegativeAmount, $"Tender {index} is negative."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false);
                continue;
            }

            if (tender.Method is PaymentMethod.Cash or PaymentMethod.CardReader or PaymentMethod.CardToCard)
            {
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, true);
                continue;
            }

            // Mixed (BA-1 B): wallet/PC draws against unrounded exact; counter absorbs rounding delta.
            // BalanceOnly / CounterOnly: budget against rounded payable (BalanceOnly is always exact).
            var balanceCap = mode == PaymentRoundingMode.Mixed ? exact : roundedPayable;
            var budgetLeft = balanceCap - balanceApplied;
            if (budgetLeft < 0)
            {
                budgetLeft = 0;
            }

            if (tender.Method == PaymentMethod.PcBalance)
            {
                var hasPcLine = false;
                for (var li = 0; li < lines.Count; li++)
                {
                    if (PcTimeOnly(lines[li]))
                    {
                        hasPcLine = true;
                        break;
                    }
                }

                if (!hasPcLine && tender.AmountToman > 0)
                {
                    errors.Add(new PaymentError(PaymentErrors.PcBalanceNoPcLine, "PC balance cannot pay an invoice with no PC time line."));
                    results[index] = new TenderResult(index, tender.Method, 0, tender.MemberId, 0, 0, false);
                    continue;
                }

                var pcPocket = pcBalance ?? new WalletPocket(tender.AmountToman, 0);
                var pcRoom = pcPocket.SpendRoom(DebtPolicy.None);
                var pcLineCap = Coverable(lines, remaining, PcTimeOnly);
                var allPcTime = true;
                for (var li = 0; li < lines.Count; li++)
                {
                    if (!PcTimeOnly(lines[li]))
                    {
                        allPcTime = false;
                        break;
                    }
                }

                var pcCap = pcLineCap;
                if (allPcTime && roundingDelta > 0)
                {
                    pcCap = MoneyMath.CheckedAdd(pcCap, roundingDelta);
                }

                var pcWant = tender.AmountToman < budgetLeft ? tender.AmountToman : budgetLeft;
                if (pcWant > pcRoom)
                {
                    pcWant = pcRoom;
                }

                if (pcWant > pcCap)
                {
                    pcWant = pcCap;
                }

                if (pcWant < 0)
                {
                    pcWant = 0;
                }

                long pcGift = 0;
                long pcReal = 0;
                var pcDraw = pcWant;
                if (pcDraw > 0)
                {
                    if (!pcPocket.TrySpend(pcDraw, DebtPolicy.None, out var pcUpdated, out pcGift, out pcReal))
                    {
                        pcDraw = 0;
                        pcGift = 0;
                        pcReal = 0;
                    }
                    else
                    {
                        pcBalance = pcUpdated;
                        var pcToLines = pcDraw < pcLineCap ? pcDraw : pcLineCap;
                        if (pcToLines > 0)
                        {
                            AllocateProRata(lines, remaining, index, tender.Method, pcToLines, PcTimeOnly, shares);
                        }
                    }
                }

                if (pcDraw > 0)
                {
                    balanceApplied = MoneyMath.CheckedAdd(balanceApplied, pcDraw);
                }

                results[index] = new TenderResult(index, tender.Method, pcDraw, tender.MemberId, pcGift, pcReal, pcDraw > 0 || tender.AmountToman == 0);
                continue;
            }

            if (tender.Method != PaymentMethod.Wallet)
            {
                errors.Add(new PaymentError(PaymentErrors.UnknownMethod, $"Tender {index} has an unknown method."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false);
                continue;
            }

            if (tender.MemberId is not string memberId || string.IsNullOrWhiteSpace(memberId))
            {
                errors.Add(new PaymentError(PaymentErrors.WalletMissingMember, $"Tender {index} is a wallet payment without a member."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, tender.MemberId, 0, 0, false);
                continue;
            }

            if (!pockets.TryGetValue(memberId, out var pocket))
            {
                errors.Add(new PaymentError(PaymentErrors.UnknownWallet, $"No wallet for member '{memberId}'."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, memberId, 0, 0, false);
                continue;
            }

            var spendRoom = pocket.SpendRoom(walletDebt);
            long want;
            var po3Band = walletOnly && roundedPayable > exact && tender.AmountToman >= exact;
            if (po3Band)
            {
                if (spendRoom >= roundedPayable)
                {
                    want = budgetLeft;
                    if (want > spendRoom)
                    {
                        want = spendRoom;
                    }

                    liftedTenderToman = tender.AmountToman < roundedPayable ? roundedPayable : 0;
                }
                else
                {
                    want = spendRoom < budgetLeft ? spendRoom : budgetLeft;
                    shortRemainderToman = roundedPayable - want;
                    if (shortRemainderToman < 0)
                    {
                        shortRemainderToman = 0;
                    }

                    errors.Add(new PaymentError(
                        PaymentErrors.InsufficientWallet,
                        $"Wallet '{memberId}' short of rounded payable by {shortRemainderToman} toman."));
                }
            }
            else
            {
                want = tender.AmountToman < budgetLeft ? tender.AmountToman : budgetLeft;
                if (want > spendRoom)
                {
                    want = spendRoom;
                }
            }

            if (want < 0)
            {
                want = 0;
            }

            if (want == 0)
            {
                results[index] = new TenderResult(index, tender.Method, 0, memberId, 0, 0, tender.AmountToman == 0);
                continue;
            }

            // Positive wallet balance may cover any line (+ rounding). Debt covers !IsPcTime only
            // (+ rounding only when no PC time remains), restoring the legacy PA-8 split (B-2 / R2_6).
            var positive = pocket.TotalToman > 0 ? pocket.TotalToman : 0;
            var allCoverable = Coverable(lines, remaining, _ => true);
            var roundingLeft = budgetLeft - allCoverable;
            if (roundingLeft < 0)
            {
                roundingLeft = 0;
            }

            var positiveCap = MoneyMath.CheckedAdd(allCoverable, roundingLeft);
            var positiveDraw = want < positive ? want : positive;
            if (positiveDraw > positiveCap)
            {
                positiveDraw = positiveCap;
            }

            var simulated = (long[])remaining.Clone();
            var positiveToLines = positiveDraw < allCoverable ? positiveDraw : allCoverable;
            if (positiveToLines > 0)
            {
                AllocateProRata(lines, simulated, index, tender.Method, positiveToLines, _ => true, []);
            }

            long nonPcLeft = 0;
            long pcLeft = 0;
            for (var line = 0; line < lines.Count; line++)
            {
                if (lines[line].IsPcTime)
                {
                    pcLeft = MoneyMath.CheckedAdd(pcLeft, simulated[line]);
                }
                else
                {
                    nonPcLeft = MoneyMath.CheckedAdd(nonPcLeft, simulated[line]);
                }
            }

            var debtWant = want - positiveDraw;
            var debtRoom = spendRoom == long.MaxValue ? debtWant : spendRoom - positiveDraw;
            if (debtRoom < 0)
            {
                debtRoom = 0;
            }

            var debtCap = nonPcLeft;
            if (pcLeft == 0)
            {
                var debtRounding = debtWant - nonPcLeft;
                if (debtRounding > 0)
                {
                    debtCap = MoneyMath.CheckedAdd(debtCap, debtRounding);
                }
            }

            var debtDraw = debtWant < debtCap ? debtWant : debtCap;
            if (debtDraw > debtRoom)
            {
                debtDraw = debtRoom;
            }

            if (debtDraw < 0)
            {
                debtDraw = 0;
            }

            var draw = MoneyMath.CheckedAdd(positiveDraw, debtDraw);
            if (draw == 0)
            {
                results[index] = new TenderResult(index, tender.Method, 0, memberId, 0, 0, tender.AmountToman == 0);
                continue;
            }

            if (!pocket.TrySpend(draw, walletDebt, out var updated, out var gift, out var real))
            {
                errors.Add(new PaymentError(PaymentErrors.InsufficientWallet, $"Wallet '{memberId}' cannot cover {draw} toman."));
                results[index] = new TenderResult(index, tender.Method, tender.AmountToman, memberId, 0, 0, false);
                continue;
            }

            pockets[memberId] = updated;
            if (positiveDraw > 0)
            {
                var toLines = positiveDraw < allCoverable ? positiveDraw : allCoverable;
                if (toLines > 0)
                {
                    AllocateProRata(lines, remaining, index, tender.Method, toLines, _ => true, shares);
                }
            }

            if (debtDraw > 0)
            {
                var debtToLines = debtDraw < nonPcLeft ? debtDraw : nonPcLeft;
                if (debtToLines > 0)
                {
                    AllocateProRata(lines, remaining, index, tender.Method, debtToLines, line => !line.IsPcTime, shares);
                }
            }

            balanceApplied = MoneyMath.CheckedAdd(balanceApplied, draw);
            results[index] = new TenderResult(index, tender.Method, draw, memberId, gift, real, true);
        }

        long counterTime = 0;
        long counterOther = 0;
        var counterByLine = new long[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            counterByLine[i] = remaining[i];
            if (lines[i].IsTimeCharge)
            {
                counterTime = MoneyMath.CheckedAdd(counterTime, remaining[i]);
            }
            else
            {
                counterOther = MoneyMath.CheckedAdd(counterOther, remaining[i]);
            }
        }

        var counterExact = MoneyMath.CheckedAdd(counterTime, counterOther);
        // ADJ-3 / BA-1 B: when whole-bill Direction=Down yields roundedWhole < walletExact, clamp
        // counter at 0 and lift PayableToman to walletExact (never alter the wallet draw).
        // Also covers wallet-only confirm after a Mixed Down preview (ClassifyMode → BalanceOnly).
        var payableOut = roundedPayable;
        var roundingOut = roundingDelta;
        // R1-B3 / ADJ-3: Down clamp is Mixed-only (never forgive short BalanceOnly wallet).
        if (mode == PaymentRoundingMode.Mixed
            && balanceApplied > 0
            && rounding.Enabled
            && rounding.Direction == RoundingDirection.Down)
        {
            var wholeBillDown = PaymentRounding.Round(exact, rounding, PaymentRoundingMode.Mixed);
            if (balanceApplied > wholeBillDown.RoundedPayableToman)
            {
                payableOut = balanceApplied;
                roundingOut = balanceApplied - exact;
            }
        }
        else if (mode == PaymentRoundingMode.Mixed && balanceApplied > roundedPayable)
        {
            payableOut = balanceApplied;
            roundingOut = balanceApplied - exact;
        }

        var counterDue = payableOut - balanceApplied;
        if (counterDue < 0)
        {
            counterDue = 0;
        }

        long counterTendered = 0;
        foreach (var result in results)
        {
            if (result is null || !result.Accepted)
            {
                continue;
            }

            if (result.Method is PaymentMethod.Cash or PaymentMethod.CardReader or PaymentMethod.CardToCard)
            {
                counterTendered = MoneyMath.CheckedAdd(counterTendered, result.AmountToman);
            }
        }

        long changeToman = 0;
        if (errors.Count == 0)
        {
            var resolved = CashChange.ResolveCounter(counterDue, results);
            if (!resolved.IsValid)
            {
                // Wallet-only above rounded payable (no counter) also lands here when draw < tender.
                errors.Add(new PaymentError(
                    PaymentErrors.SumMismatch,
                    $"Counter tenders {counterTendered} toman against rounded remainder {counterDue}."));
            }
            else
            {
                changeToman = resolved.ChangeToman;
                if (changeToman > 0)
                {
                    foreach (var pair in resolved.EffectiveCashByIndex)
                    {
                        var r = results[pair.Key];
                        if (r is not null)
                        {
                            results[pair.Key] = r with { AmountToman = pair.Value };
                        }
                    }
                }
            }
        }
        else if (counterTendered != counterDue)
        {
            errors.Add(new PaymentError(
                PaymentErrors.SumMismatch,
                $"Counter tenders {counterTendered} toman against rounded remainder {counterDue}."));
        }

        if (walletOnly && payableOut > exact)
        {
            for (var i = 0; i < tenders.Count; i++)
            {
                if (tenders[i].Method == PaymentMethod.Wallet && tenders[i].AmountToman > 0 && tenders[i].AmountToman < exact)
                {
                    liftedTenderToman = 0;
                    shortRemainderToman = 0;
                    break;
                }
            }
        }

        // Wallet-only tender strictly above rounded payable: reject (E7).
        if (errors.Count == 0 && walletOnly)
        {
            long walletTendered = 0;
            foreach (var t in tenders)
            {
                if (t.Method == PaymentMethod.Wallet && t.AmountToman > 0)
                {
                    walletTendered = MoneyMath.CheckedAdd(walletTendered, t.AmountToman);
                }
            }

            // E7: wallet-only above payable (and above unrounded) is over-tender — reject.
            // Direction.Down can leave tender==exact while roundedPayable < exact; that stays valid.
            // ADJ-3 clamp may raise payableOut to walletExact above roundedPayable.
            if (walletTendered > payableOut && walletTendered > exact && liftedTenderToman == 0)
            {
                errors.Add(new PaymentError(
                    PaymentErrors.SumMismatch,
                    $"Wallet tender {walletTendered} exceeds payable {payableOut}."));
            }
        }

        var remainingWallets = new List<MemberWallet>();
        foreach (var pair in pockets)
        {
            remainingWallets.Add(MemberWallet.FromPocket(pair.Key, pair.Value));
        }

        remainingWallets.Sort((left, right) => string.CompareOrdinal(left.MemberId, right.MemberId));
        var tenderList = new List<TenderResult>();
        foreach (var result in results)
        {
            if (result is not null)
            {
                tenderList.Add(result);
            }
        }

        return new AllocationResult(
            errors.Count == 0,
            exact,
            balanceApplied,
            counterExact,
            roundingOut,
            payableOut,
            counterByLine,
            shares,
            tenderList,
            errors,
            remainingWallets,
            shortRemainderToman,
            liftedTenderToman,
            changeToman);
    }

    private static List<int> BalanceFirst(IReadOnlyList<Tender> tenders)
    {
        var pc = new List<int>();
        var wallet = new List<int>();
        var counter = new List<int>();
        for (var i = 0; i < tenders.Count; i++)
        {
            switch (tenders[i].Method)
            {
                case PaymentMethod.PcBalance:
                    pc.Add(i);
                    break;
                case PaymentMethod.Wallet:
                    wallet.Add(i);
                    break;
                default:
                    counter.Add(i);
                    break;
            }
        }

        pc.AddRange(wallet);
        pc.AddRange(counter);
        return pc;
    }

    private static bool PcTimeOnly(PayableLine line) => line.IsPcTime && line.IsTimeCharge;

    private static long Coverable(IReadOnlyList<PayableLine> lines, long[] remaining, Func<PayableLine, bool> allowed)
    {
        long total = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (allowed(lines[i]))
            {
                total = MoneyMath.CheckedAdd(total, remaining[i]);
            }
        }

        return total;
    }

    private static long AllocateProRata(
        IReadOnlyList<PayableLine> lines,
        long[] remaining,
        int tenderIndex,
        PaymentMethod method,
        long offer,
        Func<PayableLine, bool> allowed,
        List<LineShare> shares)
    {
        var eligible = new List<int>();
        long total = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (allowed(lines[i]) && remaining[i] > 0)
            {
                eligible.Add(i);
                total = MoneyMath.CheckedAdd(total, remaining[i]);
            }
        }

        if (offer <= 0 || total <= 0)
        {
            return 0;
        }

        var pay = offer < total ? offer : total;
        var floors = new long[lines.Count];
        var frac = new long[lines.Count];
        long assigned = 0;
        foreach (var index in eligible)
        {
            var weight = remaining[index];
            floors[index] = MoneyMath.MulDiv(pay, weight, total);
            frac[index] = MoneyMath.MulMod(pay, weight, total);
            assigned = MoneyMath.CheckedAdd(assigned, floors[index]);
        }

        var left = pay - assigned;
        var order = new List<int>(eligible);
        order.Sort((leftIndex, rightIndex) =>
        {
            var byFraction = frac[rightIndex].CompareTo(frac[leftIndex]);
            return byFraction != 0 ? byFraction : leftIndex.CompareTo(rightIndex);
        });
        var cursor = 0;
        while (left > 0 && order.Count > 0)
        {
            var index = order[cursor % order.Count];
            if (floors[index] < remaining[index])
            {
                floors[index]++;
                left--;
            }

            cursor++;
            if (cursor > order.Count * (left + 2))
            {
                break;
            }
        }

        long drawn = 0;
        foreach (var index in eligible)
        {
            if (floors[index] <= 0)
            {
                continue;
            }

            remaining[index] -= floors[index];
            drawn += floors[index];
            shares.Add(new LineShare(index, tenderIndex, method, floors[index]));
        }

        return drawn;
    }
}
