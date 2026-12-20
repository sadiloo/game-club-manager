using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using GameClub.Server.Time;

namespace GameClub.Server.Operator;

public sealed record MemberBillResult(
    long UnroundedPayableToman,
    long RoundingToman,
    long CollectibleToman,
    long SurchargeToman,
    long TimeGrossToman,
    long BuffetGrossToman,
    long ServicesGrossToman,
    long DiscountToman,
    DateTime BilledToUtc,
    Invoice InvoicePreview,
    AllocationResult? Allocation,
    Settlement? PlaySettlement,
    CustomerPricing? PricingUsed,
    OperatorAlert? OvershootAlert = null);

public sealed class MemberBillComposer
{
    public static MemberBillResult Compute(
        SessionCharge charge,
        BranchRatesSnapshot rates,
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        long surchargeToman,
        DateTime billedToUtc,
        Guid? customerId,
        CustomerMemberEntity? member,
        BranchMemberSettingsEntity settings,
        StationKind stationKind,
        PaymentRoundingPolicy paymentRounding,
        IReadOnlyList<Tender>? previewTenders = null,
        bool applyMemberPricing = true,
        bool settleShortRemainderAsDebt = false)
    {
        var ladder = MemberSettingsMapper.LoadLadder(settings);
        var pricing = customerId is null || member is null || !applyMemberPricing
            ? null
            : MemberSettingsMapper.BuildPricing(member, settings, ladder);
        var discountPolicy = MemberSettingsMapper.LoadDiscountPolicy(settings);

        Settlement? playSettlement = null;
        OperatorAlert? overshootAlert = null;
        Invoice? pcChargeInvoice = null;
        IReadOnlyList<TimeChargeLine> timeLines;
        var isPc = stationKind == StationKind.Pc
            && charge.Lines.Count > 0
            && charge.TotalBilledMinutes > 0;
        if (member is not null && isPc && charge.TotalBilledMinutes > 0)
        {
            var wallet = MemberSettingsMapper.LoadWalletSettings(settings);
            var pocket = MemberWalletMapper.ToPocket(member);
            var account = new CustomerAccount(member.CustomerId.ToString(), wallet, pocket, new WalletPocket(0, 0));
            var play = CustomerPlay.Settle(
                charge,
                account,
                BillingPolicy.Default,
                pricing,
                discounts: discountPolicy,
                issuedAt: TimeMapping.ToTehran(billedToUtc));
            playSettlement = play.Settlement;
            overshootAlert = play.Settlement.Alert;
            pcChargeInvoice = play.ChargeInvoice;
            timeLines = play.Settlement.MoneyTimeLines();
        }
        else
        {
            timeLines = TimeChargeLinesFromCharge(charge);
        }
        var buffet = OpenSaleMapper.ToBuffetLines(saleLines);
        var services = OpenSaleMapper.ToServiceLines(saleLines).ToList();
        var usingCollect = previewTenders is { Count: > 0 } && customerId is not null && member is not null;
        var surchargeInCollect = usingCollect && surchargeToman > 0;
        if (surchargeInCollect)
        {
            services.Add(new ServiceLine("pa10", "۵٬۰۰۰+", surchargeToman));
        }

        var issuedAt = TimeMapping.ToTehran(billedToUtc);
        var request = new InvoiceRequest(
            timeLines,
            buffet,
            services,
            pricing,
            null,
            discountPolicy,
            RoundingPolicy.Off,
            issuedAt);

        AllocationResult? allocation = null;
        Invoice invoice;
        var pcWriteOff = pcChargeInvoice is not null
            && pcChargeInvoice.Lines.Any(l => l.Kind == InvoiceLineKind.WriteOff);
        // R1-B1: cap=0 / enabled=false still bill BilledOvershootExcessToman — treat as overshoot path.
        var pcOvershootBilled = pcWriteOff
            || (playSettlement is { BilledOvershootExcessToman: > 0 });
        // O35/O36/O16/Q2/Q4 write-off tender matrix (S51-12).
        var effectivePaymentRounding = SelectWriteOffPaymentRounding(
            pcOvershootBilled,
            paymentRounding,
            previewTenders);
        var pcGraceWaivedPlay = pcChargeInvoice is not null
            && pcChargeInvoice.GraceWaivedToman > 0
            && !pcOvershootBilled;
        if (usingCollect && customerId is Guid cid && member is not null)
        {
            var wallets = new[] { MemberWalletMapper.ToMemberWallet(cid, member) };
            // O17 / C11: pcChargeInvoice.PayableToman is already net of AccountSettlement member
            // discount. CollectableTimeLines feed that net as TimeCharges — clear Customer so
            // InvoiceCalculator does not apply level/birthday a second time (50k → 45k leak).
            // Buffet/services are unaffected (level % is time-only in InvoiceCalculator).
            var collectRequest = pcGraceWaivedPlay && pcChargeInvoice!.PayableToman == 0
                ? request with { TimeCharges = [] }
                : pcOvershootBilled && pcChargeInvoice is not null
                    ? request with
                    {
                        TimeCharges = CollectableTimeLines(timeLines, pcChargeInvoice),
                        Customer = null,
                    }
                    : pcGraceWaivedPlay && pcChargeInvoice is not null
                        ? request with { TimeCharges = CollectableTimeLines(timeLines, pcChargeInvoice) }
                        : request;
            var pricedForDebt = InvoiceCalculator.Calculate(collectRequest);
            var previewRound = PaymentRounding.RoundForTenders(
                pricedForDebt.NetBeforeRoundingToman,
                effectivePaymentRounding,
                previewTenders!);
            var hasRoundingUplift = previewRound.RoundedPayableToman > pricedForDebt.NetBeforeRoundingToman;
            var debt = WalletShortRemainderSupport.ResolveEffectiveWalletDebtPolicy(
                settings,
                effectivePaymentRounding,
                settleShortRemainderAsDebt,
                hasRoundingUplift);
            var (collected, alloc) = InvoiceCalculator.Collect(
                collectRequest,
                previewTenders!,
                effectivePaymentRounding,
                wallets,
                debt);
            invoice = pcOvershootBilled && pcChargeInvoice is not null
                ? ComposePcOvershootInvoice(pcChargeInvoice, collected)
                : collected;
            allocation = alloc;
        }
        else if (pcChargeInvoice is not null && saleLines.Count == 0 && surchargeToman == 0)
        {
            invoice = ApplyPaymentRounding(
                pcChargeInvoice,
                effectivePaymentRounding,
                previewTenders,
                pcOvershootBilled ? PaymentRoundingMode.CounterOnly : PaymentRoundingMode.BalanceOnly,
                issuedAt);
        }
        else if (pcChargeInvoice is not null && pcOvershootBilled)
        {
            var buffetOnly = InvoiceCalculator.Calculate(request with { TimeCharges = [] });
            var composed = ComposePcOvershootInvoice(pcChargeInvoice, buffetOnly);
            invoice = ApplyPaymentRounding(
                composed,
                effectivePaymentRounding,
                previewTenders,
                PaymentRoundingMode.CounterOnly,
                issuedAt);
        }
        else if (pcChargeInvoice is not null && (saleLines.Count > 0 || surchargeToman > 0))
        {
            var addOn = InvoiceCalculator.Calculate(request with { TimeCharges = [] });
            invoice = ApplyPaymentRounding(
                MergeBuffetWithPcPlay(pcChargeInvoice, addOn),
                paymentRounding,
                previewTenders,
                PaymentRoundingMode.CounterOnly,
                issuedAt);
        }
        else
        {
            var unroundedInvoice = InvoiceCalculator.Calculate(request);
            invoice = ApplyPaymentRounding(
                unroundedInvoice,
                paymentRounding,
                previewTenders,
                PaymentRoundingMode.CounterOnly,
                issuedAt);
        }

        var postSurcharge = surchargeInCollect ? 0 : surchargeToman;
        var (unrounded, rounding, collectible) = ApplyPostRoundSurcharge(invoice, postSurcharge, usingCollect, allocation);
        var servicesGross = invoice.ServicesGrossToman;
        if (surchargeInCollect)
        {
            servicesGross = MoneyMath.CheckedAdd(servicesGross, -surchargeToman);
        }

        return new MemberBillResult(
            unrounded,
            rounding,
            collectible,
            surchargeToman,
            invoice.TimeGrossToman,
            invoice.BuffetGrossToman,
            servicesGross,
            invoice.DiscountToman,
            billedToUtc,
            invoice,
            allocation,
            playSettlement,
            pricing,
            overshootAlert);
    }

