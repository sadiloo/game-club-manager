namespace GameClub.Billing;

public enum WalletMode
{
    /// <summary>One balance pays PC sessions and console or table invoices.</summary>
    Shared = 0,

    /// <summary>A PC balance that never goes negative, and a separate non-PC wallet that may.</summary>
    Separate = 1,
}

public enum TopUpTarget
{
    /// <summary>The single wallet. Valid only in <see cref="WalletMode.Shared"/>.</summary>
    Shared = 0,

    /// <summary>The PC balance. Valid only in <see cref="WalletMode.Separate"/>.</summary>
    Pc = 1,

    /// <summary>The console and table wallet. Valid only in <see cref="WalletMode.Separate"/>.</summary>
    NonPc = 2,
}

/// <summary>
/// Branch setting for how a customer's money is held.
/// <see cref="AllowPcWhileInDebt"/> matters only in <see cref="WalletMode.Shared"/>:
/// false (the default) blocks PC play while the shared balance is negative;
/// true allows PC play while the shared balance is negative; PC still cannot push the balance further negative.
/// <see cref="Debt"/> is how far a console or table charge may go. The default is no debt.
/// PC play never uses it to go further into debt.
/// <see cref="ApplyDiscountsToPc"/> defaults to false. When it is true, level, birthday, and
/// code discounts reduce the PC debit and the remaining-time estimate. The grace threshold
/// is the discounted price of the next minute. A PC balance is never rounded.
/// </summary>
public sealed record WalletSettings(
    WalletMode Mode,
    bool AllowPcWhileInDebt,
    DebtPolicy Debt,
    bool GraceMinuteEnabled = true,
    bool ApplyDiscountsToPc = false,
    bool PcOvershootWriteOffEnabled = true,
    long? PcOvershootWriteOffCapToman = null)
{
    public WalletSettings(WalletMode mode, bool allowPcWhileInDebt = false)
        : this(mode, allowPcWhileInDebt, DebtPolicy.None, true, false)
    {
        EnsureValid();
    }

    public static WalletSettings Shared { get; } = new(WalletMode.Shared);

    public static WalletSettings Separate { get; } = new(WalletMode.Separate);

    public WalletSettings WithDebt(DebtPolicy debt) => this with { Debt = debt };

    public void EnsureValid()
    {
        if (Mode == WalletMode.Separate && AllowPcWhileInDebt)
        {
            throw new BillingException(
                BillingErrors.InvalidPolicy,
                "AllowPcWhileInDebt applies only when PC and console share one wallet.");
        }
    }
}

/// <summary>
/// One customer's money. In <see cref="WalletMode.Shared"/>, <see cref="Pc"/> is the only
/// wallet and <see cref="NonPc"/> stays zero. In <see cref="WalletMode.Separate"/>, <see cref="Pc"/> never
/// goes negative and <see cref="NonPc"/> is what console and table invoices charge.
/// </summary>
public sealed record CustomerAccount(
    string Id,
    WalletSettings Settings,
    WalletPocket Pc,
    WalletPocket NonPc)
{
    // Legacy 5-arg constructor so frozen B2 billing tests compile without edits.
    public CustomerAccount(string id, WalletSettings settings, WalletPocket pc, WalletPocket nonPc, IReadOnlyList<object>? _)
        : this(id, settings, pc, nonPc)
    {
    }

    public long PcMoneyToman => Pc.TotalToman;

    public long NonPcMoneyToman => NonPc.TotalToman;

    public CustomerAccount TopUp(TopUpTarget target, long realToman, long giftToman = 0)
    {
        Settings.EnsureValid();
        if (realToman < 0 || giftToman < 0)
        {
            throw new BillingException(BillingErrors.InvalidTopUp, "A top-up cannot be negative.");
        }

        return (Settings.Mode, target) switch
        {
            (WalletMode.Shared, TopUpTarget.Shared) => this with { Pc = Pc.Add(realToman, giftToman) },
            (WalletMode.Separate, TopUpTarget.Pc) => this with { Pc = Pc.Add(realToman, giftToman) },
            (WalletMode.Separate, TopUpTarget.NonPc) => this with { NonPc = NonPc.Add(realToman, giftToman) },
            _ => throw new BillingException(
                BillingErrors.InvalidTopUp,
                $"Top-up target {target} does not match wallet mode {Settings.Mode}."),
        };
    }

    /// <summary>
    /// Charges a console or table invoice to the wallet that pays those stations.
    /// Shared mode uses the one wallet. Separate mode uses <see cref="NonPc"/> and leaves the PC balance alone.
    /// The pocket stops at <see cref="WalletSettings.Debt"/>. The default debt policy is none.
    /// </summary>
    public NonPcCharge ChargeNonPc(long amountToman)
    {
        Settings.EnsureValid();
        if (amountToman < 0)
        {
            throw new BillingException(BillingErrors.InvalidMoney, "A console charge cannot be negative.");
        }

        var pocket = Settings.Mode == WalletMode.Shared ? Pc : NonPc;
        if (!pocket.TrySpend(amountToman, Settings.Debt, out var updated, out var giftDrawn, out var realDrawn))
        {
            return new NonPcCharge(false, this, 0, 0);
        }

        var account = Settings.Mode == WalletMode.Shared
            ? this with { Pc = updated }
            : this with { NonPc = updated };
        return new NonPcCharge(true, account, giftDrawn, realDrawn);
    }
}