    public static MemberBillResult ComputeBuffetOnly(
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        BranchRatesSnapshot rates,
        Guid? customerId,
        CustomerMemberEntity? member,
        BranchMemberSettingsEntity settings,
        PaymentRoundingPolicy paymentRounding,
        IReadOnlyList<Tender>? previewTenders = null,
        bool settleShortRemainderAsDebt = false)
    {
        var ladder = MemberSettingsMapper.LoadLadder(settings);
        var pricing = customerId is null || member is null ? null : MemberSettingsMapper.BuildPricing(member, settings, ladder);
        var discountPolicy = MemberSettingsMapper.LoadDiscountPolicy(settings);
        var buffet = OpenSaleMapper.ToBuffetLines(saleLines);
        var services = OpenSaleMapper.ToServiceLines(saleLines);
        var issuedAt = TehranTime.Ensure(DateTimeOffset.UtcNow);
        var request = new InvoiceRequest([], buffet, services, pricing, null, discountPolicy, RoundingPolicy.Off, issuedAt);

        // AC-3 / MI-3: buffet-only bills are never payment-rounded (even all-cash / Enabled).
        var buffetRounding = PaymentRoundingPolicy.Off;
        _ = paymentRounding;

        AllocationResult? allocation = null;
        Invoice invoice;
        var usingCollect = previewTenders is { Count: > 0 } && customerId is not null && member is not null;
        if (usingCollect && customerId is Guid cid && member is not null)
        {
            var wallets = new[] { MemberWalletMapper.ToMemberWallet(cid, member) };
            var pricedForDebt = InvoiceCalculator.Calculate(request);
            var previewRound = PaymentRounding.RoundForTenders(
                pricedForDebt.NetBeforeRoundingToman,
                buffetRounding,
                previewTenders!);
            var hasRoundingUplift = previewRound.RoundedPayableToman > pricedForDebt.NetBeforeRoundingToman;
            var debt = WalletShortRemainderSupport.ResolveEffectiveWalletDebtPolicy(
                settings,
                buffetRounding,
                settleShortRemainderAsDebt,
                hasRoundingUplift);
            var (collected, alloc) = InvoiceCalculator.Collect(
                request,
                previewTenders!,
                buffetRounding,
                wallets,
                debt);
            invoice = collected;
            allocation = alloc;
        }
        else
        {
            var unroundedInvoice = InvoiceCalculator.Calculate(request);
            invoice = ApplyPaymentRounding(
                unroundedInvoice,
                buffetRounding,
                previewTenders,
                PaymentRoundingMode.CounterOnly,
                issuedAt);
        }

        var (unrounded, rounding, collectible) = ApplyPostRoundSurcharge(invoice, 0, usingCollect, allocation);

        return new MemberBillResult(
            unrounded,
            rounding,
            collectible,
            0,
            invoice.TimeGrossToman,
            invoice.BuffetGrossToman,
            invoice.ServicesGrossToman,
            invoice.DiscountToman,
            issuedAt.UtcDateTime,
            invoice,
            allocation,
            null,
            pricing);
    }