public readonly record struct NonPcCharge(bool Accepted, CustomerAccount Account, long GiftDrawnToman, long RealDrawnToman);

public sealed record PcPlayResult(
    Settlement Settlement,
    CustomerAccount Account,
    long GiftDrawnToman = 0,
    long RealDrawnToman = 0,
    Invoice? ChargeInvoice = null);

public static class CustomerPlay
{
    public static PcPlayResult Settle(
        SessionCharge charge,
        CustomerAccount account,
        BillingPolicy? billing = null,
        CustomerPricing? pricing = null,
        DiscountCode? code = null,
        DiscountPolicy? discounts = null,
        DateTimeOffset? issuedAt = null)
    {
        account.Settings.EnsureValid();
        billing ??= BillingPolicy.Default;
        var money = account.Pc.TotalToman;
        if (BlocksPcPlay(account, money))
        {
            var blocked = AccountSettlement.Settle(
                charge,
                new PcAccount(account.Id, money),
                billing,
                graceMinuteEnabled: false);
            return new PcPlayResult(blocked, account);
        }

        SessionDiscount? discount = null;
        if (account.Settings.ApplyDiscountsToPc && charge.Lines.Count > 0)
        {
            discount = SessionDiscountFor(pricing, code, discounts, charge.Lines[0].GroupId, charge.Lines[0].Start);
        }

        var inDebt = money < 0;
        var spendable = money > 0 ? money : 0;
        // ADJ-2: null CapToman → unlimited (legacy Billing callers). Branch mapper sets CapToman=0 default.
        PcOvershootWriteOffCap? writeOffCap = account.Settings.PcOvershootWriteOffCapToman is long capToman
            ? new PcOvershootWriteOffCap(account.Settings.PcOvershootWriteOffEnabled, capToman)
            : null;
        var settled = AccountSettlement.Settle(
            charge,
            new PcAccount(account.Id, spendable),
            billing,
            account.Settings.GraceMinuteEnabled && !inDebt,
            discount,
            shortfallIsUncovered: inDebt,
            writeOffCap);

        var debit = settled.MoneyConsumedToman;
        var counterExcess = settled.BilledOvershootExcessToman;
        Invoice? invoice = null;
        var graceWaived = settled.Grace?.WaivedToman ?? 0;
        if (debit > 0 || counterExcess > 0 || graceWaived > 0 || settled.WriteOffToman > 0 || settled.DiscountToman > 0)
        {
            var when = issuedAt ?? (charge.Lines.Count > 0 ? charge.Lines[charge.Lines.Count - 1].End : default);
            if (when == default)
            {
                throw new BillingException(BillingErrors.InvalidInvoice, "A PC charge needs an invoice time.");
            }

            when = TehranTime.Ensure(when);
            invoice = PcInvoice(charge, settled, when);
            // Wallet debit is MoneyConsumed only; payable may also include counter billed excess (AC-7).
            if (invoice.PayableToman != debit + counterExcess)
            {
                throw new BillingException(BillingErrors.InvalidMoney, "PC invoice payable does not match consumed + billed excess.");
            }
        }

        var pocket = account.Pc;
        long giftDrawn = 0;
        long realDrawn = 0;
        if (debit > 0 && !pocket.TrySpend(debit, DebtPolicy.None, out pocket, out giftDrawn, out realDrawn))
        {
            throw new BillingException(BillingErrors.InvalidMoney, "PC charge exceeded the positive balance.");
        }

        var updated = account with { Pc = pocket };
        var visible = settled with
        {
            MoneyConsumedToman = debit,
            UpdatedAccount = new PcAccount(account.Id, pocket.TotalToman),
        };
        return new PcPlayResult(visible, updated, giftDrawn, realDrawn, invoice);
    }

    private static Invoice PcInvoice(SessionCharge charge, Settlement settled, DateTimeOffset when)
    {
        var grace = settled.Grace?.WaivedToman ?? 0;
        var moneyGross = settled.InvoicedTimeToman;

        var date = TehranTime.Date(when);
        var lines = new List<InvoiceLine>
        {
            new(InvoiceLineKind.Time, "PC time", moneyGross, date),
        };
        // Counter collects MoneyConsumed (wallet) + BilledOvershootExcess; wallet only debits MoneyConsumed.
        var payable = settled.MoneyConsumedToman + settled.BilledOvershootExcessToman;
        var invoiceDiscount = settled.DiscountToman;

        if (invoiceDiscount > 0)
        {
            lines.Add(new InvoiceLine(InvoiceLineKind.Discount, "PC discount", -invoiceDiscount, date));
        }

        if (grace > 0)
        {
            lines.Add(new InvoiceLine(InvoiceLineKind.Grace, "Grace minute", -grace, date));
        }

        if (settled.WriteOffToman > 0)
        {
            lines.Add(new InvoiceLine(InvoiceLineKind.WriteOff, "Written off", -settled.WriteOffToman, date));
        }

        if (settled.UncoveredToman > 0)
        {
            lines.Add(new InvoiceLine(InvoiceLineKind.Time, "Uncovered", settled.UncoveredToman, date));
        }

        var net = moneyGross - grace - invoiceDiscount - settled.WriteOffToman;
        var lineSum = 0L;
        foreach (var line in lines)
        {
            lineSum += line.AmountToman;
        }

        if (lineSum != payable)
        {
            throw new BillingException(
                BillingErrors.InvalidMoney,
                "PC invoice lines do not sum to the payable amount.");
        }

        return new Invoice(lines, moneyGross, 0, 0, invoiceDiscount, net, 0, payable, null, grace);
    }

    public static RemainingTimeEstimate Estimate(
        CustomerAccount account,
        string groupId,
        PlayMode mode,
        int playerCount,
        DateTimeOffset at,
        RateCard rates,
        SpecialDayCalendar? specialDays = null,
        BillingPolicy? policy = null,
        CustomerPricing? pricing = null,
        DiscountCode? code = null,
        DiscountPolicy? discounts = null)
    {
        account.Settings.EnsureValid();
        var money = account.Pc.TotalToman;
        SessionDiscount? sessionDiscount = null;
        if (account.Settings.ApplyDiscountsToPc)
        {
            sessionDiscount = SessionDiscountFor(pricing, code, discounts, groupId, at);
        }

        if (BlocksPcPlay(account, money))
        {
            return RemainingTimeEstimator.Estimate(
                new PcAccount(account.Id, money),
                groupId,
                mode,
                playerCount,
                at,
                rates,
                specialDays,
                policy);
        }

        var spendable = money > 0 ? money : 0;
        var estimate = RemainingTimeEstimator.Estimate(
            new PcAccount(account.Id, spendable),
            groupId,
            mode,
            playerCount,
            at,
            rates,
            specialDays,
            policy,
            account.Settings.GraceMinuteEnabled,
            sessionDiscount);
        return estimate with { MoneyBalanceToman = money };
    }