    private static Invoice ApplyPaymentRounding(
        Invoice unrounded,
        PaymentRoundingPolicy paymentRounding,
        IReadOnlyList<Tender>? tenders,
        PaymentRoundingMode emptyTenderMode,
        DateTimeOffset issuedAt)
    {
        var mode = tenders is { Count: > 0 }
            ? PaymentRounding.ClassifyMode(tenders)
            : emptyTenderMode;
        var round = PaymentRounding.Round(unrounded.NetBeforeRoundingToman, paymentRounding, mode);
        var date = TehranTime.Date(issuedAt);
        var lines = new List<InvoiceLine>(unrounded.Lines.Count + 1);
        foreach (var line in unrounded.Lines)
        {
            if (line.Kind != InvoiceLineKind.Rounding)
            {
                lines.Add(line);
            }
        }

        if (round.RoundingDeltaToman != 0)
        {
            lines.Add(new InvoiceLine(InvoiceLineKind.Rounding, "Rounding", round.RoundingDeltaToman, date));
        }

        return unrounded with
        {
            Lines = lines,
            RoundingToman = round.RoundingDeltaToman,
            PayableToman = round.RoundedPayableToman,
        };
    }

    private static (long Unrounded, long Rounding, long Collectible) ApplyPostRoundSurcharge(
        Invoice invoice,
        long surchargeToman,
        bool usedCollect,
        AllocationResult? allocation)
    {
        var unrounded = MoneyMath.CheckedAdd(invoice.NetBeforeRoundingToman, surchargeToman);
        long collectible;
        long rounding;
        if (usedCollect && allocation is not null)
        {
            collectible = MoneyMath.CheckedAdd(allocation.PayableToman, surchargeToman);
            rounding = collectible - unrounded;
        }
        else
        {
            collectible = MoneyMath.CheckedAdd(invoice.PayableToman, surchargeToman);
            rounding = collectible - unrounded;
        }

        return (unrounded, rounding, collectible);
    }

    private static IReadOnlyList<TimeChargeLine> TimeChargeLinesFromCharge(SessionCharge charge)
    {
        var lines = TimeChargeLine.FromSession(charge);
        if (lines.Count == 0 || charge.Lines.Count == 0)
        {
            return lines;
        }

        var isPc = charge.Lines[0].GroupId is string g
            && (g == PilotSeed.PcNormalGroupId || g == PilotSeed.PcVipGroupId);
        if (!isPc)
        {
            return lines;
        }

        return lines.Select(l => l with { IsPcTime = true }).ToArray();
    }