    private static SessionDiscount SessionDiscountFor(
        CustomerPricing? pricing,
        DiscountCode? code,
        DiscountPolicy? discounts,
        string groupId,
        DateTimeOffset at)
    {
        var policy = discounts ?? DiscountPolicy.Default;
        policy.Birthday.EnsureValid();
        var level = pricing?.LevelPercent ?? 0;
        if (level < 0)
        {
            level = 0;
        }

        var birthday = 0;
        JalaliDate? birth = null;
        if (pricing?.BirthDate is JalaliDate born && !born.IsEmpty && pricing.BirthdayPercent > 0)
        {
            birthday = pricing.BirthdayPercent;
            birth = born;
        }

        var codePercent = 0;
        long fixedToman = 0;
        IReadOnlyCollection<DayOfWeek>? days = null;
        IReadOnlyCollection<string>? groups = null;
        DateTimeOffset? validFrom = null;
        DateTimeOffset? validUntil = null;
        if (code is not null && code.Scope.HasFlag(ChargeScope.Time))
        {
            codePercent = code.Percent;
            fixedToman = code.FixedToman;
            days = code.AllowedWeekdays;
            groups = code.AllowedGroupIds;
            validFrom = code.ValidFrom;
            validUntil = code.ValidUntil;
        }

        return new SessionDiscount(
            level,
            birthday,
            codePercent,
            fixedToman,
            policy.MaxCombinedPercent,
            birth,
            policy.Birthday,
            days,
            groups,
            validFrom,
            validUntil);
    }

    internal static PcTimeDiscount DiscountFor(
        CustomerPricing? pricing,
        DiscountCode? code,
        DiscountPolicy? discounts,
        string groupId,
        DateTimeOffset at)
    {
        var policy = discounts ?? DiscountPolicy.Default;
        policy.Birthday.EnsureValid();
        var level = pricing?.LevelPercent ?? 0;
        var birthday = 0;
        if (pricing?.BirthDate is JalaliDate birth && !birth.IsEmpty && pricing.BirthdayPercent > 0)
        {
            if (policy.Birthday.Includes(birth, TehranTime.Date(at)))
            {
                birthday = pricing.BirthdayPercent;
            }
        }

        var combined = level + birthday;
        if (combined > policy.MaxCombinedPercent)
        {
            combined = policy.MaxCombinedPercent;
        }

        if (combined < 0)
        {
            combined = 0;
        }

        var codePercent = 0;
        long fixedToman = 0;
        if (code is not null && code.Scope.HasFlag(ChargeScope.Time) && CodeApplies(code, groupId, at))
        {
            codePercent = code.Percent;
            fixedToman = code.FixedToman;
        }

        return new PcTimeDiscount(combined, codePercent, fixedToman);
    }

    private static bool CodeApplies(DiscountCode code, string groupId, DateTimeOffset at)
    {
        at = TehranTime.Ensure(at);
        if (code.ValidFrom is DateTimeOffset from && at < TehranTime.Ensure(from))
        {
            return false;
        }

        if (code.ValidUntil is DateTimeOffset until && at >= TehranTime.Ensure(until))
        {
            return false;
        }

        if (code.AllowedGroupIds is { Count: > 0 } groups && !groups.Contains(groupId))
        {
            return false;
        }

        if (code.AllowedWeekdays is { Count: > 0 } days && !days.Contains(TehranTime.Date(at).DayOfWeek))
        {
            return false;
        }

        return true;
    }

    private static bool BlocksPcPlay(CustomerAccount account, long pcMoney)
    {
        return account.Settings.Mode == WalletMode.Shared
            && pcMoney < 0
            && !account.Settings.AllowPcWhileInDebt;
    }
}

internal static class WalletPocketMath
{
    public static WalletPocket Add(this WalletPocket pocket, long realToman, long giftToman)
    {
        var real = MoneyMath.CheckedAdd(pocket.RealToman, realToman);
        var gift = MoneyMath.CheckedAdd(pocket.GiftToman, giftToman);
        return new WalletPocket(real, gift);
    }
}