    private static IReadOnlyList<TimeChargeLine> CollectableTimeLines(
        IReadOnlyList<TimeChargeLine> lines,
        Invoice pcChargeInvoice)
    {
        if (lines.Count == 0)
        {
            return lines;
        }

        var payable = pcChargeInvoice.PayableToman;
        if (lines.Count == 1)
        {
            return [lines[0] with { AmountToman = payable, IsPcTime = true }];
        }

        var gross = MoneyMath.CheckedSum(lines.Select(l => l.AmountToman));
        if (gross <= payable)
        {
            return lines.Select(l => l with { IsPcTime = true }).ToArray();
        }

        var scaled = new TimeChargeLine[lines.Count];
        var assigned = 0L;
        for (var i = 0; i < lines.Count; i++)
        {
            if (i == lines.Count - 1)
            {
                scaled[i] = lines[i] with { AmountToman = Math.Max(0, payable - assigned), IsPcTime = true };
                continue;
            }

            var share = gross == 0 ? 0 : MoneyMath.MulDiv(payable, lines[i].AmountToman, gross);
            scaled[i] = lines[i] with { AmountToman = share, IsPcTime = true };
            assigned += share;
        }

        return scaled;
    }

    /// <summary>
    /// Write-off rounding matrix: empty tenders → exact (Q2); ApplyToWallet false → exact (O16 F1);
    /// any Wallet → exact (O36/Q4); CounterOnly + ApplyToWallet → live policy (O35).
    /// </summary>
    private static PaymentRoundingPolicy SelectWriteOffPaymentRounding(
        bool pcWriteOff,
        PaymentRoundingPolicy paymentRounding,
        IReadOnlyList<Tender>? previewTenders)
    {
        if (!pcWriteOff)
        {
            return paymentRounding;
        }

        if (previewTenders is null
            || previewTenders.Count == 0
            || previewTenders.All(t => t.AmountToman <= 0))
        {
            return PaymentRoundingPolicy.Off;
        }

        if (!paymentRounding.ApplyToWallet)
        {
            return PaymentRoundingPolicy.Off;
        }

        var mode = PaymentRounding.ClassifyMode(previewTenders);
        if (mode is PaymentRoundingMode.BalanceOnly or PaymentRoundingMode.Mixed)
        {
            return PaymentRoundingPolicy.Off;
        }

        return paymentRounding;
    }

    private static Invoice ComposePcOvershootInvoice(Invoice play, Invoice addOn)
    {
        var lines = new List<InvoiceLine>();
        lines.AddRange(play.Lines);
        lines.AddRange(addOn.Lines.Where(l => l.Kind is InvoiceLineKind.Buffet or InvoiceLineKind.Service or InvoiceLineKind.Rounding));
        var discount = MoneyMath.CheckedAdd(play.DiscountToman, addOn.DiscountToman);
        var net = MoneyMath.CheckedAdd(play.NetBeforeRoundingToman, addOn.BuffetGrossToman + addOn.ServicesGrossToman - addOn.DiscountToman);
        var rounding = MoneyMath.CheckedAdd(play.RoundingToman, addOn.RoundingToman);
        var payable = MoneyMath.CheckedAdd(play.PayableToman, addOn.BuffetGrossToman + addOn.ServicesGrossToman - addOn.DiscountToman);
        payable = MoneyMath.CheckedAdd(payable, addOn.RoundingToman);
        return new Invoice(
            lines,
            play.TimeGrossToman,
            addOn.BuffetGrossToman,
            addOn.ServicesGrossToman,
            discount,
            net,
            rounding,
            payable,
            addOn.RejectedCode,
            play.GraceWaivedToman);
    }

    private static Invoice MergeBuffetWithPcPlay(Invoice play, Invoice addOn)
    {
        var lines = new List<InvoiceLine>();
        lines.AddRange(play.Lines);
        lines.AddRange(addOn.Lines);
        var net = MoneyMath.CheckedAdd(play.NetBeforeRoundingToman, addOn.BuffetGrossToman + addOn.ServicesGrossToman);
        var payable = MoneyMath.CheckedAdd(play.PayableToman, addOn.PayableToman);
        return new Invoice(
            lines,
            play.TimeGrossToman,
            addOn.BuffetGrossToman,
            addOn.ServicesGrossToman,
            MoneyMath.CheckedAdd(play.DiscountToman, addOn.DiscountToman),
            net,
            MoneyMath.CheckedAdd(play.RoundingToman, addOn.RoundingToman),
            payable,
            addOn.RejectedCode,
            play.GraceWaivedToman);
    }
}
