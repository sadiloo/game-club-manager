using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Services;
using GameClub.Server.Time;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed record BillAmounts(
    long UnroundedPayableToman,
    long RoundingToman,
    long CollectibleToman,
    long SurchargeToman,
    long TimeGrossToman,
    long BuffetGrossToman,
    long ServicesGrossToman,
    DateTime BilledToUtc,
    long DiscountToman = 0,
    MemberBillResult? Detail = null);

public sealed class BillCalculator(
    SessionBilling billing,
    RateConfigService rates,
    OperatorMemberContext memberContext,
    RoundingSettingsService roundingSettings)
{
    public async Task<BillAmounts> ComputeAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        long surchargeToman,
        IReadOnlyList<OpenSaleLineEntity>? saleLines,
        CancellationToken ct)
        => await ComputeCoreAsync(session, endUtc, surchargeToman, saleLines ?? [], ct);

    public Task<BillAmounts> ComputeAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        long surchargeToman,
        CancellationToken ct)
        => ComputeCoreAsync(session, endUtc, surchargeToman, [], ct);

    public Task<BillAmounts> ComputeBuffetOnlyAsync(IReadOnlyList<OpenSaleLineEntity> saleLines, CancellationToken ct)
        => ComputeBuffetOnlyAsync(saleLines, null, null, false, null, ct);

    public Task<BillAmounts> ComputeBuffetOnlyAsync(
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        Guid? customerId,
        IReadOnlyList<Tender>? previewTenders,
        CancellationToken ct)
        => ComputeBuffetOnlyAsync(saleLines, customerId, previewTenders, false, null, ct);

    public async Task<BillAmounts> ComputeBuffetOnlyAsync(
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        Guid? customerId,
        IReadOnlyList<Tender>? previewTenders,
        bool settleShortRemainderAsDebt,
        RoundingSettingsDto? liveRounding,
        CancellationToken ct)
    {
        var snapshot = await rates.LoadAsync(ct);
        var settings = await memberContext.LoadSettingsAsync(ct);
        var live = liveRounding ?? await roundingSettings.GetLiveAsync(ct);
        var policy = RoundingSettingsService.ToPaymentRoundingPolicy(live);
        CustomerMemberEntity? member = null;
        if (customerId is Guid id)
        {
            member = await memberContext.EnsureMemberAsync(id, ct);
        }

        return ToBillAmounts(MemberBillComposer.ComputeBuffetOnly(
            saleLines,
            snapshot,
            customerId,
            member,
            settings,
            policy,
            previewTenders,
            settleShortRemainderAsDebt));
    }

    public Task<BillAmounts> ComputeWithTendersAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        long surchargeToman,
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        IReadOnlyList<Tender> tenders,
        CancellationToken ct)
        => ComputeWithTendersAsync(session, endUtc, surchargeToman, saleLines, tenders, false, null, ct);

    public async Task<BillAmounts> ComputeWithTendersAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        long surchargeToman,
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        IReadOnlyList<Tender> tenders,
        bool settleShortRemainderAsDebt,
        RoundingSettingsDto? liveRounding,
        CancellationToken ct)
        => ToBillAmounts(await ComputeMemberAsync(
            session,
            endUtc,
            surchargeToman,
            saleLines,
            tenders,
            settleShortRemainderAsDebt,
            liveRounding,
            ct));

    private Task<BillAmounts> ComputeCoreAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        long surchargeToman,
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        CancellationToken ct)
        => ComputeWithTendersAsync(session, endUtc, surchargeToman, saleLines, [], false, null, ct);

    private async Task<MemberBillResult> ComputeMemberAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        long surchargeToman,
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        IReadOnlyList<Tender> previewTenders,
        bool settleShortRemainderAsDebt,
        RoundingSettingsDto? liveRounding,
        CancellationToken ct)
    {
        var snapshot = session.RateCardSnapshotId != 0
            ? await rates.LoadSnapshotAsync(session.RateCardSnapshotId, ct)
            : await rates.LoadAsync(ct);
        var charge = billing.BuildCharge(session, endUtc, snapshot);
        var settings = await memberContext.LoadSettingsAsync(ct);
        var live = liveRounding ?? await roundingSettings.GetLiveAsync(ct);
        var policy = RoundingSettingsService.ToPaymentRoundingPolicy(live);
        CustomerMemberEntity? member = null;
        if (session.CustomerId is Guid cid)
        {
            member = await memberContext.EnsureMemberAsync(cid, ct);
        }

        var applyPricing = session.Station?.Group?.Kind != StationKind.Pc || settings.ApplyDiscountsToPc;
        var stationKind = session.Station?.Group?.Kind ?? StationKind.Console;
        return MemberBillComposer.Compute(
            charge,
            snapshot,
            saleLines,
            surchargeToman,
            endUtc,
            session.CustomerId,
            member,
            settings,
            stationKind,
            policy,
            previewTenders.Count > 0 ? previewTenders : null,
            applyPricing,
            settleShortRemainderAsDebt);
    }

    private static BillAmounts ToBillAmounts(MemberBillResult result)
        => new(
            result.UnroundedPayableToman,
            result.RoundingToman,
            result.CollectibleToman,
            result.SurchargeToman,
            result.TimeGrossToman,
            result.BuffetGrossToman,
            result.ServicesGrossToman,
            result.BilledToUtc,
            result.DiscountToman,
            result);
}

public sealed class OperatorBillService(
    AppDbContext db,
    IClock clock,
    AuditService audit,
    BillCalculator calculator,
    SessionBilling billing,
    SessionCloser closer,
    OperatorPolicies policies,
    OperatorMemberContext memberContext,
    OperatorShiftGate shiftGate,
    RateConfigService rates,
    StationInternetStateService internetStates,
    RoundingSettingsService roundingSettings)
{
    private static IReadOnlyList<object> BuildBillSegments(
        PlaySessionEntity session,
        SessionCharge charge,
        BranchRatesSnapshot snapshot)
    {
        var isPcSession = session.Station?.Group?.Kind == StationKind.Pc
            || session.Segments.Any(s => s.Kind == StationKind.Pc);
        if (!isPcSession)
        {
            return BuildBillSegmentsByPlaySegment(session, charge, snapshot);
        }

        var segmentsByKey = session.Segments.ToDictionary(s => s.SegmentKey, StringComparer.Ordinal);
        return charge.Lines
            .OrderBy(l => l.Start)
            .Select(line =>
            {
                segmentsByKey.TryGetValue(line.SegmentId, out var segment);
                var hourly = line.HourlyRateToman;
                var minutes = line.BilledMinutes;
                var amount = line.AmountToman;
                var billedMinutes = (int)Math.Min(int.MaxValue, minutes);
                var startUtc = line.Start.UtcDateTime;
                var endUtc = line.End.UtcDateTime;
                string? displayLine;
                if (segment?.Kind == StationKind.Pc)
                {
                    var view = new PlaySegmentEntity
                    {
                        SegmentKey = segment.SegmentKey,
                        StationId = segment.StationId,
                        GroupId = segment.GroupId,
                        Mode = line.Mode,
                        PlayerCount = line.PlayerCount,
                        Kind = StationKind.Pc,
                        StartUtc = startUtc,
                        EndUtc = endUtc,
                        GameTitle = segment.GameTitle,
                    };
                    displayLine = PcInternetBillDisplay.FormatBillSegment(view, hourly, charge, billedMinutes, amount);
                }
                else if (segment is not null)
                {
                    displayLine = Ss14BillDisplay.FormatBillSegment(segment, hourly, charge);
                }
                else
                {
                    displayLine = null;
                }

                return (object)new
                {
                    segmentKey = line.SegmentId,
                    playerCount = line.PlayerCount,
                    mode = line.Mode.ToString(),
                    hourlyToman = hourly,
                    gameTitleName = segment?.GameTitle?.Name,
                    displayLine,
                    startUtc,
                    endUtc,
                    billedMinutes = minutes,
                    amountToman = amount,
                };
            })
            .ToList();
    }

    private static IReadOnlyList<object> BuildBillSegmentsByPlaySegment(
        PlaySessionEntity session,
        SessionCharge charge,
        BranchRatesSnapshot snapshot)
    {
        return session.Segments
            .OrderBy(s => s.StartUtc)
            .Select(s =>
            {
                var priced = charge.Lines.FirstOrDefault(l => l.SegmentId == s.SegmentKey);
                var hourly = DisplayHourlyToman(s, charge, snapshot);
                var minutes = priced?.BilledMinutes ?? 0;
                var amount = priced?.AmountToman ?? 0;
                var billedMinutes = (int)Math.Min(int.MaxValue, minutes);
                string? displayLine = s.Kind == StationKind.Pc
                    ? PcInternetBillDisplay.FormatBillSegment(s, hourly, charge, billedMinutes, amount)
                    : Ss14BillDisplay.FormatBillSegment(s, hourly, charge);
                return (object)new
                {
                    s.SegmentKey,
                    s.PlayerCount,
                    mode = s.Mode.ToString(),
                    hourlyToman = hourly,
                    gameTitleName = s.GameTitle?.Name,
                    displayLine,
                    startUtc = s.StartUtc,
                    endUtc = s.EndUtc,
                    billedMinutes = minutes,
                    amountToman = amount,
                };
            })
            .ToList();
    }

    private static long DisplayHourlyToman(
        PlaySegmentEntity segment,
        SessionCharge charge,
        BranchRatesSnapshot snapshot)
    {
        var direct = charge.Lines.FirstOrDefault(l => l.SegmentId == segment.SegmentKey);
        if (direct is not null)
        {
            return direct.HourlyRateToman;
        }

        if (segment.GameTitleId is not null && segment.GameHourlyRateToman is long gameRate and > 0)
        {
            return gameRate;
        }

        var sameGroup = charge.Lines.FirstOrDefault(l => l.GroupId == segment.GroupId);
        if (sameGroup is not null)
        {
            return sameGroup.HourlyRateToman;
        }

        var wall = TimeMapping.ToTehran(segment.StartUtc);
        return RateResolver.Resolve(
            snapshot.Card,
            SpecialDayCalendar.Empty,
            wall,
            segment.GroupId,
            segment.Mode,
            segment.PlayerCount).HourlyRateToman;
    }

    private static bool UsesWallet(IReadOnlyList<PaymentInput> payments)
        => payments.Any(p => OperatorPaymentMethods.Parse(p.Method) == PaymentMethod.Wallet);

    public async Task LockMemberWalletRowIfNeededAsync(Guid? customerId, IReadOnlyList<PaymentInput> payments, CancellationToken ct)
    {
        if (customerId is not Guid id || !UsesWallet(payments))
        {
            return;
        }

        await memberContext.ReloadMemberForUpdateAsync(id, ct);
    }
    /// <summary>Q6: change from allocation when present; else walk-in Split (N1).</summary>
    public static long ResolveChangeToman(
        AllocationResult? allocation,
        long collectibleToman,
        IReadOnlyList<PaymentInput> payments,
        Guid? customerId)
    {
        // QA FU-2: member allocation path never falls through to Split (walk-in only).
        if (allocation is not null)
        {
            return allocation is { IsValid: true, ChangeToman: > 0 } ? allocation.ChangeToman : 0;
        }

        if (payments.Count == 0 || collectibleToman < 0)
        {
            return 0;
        }

        var tenders = ToTenders(payments, customerId);
        var split = PaymentSplitter.Split(collectibleToman, tenders);
        return split.IsValid ? split.ChangeToman : 0;
    }

    private static List<Tender> ToTenders(IReadOnlyList<PaymentInput> payments, Guid? customerId)
        => payments.Select(p =>
        {
            var method = OperatorPaymentMethods.Parse(p.Method);
            var memberId = method == PaymentMethod.Wallet ? customerId?.ToString() : null;
            return new Tender(method, p.AmountToman, memberId);
        }).ToList();

    internal static ApiException StalePreviewException(BillAmounts recomputed, string freshToken)
        => new(
            StatusCodes.Status409Conflict,
            "stale_preview",
            BillingExceptionUserMessages.ForCode("stale_preview"))
        {
            Extras = new Dictionary<string, object>
            {
                ["unroundedPayableToman"] = recomputed.UnroundedPayableToman,
                ["roundingToman"] = recomputed.RoundingToman,
                ["collectibleToman"] = recomputed.CollectibleToman,
                ["previewToken"] = freshToken,
            },
        };

    private static IReadOnlyDictionary<string, object> BuildPaymentErrorExtras(
        long collectibleToman,
        MemberBillResult? detail,
        BillAmounts? amounts)
    {
        if (amounts is not null)
        {
            return new Dictionary<string, object>
            {
                ["unroundedPayableToman"] = amounts.UnroundedPayableToman,
                ["roundingToman"] = amounts.RoundingToman,
                ["collectibleToman"] = amounts.CollectibleToman,
            };
        }

        if (detail is not null)
        {
            return new Dictionary<string, object>
            {
                ["unroundedPayableToman"] = detail.UnroundedPayableToman,
                ["roundingToman"] = detail.RoundingToman,
                ["collectibleToman"] = detail.CollectibleToman,
            };
        }

        return new Dictionary<string, object>
        {
            ["collectibleToman"] = collectibleToman,
        };
    }

    private static ApiException PaymentInvalid(
        string message,
        long collectibleToman,
        MemberBillResult? detail,
        BillAmounts? amounts)
        => new(StatusCodes.Status400BadRequest, "payment_invalid", message)
        {
            Extras = BuildPaymentErrorExtras(collectibleToman, detail, amounts),
        };

    public void ValidatePayments(
        long collectibleToman,
        IReadOnlyList<PaymentInput> payments,
        MemberBillResult? detail = null,
        Guid? customerId = null,
        BillAmounts? amounts = null)
    {
        if (collectibleToman == 0)
        {
            if (payments.Count > 0 && payments.Any(p => p.AmountToman > 0))
            {
                var positiveTenders = payments
                    .Select(p => new Tender(OperatorPaymentMethods.Parse(p.Method), p.AmountToman))
                    .ToList();
                var positiveSplit = PaymentSplitter.Split(0, positiveTenders);
                if (!positiveSplit.IsValid)
                {
                    throw PaymentInvalid(
                        positiveSplit.Errors.FirstOrDefault()?.Message ?? "Invalid payment.",
                        collectibleToman,
                        detail,
                        amounts);
                }

                throw PaymentInvalid("At least one positive payment line is required.", collectibleToman, detail, amounts);
            }

            return;
        }

        if (payments.Count == 0 || payments.All(p => p.AmountToman <= 0))
        {
            throw PaymentInvalid("At least one positive payment line is required.", collectibleToman, detail, amounts);
        }

        var tenders = ToTenders(payments, customerId);
        if (detail?.Allocation is { IsValid: false } allocation)
        {
            throw PaymentInvalid(
                allocation.Errors.FirstOrDefault()?.Message ?? "Invalid payment.",
                collectibleToman,
                detail,
                amounts);
        }

        if (payments.Any(p => OperatorPaymentMethods.Parse(p.Method) == PaymentMethod.Wallet))
        {
            if (customerId is null)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "wallet_requires_member", "Wallet payment requires a linked member.");
            }

            if (detail is not { Allocation: { IsValid: true } alloc })
            {
                throw PaymentInvalid("Wallet allocation failed.", collectibleToman, detail, amounts);
            }

            var surchargeAlreadyInCollect = detail.SurchargeToman > 0
                && detail.InvoicePreview.Lines.Any(l =>
                    l.Kind == InvoiceLineKind.Service && l.AmountToman == detail.SurchargeToman);
            var allocPayable = MoneyMath.CheckedAdd(
                alloc.PayableToman,
                surchargeAlreadyInCollect ? 0 : detail.SurchargeToman);
            if (allocPayable != collectibleToman)
            {
                throw PaymentInvalid("Payable total does not match allocation.", collectibleToman, detail, amounts);
            }

            var tendered = payments.Sum(p => p.AmountToman);
            var isPo3Lift = alloc.LiftedTenderToman > 0
                && payments.All(p => OperatorPaymentMethods.Parse(p.Method) == PaymentMethod.Wallet)
                && alloc.LiftedTenderToman == allocPayable
                && tendered >= detail.UnroundedPayableToman
                && tendered < allocPayable;
            // N2: valid cash over-tender — tendered == payable + ChangeToman.
            var isCashOver = alloc.IsValid
                && alloc.ChangeToman > 0
                && tendered == allocPayable + alloc.ChangeToman;
            if (tendered != allocPayable && !isPo3Lift && !isCashOver)
            {
                throw PaymentInvalid("Tender total does not match payable.", collectibleToman, detail, amounts);
            }

            return;
        }

        foreach (var payment in payments)
        {
            var method = OperatorPaymentMethods.Parse(payment.Method);
            if (method is PaymentMethod.Wallet or PaymentMethod.PcBalance)
            {
                throw PaymentInvalid($"Unsupported method '{payment.Method}'.", collectibleToman, detail, amounts);
            }
        }

        var split = PaymentSplitter.Split(collectibleToman, tenders);
        if (!split.IsValid)
        {
            throw PaymentInvalid(
                split.Errors.FirstOrDefault()?.Message ?? "Invalid payment.",
                collectibleToman,
                detail,
                amounts);
        }
    }

    private async Task<IReadOnlyList<OpenSaleLineEntity>> LoadSaleLinesAsync(Guid sessionId, CancellationToken ct)
    {
        var sale = await db.OpenSales.AsNoTracking()
            .Include(o => o.Lines).ThenInclude(l => l.CatalogItem)
            .FirstOrDefaultAsync(o => o.SessionId == sessionId, ct);
        return sale?.Lines ?? [];
    }

    private async Task ApplyAmountsToBillAsync(PlaySessionEntity session, PendingBillEntity bill, CancellationToken ct)
    {
        var saleLines = await LoadSaleLinesAsync(session.Id, ct);
        var amounts = await calculator.ComputeAsync(session, bill.FrozenAtUtc, bill.SurchargeToman, saleLines, ct);
        bill.UnroundedPayableToman = amounts.UnroundedPayableToman;
        bill.RoundingToman = amounts.RoundingToman;
        bill.CollectibleToman = amounts.CollectibleToman;
        bill.TimeGrossToman = amounts.TimeGrossToman;
        bill.BuffetGrossToman = amounts.BuffetGrossToman;
        bill.ServicesGrossToman = amounts.ServicesGrossToman;
    }

    public sealed record PaymentInput(string Method, long AmountToman, string? DestinationCardId, string? Reference);

    public sealed record PaymentWire(string Method, System.Text.Json.JsonElement AmountToman, string? DestinationCardId, string? Reference);

    public static IReadOnlyList<PaymentInput> ParsePaymentWires(IReadOnlyList<PaymentWire>? wires)
    {
        if (wires is null)
        {
            return Array.Empty<PaymentInput>();
        }

        return wires.Select(w => new PaymentInput(
            w.Method,
            OperatorStrictMoneyJson.ParseMoney(w.AmountToman),
            w.DestinationCardId,
            w.Reference)).ToList();
    }

    public async Task<PendingBillEntity> OpenConsoleBillAsync(Guid sessionId, CancellationToken ct)
    {
        return await WithSessionBillLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Station!.Group!.Kind is not (StationKind.Console or StationKind.TimedTable))
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "not_console", "Bill open applies to consoles.");
            }

            if (session.Status is not SessionStatus.Open and not SessionStatus.Paused)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "invalid_state", "Session cannot open a bill.");
            }

            if (session.PendingBill is not null)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "bill_open", "Bill is already open.");
            }

            var frozenAt = clock.UtcNow.UtcDateTime;
            var revert = CaptureRevertState(session);
            ApplyPlayEnd(session, frozenAt);
            var saleLines = await LoadSaleLinesAsync(session.Id, innerCt);
            var amounts = await calculator.ComputeAsync(session, frozenAt, 0, saleLines, innerCt);
            var bill = new PendingBillEntity
            {
                Id = Guid.NewGuid(),
                SessionId = session.Id,
                FrozenAtUtc = frozenAt,
                OpenedAtUtc = frozenAt,
                UnroundedPayableToman = amounts.UnroundedPayableToman,
                RoundingToman = amounts.RoundingToman,
                CollectibleToman = amounts.CollectibleToman,
                TimeGrossToman = amounts.TimeGrossToman,
                BuffetGrossToman = amounts.BuffetGrossToman,
                ServicesGrossToman = amounts.ServicesGrossToman,
                Source = "console_bill",
                RevertStateJson = JsonSerializer.Serialize(revert),
            };
            session.Status = SessionStatus.BillOpen;
            session.PendingBill = bill;
            db.PendingBills.Add(bill);
            await audit.AppendAsync("bill.open", new { sessionId, frozenAt, revert }, innerCt);
            return bill;
        }, ct);
    }

    public async Task CancelConsoleBillAsync(Guid sessionId, CancellationToken ct)
    {
        await WithSessionBillLockAsync(sessionId, async (session, innerCt) =>
        {
            var isPc = session.Station?.Group?.Kind == StationKind.Pc;
            if (isPc && session.Status == SessionStatus.AwaitingPayment)
            {
                // L7: dismiss payment UI; station stays occupied until confirm — no resume/unlock.
                await audit.AppendAsync("bill.cancel", new { sessionId, pcAwaitingPayment = true }, innerCt);
                return;
            }

            if (session.Status != SessionStatus.BillOpen || session.PendingBill is null)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No open bill to cancel.");
            }

            var bill = session.PendingBill;
            db.PendingBills.Remove(bill);
            session.PendingBill = null;
            RestoreRevertState(session, bill);
            await audit.AppendAsync("bill.cancel", new { sessionId }, innerCt);
        }, ct);
    }

    public async Task AddSurchargeAsync(Guid sessionId, string? reason, CancellationToken ct)
    {
        await WithSessionBillLockAsync(sessionId, async (session, innerCt) =>
        {
            var bill = session.PendingBill
                ?? throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No open bill.");
            bill.SurchargeToman = MoneyMath.CheckedAdd(bill.SurchargeToman, 5_000);
            await ApplyAmountsToBillAsync(session, bill, innerCt);
            await audit.AppendAsync("bill.surcharge", new { sessionId, reason, bill.SurchargeToman }, innerCt);
        }, ct);
    }

    public async Task<InvoiceEntity> SettleSessionDuringCloseAsync(Guid sessionId, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync(
            """SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE""",
            sessionId);
        var session = await db.Sessions
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .Include(s => s.Segments)
            .Include(s => s.Pauses)
            .Include(s => s.PendingBill)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
        if (session.Status is SessionStatus.Open or SessionStatus.Paused)
        {
            await OpenBillForCloseSettleAsync(session, ct);
        }

        var bill = session.PendingBill
            ?? throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No bill for this session.");
        if (session.Status is not SessionStatus.BillOpen and not SessionStatus.AwaitingPayment)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "invalid_state", "Session is not awaiting settlement.");
        }

        var saleLines = await LoadSaleLinesAsync(session.Id, ct);
        var amounts = await calculator.ComputeAsync(session, bill.FrozenAtUtc, bill.SurchargeToman, saleLines, ct);
        var payments = new List<PaymentInput> { new("Cash", amounts.CollectibleToman, null, null) };
        var invoice = await ConfirmBillCoreAsync(session, bill, payments, amounts, saleLines, ct);
        await audit.AppendAsync("bill.confirm", new { sessionId, invoiceNumber = invoice.Number, collectible = invoice.CollectibleToman, atClose = true }, ct);
        return invoice;
    }

    public async Task<object> PreviewCloseSettleCollectibleAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .Include(s => s.Segments)
            .Include(s => s.Pauses)
            .Include(s => s.PendingBill)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
        if (session.Status == SessionStatus.Closed)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "invalid_state", "Session is already closed.");
        }

        if (session.PendingBill is PendingBillEntity existing)
        {
            var existingLines = await LoadSaleLinesAsync(sessionId, ct);
            var existingAmounts = await calculator.ComputeAsync(session, existing.FrozenAtUtc, existing.SurchargeToman, existingLines, ct);
            return new { collectibleToman = existingAmounts.CollectibleToman };
        }

        if (session.Status is not SessionStatus.Open and not SessionStatus.Paused)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No bill for this session.");
        }

        var endUtc = session.EndedAtUtc ?? clock.UtcNow.UtcDateTime;
        foreach (var seg in session.Segments.Where(s => s.EndUtc is null))
        {
            seg.EndUtc = endUtc;
        }

        var saleLines = await LoadSaleLinesAsync(sessionId, ct);
        var amounts = await calculator.ComputeAsync(session, endUtc, 0, saleLines, ct);
        return new { collectibleToman = amounts.CollectibleToman };
    }

    private async Task OpenBillForCloseSettleAsync(PlaySessionEntity session, CancellationToken ct)
    {
        if (session.PendingBill is not null)
        {
            return;
        }

        var endUtc = session.EndedAtUtc ?? clock.UtcNow.UtcDateTime;
        if (session.EndedAtUtc is null)
        {
            session.EndedAtUtc = endUtc;
            foreach (var seg in session.Segments.Where(s => s.EndUtc is null))
            {
                seg.EndUtc = endUtc;
            }
        }

        if (session.Station!.Group!.Kind is StationKind.Console or StationKind.TimedTable)
        {
            var frozenAt = endUtc;
            var revert = CaptureRevertState(session);
            ApplyPlayEnd(session, frozenAt);
            var saleLines = await LoadSaleLinesAsync(session.Id, ct);
            var amounts = await calculator.ComputeAsync(session, frozenAt, 0, saleLines, ct);
            var bill = new PendingBillEntity
            {
                Id = Guid.NewGuid(),
                SessionId = session.Id,
                FrozenAtUtc = frozenAt,
                OpenedAtUtc = frozenAt,
                UnroundedPayableToman = amounts.UnroundedPayableToman,
                RoundingToman = amounts.RoundingToman,
                CollectibleToman = amounts.CollectibleToman,
                TimeGrossToman = amounts.TimeGrossToman,
                BuffetGrossToman = amounts.BuffetGrossToman,
                ServicesGrossToman = amounts.ServicesGrossToman,
                Source = "close_settle",
                RevertStateJson = JsonSerializer.Serialize(revert),
            };
            session.Status = SessionStatus.BillOpen;
            session.PendingBill = bill;
            db.PendingBills.Add(bill);
        }
        else
        {
            _ = await CreatePcPendingBillAsync(session, endUtc, "close_settle", "close", ct);
            session.Status = SessionStatus.BillOpen;
        }
    }

    private async Task<InvoiceEntity> ConfirmBillCoreAsync(
        PlaySessionEntity session,
        PendingBillEntity bill,
        IReadOnlyList<PaymentInput> payments,
        BillAmounts amounts,
        IReadOnlyList<OpenSaleLineEntity> saleLines,
        CancellationToken ct)
    {
        ValidatePayments(amounts.CollectibleToman, payments, amounts.Detail, session.CustomerId, amounts);
        return await closer.FinalizeFromPendingAsync(session, bill, payments, amounts, ct);
    }

    public Task<(InvoiceEntity Invoice, long ChangeToman)> ConfirmBillAsync(Guid sessionId, IReadOnlyList<PaymentWire> wires, CancellationToken ct)
        => ConfirmBillAsync(sessionId, ParsePaymentWires(wires), null, false, ct);

    public Task<(InvoiceEntity Invoice, long ChangeToman)> ConfirmBillAsync(
        Guid sessionId,
        IReadOnlyList<PaymentWire> wires,
        string? previewToken,
        bool settleShortRemainderAsDebt,
        CancellationToken ct)
        => ConfirmBillAsync(sessionId, ParsePaymentWires(wires), previewToken, settleShortRemainderAsDebt, ct);

    public Task<(InvoiceEntity Invoice, long ChangeToman)> ConfirmBillAsync(Guid sessionId, IReadOnlyList<PaymentInput> payments, CancellationToken ct)
        => ConfirmBillAsync(sessionId, payments, null, false, ct);

    public async Task<(InvoiceEntity Invoice, long ChangeToman)> ConfirmBillAsync(
        Guid sessionId,
        IReadOnlyList<PaymentInput> payments,
        string? previewToken,
        bool settleShortRemainderAsDebt,
        CancellationToken ct)
    {
        return await WithSessionBillLockAsync(sessionId, async (session, innerCt) =>
        {
            var bill = session.PendingBill
                ?? throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No bill awaiting confirmation.");
            if (session.Status is not SessionStatus.BillOpen and not SessionStatus.AwaitingPayment)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "invalid_state", "Session is not awaiting payment.");
            }

            var saleLines = await LoadSaleLinesAsync(session.Id, innerCt);
            await LockMemberWalletRowIfNeededAsync(session.CustomerId, payments, innerCt);
            var live = await roundingSettings.GetLiveAsync(innerCt);
            var tenders = ToTenders(payments, session.CustomerId);
            var amounts = await calculator.ComputeWithTendersAsync(
                session,
                bill.FrozenAtUtc,
                bill.SurchargeToman,
                saleLines,
                tenders,
                settleShortRemainderAsDebt,
                live,
                innerCt);
            var writeOffSettings = await memberContext.LoadSettingsAsync(innerCt);
            var currentToken = RoundingSettingsService.ComputePreviewToken(
                live,
                "session",
                bill.Id,
                bill.FrozenAtUtc,
                amounts.UnroundedPayableToman,
                writeOffSettings.PcOvershootWriteOffEnabled,
                writeOffSettings.PcOvershootWriteOffCapToman, session.CustomerId);
            if (previewToken is not null
                && !string.Equals(previewToken, currentToken, StringComparison.Ordinal))
            {
                throw StalePreviewException(amounts, currentToken);
            }

            WalletShortRemainderSupport.RejectSettleDebtIfForbidden(
                settleShortRemainderAsDebt,
                live.AllowWalletShortBalanceDebt,
                amounts);
            ValidatePayments(amounts.CollectibleToman, payments, amounts.Detail, session.CustomerId, amounts);

            var changeToman = ResolveChangeToman(
                amounts.Detail?.Allocation,
                amounts.CollectibleToman,
                payments,
                session.CustomerId);
            var invoice = await closer.FinalizeFromPendingAsync(session, bill, payments, amounts, innerCt);
            await audit.AppendAsync("bill.confirm", new { sessionId, invoiceNumber = invoice.Number, collectible = invoice.CollectibleToman }, innerCt);
            return (invoice, changeToman);
        }, ct);
    }

    public async Task<PendingBillEntity> CreatePcPendingBillAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        string source,
        string? stopReason,
        CancellationToken ct)
    {
        var existing = session.PendingBill
            ?? await db.PendingBills.FirstOrDefaultAsync(b => b.SessionId == session.Id, ct);
        if (existing is not null)
        {
            session.PendingBill = existing;
            session.Status = SessionStatus.AwaitingPayment;
            return existing;
        }

        ApplyPlayEnd(session, endUtc);
        var saleLines = await LoadSaleLinesAsync(session.Id, ct);
        var amounts = await calculator.ComputeAsync(session, endUtc, 0, saleLines, ct);
        if (amounts.Detail?.OvershootAlert is { } alert)
        {
            await audit.AppendAsync("pc_overshoot", new { sessionId = session.Id, alert.Code, alert.AmountToman, alert.Message }, ct);
        }

        var desiredVersion = await internetStates.BumpDesiredAsync(
            session.StationId,
            desiredOn: true,
            endUtc,
            userId: null,
            "session_end",
            session.Id,
            ct);
        await audit.AppendAsync(
            "internet.auto_on",
            new { stationId = session.StationId, sessionId = session.Id, reason = source, desiredVersion },
            ct);

        var bill = new PendingBillEntity
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            FrozenAtUtc = endUtc,
            OpenedAtUtc = clock.UtcNow.UtcDateTime,
            UnroundedPayableToman = amounts.UnroundedPayableToman,
            RoundingToman = amounts.RoundingToman,
            CollectibleToman = amounts.CollectibleToman,
            TimeGrossToman = amounts.TimeGrossToman,
            BuffetGrossToman = amounts.BuffetGrossToman,
            ServicesGrossToman = amounts.ServicesGrossToman,
            Source = source,
            StopReason = stopReason,
        };
        session.Status = SessionStatus.AwaitingPayment;
        session.PendingBill = bill;
        db.PendingBills.Add(bill);
        return bill;
    }

    public async Task<PendingBillEntity> CreateMachineStopPendingBillAsync(
        PlaySessionEntity session,
        DateTime endUtc,
        CancellationToken ct)
    {
        ApplyPlayEnd(session, endUtc);
        var saleLines = await LoadSaleLinesAsync(session.Id, ct);
        var amounts = await calculator.ComputeAsync(session, endUtc, 0, saleLines, ct);
        var bill = new PendingBillEntity
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            FrozenAtUtc = endUtc,
            OpenedAtUtc = clock.UtcNow.UtcDateTime,
            UnroundedPayableToman = amounts.UnroundedPayableToman,
            RoundingToman = amounts.RoundingToman,
            CollectibleToman = amounts.CollectibleToman,
            TimeGrossToman = amounts.TimeGrossToman,
            BuffetGrossToman = amounts.BuffetGrossToman,
            ServicesGrossToman = amounts.ServicesGrossToman,
            Source = "console_stop",
            StopReason = "stop",
        };
        session.Status = SessionStatus.AwaitingPayment;
        session.PendingBill = bill;
        db.PendingBills.Add(bill);
        return bill;
    }

    public Task<object> PreviewBillAsync(Guid sessionId, IReadOnlyList<PaymentWire> wires, CancellationToken ct)
        => PreviewBillAsync(sessionId, ParsePaymentWires(wires), ct);

    public async Task<object> PreviewBillAsync(
        Guid sessionId,
        IReadOnlyList<PaymentInput> payments,
        CancellationToken ct)
    {
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Customer)
            .Include(s => s.Segments).ThenInclude(seg => seg.GameTitle)
            .Include(s => s.Pauses)
            .Include(s => s.PendingBill)
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
        var bill = session.PendingBill
            ?? throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No bill for this session.");
        var saleLines = await db.OpenSales.AsNoTracking()
            .Include(o => o.Lines).ThenInclude(l => l.CatalogItem)
            .Where(o => o.SessionId == sessionId)
            .SelectMany(o => o.Lines)
            .ToListAsync(ct);
        var live = await roundingSettings.GetLiveAsync(ct);
        var tenders = ToTenders(payments, session.CustomerId);
        var amounts = await calculator.ComputeWithTendersAsync(
            session,
            bill.FrozenAtUtc,
            bill.SurchargeToman,
            saleLines,
            tenders,
            false,
            live,
            ct);
        var writeOffSettings = await memberContext.LoadSettingsAsync(ct);
        var previewToken = RoundingSettingsService.ComputePreviewToken(
            live,
            "session",
            bill.Id,
            bill.FrozenAtUtc,
            amounts.UnroundedPayableToman,
            writeOffSettings.PcOvershootWriteOffEnabled,
            writeOffSettings.PcOvershootWriteOffCapToman, session.CustomerId);
        var shortRemainderToman = WalletShortRemainderSupport.GetShortRemainderToman(amounts.Detail);
        var charge = await billing.BuildChargeAsync(session, bill.FrozenAtUtc, ct);
        var snapshot = session.RateCardSnapshotId != 0
            ? await rates.LoadSnapshotAsync(session.RateCardSnapshotId, ct)
            : await rates.LoadAsync(ct);
        var segments = BuildBillSegments(session, charge, snapshot);
        var sale = await db.OpenSales.AsNoTracking()
            .Include(o => o.Lines).ThenInclude(l => l.CatalogItem)
            .FirstOrDefaultAsync(o => o.SessionId == sessionId, ct);
        var (levelDiscountToman, birthdayDiscountToman) = SplitMemberDiscounts(amounts.Detail);
        var writeOffToman = amounts.Detail?.InvoicePreview.Lines
            .Where(l => l.Kind == InvoiceLineKind.WriteOff)
            .Sum(l => -l.AmountToman) ?? 0L;
        var overshootAlert = amounts.Detail?.OvershootAlert is { } alert
            ? new { alert.Code, alert.AmountToman, alert.Message }
            : null;
        return new
        {
            bill.SessionId,
            playerCount = session.PlayerCount,
            groupId = session.Station!.GroupId,
            unroundedPayableToman = amounts.UnroundedPayableToman,
            roundingToman = amounts.RoundingToman,
            collectibleToman = amounts.CollectibleToman,
            changeToman = ResolveChangeToman(amounts.Detail?.Allocation, amounts.CollectibleToman, payments, session.CustomerId),
            previewToken,
            shortRemainderToman,
            allowWalletShortBalanceDebt = live.AllowWalletShortBalanceDebt,
            surchargeToman = bill.SurchargeToman,
            timeGrossToman = amounts.TimeGrossToman,
            buffetGrossToman = amounts.BuffetGrossToman,
            servicesGrossToman = amounts.ServicesGrossToman,
            levelDiscountToman,
            birthdayDiscountToman,
            writeOffToman,
            overshootAlert,
            saleLines = sale is null ? Array.Empty<SaleLineDto>() : OpenSaleMapper.ToDtos(sale.Lines),
            frozenAtUtc = bill.FrozenAtUtc,
            source = bill.Source,
            stopReason = bill.StopReason,
            segments,
            linkedCustomer = CustomerMapper.ToLinkedChip(session.Customer),
        };
    }

    public async Task<object> GetBillDetailAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Customer)
            .Include(s => s.Segments).ThenInclude(seg => seg.GameTitle)
            .Include(s => s.Pauses)
            .Include(s => s.PendingBill)
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
        var bill = session.PendingBill
            ?? throw new ApiException(StatusCodes.Status409Conflict, "no_bill", "No bill for this session.");
        var charge = await billing.BuildChargeAsync(session, bill.FrozenAtUtc, ct);
        var snapshot = session.RateCardSnapshotId != 0
            ? await rates.LoadSnapshotAsync(session.RateCardSnapshotId, ct)
            : await rates.LoadAsync(ct);
        var segments = BuildBillSegments(session, charge, snapshot);
        var sale = await db.OpenSales.AsNoTracking()
            .Include(o => o.Lines).ThenInclude(l => l.CatalogItem)
            .FirstOrDefaultAsync(o => o.SessionId == sessionId, ct);
        var saleLines = sale?.Lines.ToList() ?? [];
        var amounts = await calculator.ComputeAsync(session, bill.FrozenAtUtc, bill.SurchargeToman, saleLines, ct);
        var (levelDiscountToman, birthdayDiscountToman) = SplitMemberDiscounts(amounts.Detail);
        var writeOffToman = amounts.Detail?.InvoicePreview.Lines
            .Where(l => l.Kind == InvoiceLineKind.WriteOff)
            .Sum(l => -l.AmountToman) ?? 0L;
        var overshootAlert = amounts.Detail?.OvershootAlert is { } alert
            ? new { alert.Code, alert.AmountToman, alert.Message }
            : null;
        return new
        {
            bill.SessionId,
            playerCount = session.PlayerCount,
            groupId = session.Station!.GroupId,
            unroundedPayableToman = amounts.UnroundedPayableToman,
            roundingToman = amounts.RoundingToman,
            collectibleToman = amounts.CollectibleToman,
            surchargeToman = bill.SurchargeToman,
            timeGrossToman = amounts.TimeGrossToman,
            buffetGrossToman = amounts.BuffetGrossToman,
            servicesGrossToman = amounts.ServicesGrossToman,
            levelDiscountToman,
            birthdayDiscountToman,
            writeOffToman,
            overshootAlert,
            saleLines = sale is null ? Array.Empty<SaleLineDto>() : OpenSaleMapper.ToDtos(sale.Lines),
            frozenAtUtc = bill.FrozenAtUtc,
            source = bill.Source,
            stopReason = bill.StopReason,
            segments,
            linkedCustomer = CustomerMapper.ToLinkedChip(session.Customer),
        };
    }

    public async Task<PendingBillEntity?> GetPendingAsync(Guid sessionId, CancellationToken ct)
        => await db.PendingBills.AsNoTracking().FirstOrDefaultAsync(b => b.SessionId == sessionId, ct);

    private static void ApplyPlayEnd(PlaySessionEntity session, DateTime endUtc)
    {
        var isPc = session.Station?.Group?.Kind == StationKind.Pc
            || session.Segments.Any(s => s.Kind == StationKind.Pc);
        foreach (var seg in session.Segments.Where(s => s.EndUtc is null))
        {
            seg.EndUtc = isPc ? (seg.StartUtc > endUtc ? seg.StartUtc : endUtc) : endUtc;
        }

        foreach (var pause in session.Pauses.Where(p => p.EndUtc is null))
        {
            pause.EndUtc = endUtc;
        }

        session.EndedAtUtc = endUtc;
    }

    private sealed record RevertSnapshot(string Status, List<SegmentRevert> Segments, List<PauseRevert> Pauses);

    private sealed record SegmentRevert(long Id, DateTime? EndUtc);

    private sealed record PauseRevert(long Id, DateTime? EndUtc);

    private static RevertSnapshot CaptureRevertState(PlaySessionEntity session)
        => new(
            session.Status.ToString(),
            session.Segments.Select(s => new SegmentRevert(s.Id, s.EndUtc)).ToList(),
            session.Pauses.Select(p => new PauseRevert(p.Id, p.EndUtc)).ToList());

    private static void RestoreRevertState(PlaySessionEntity session, PendingBillEntity bill)
    {
        if (string.IsNullOrWhiteSpace(bill.RevertStateJson))
        {
            return;
        }

        var revert = JsonSerializer.Deserialize<RevertSnapshot>(bill.RevertStateJson)
            ?? throw new ApiException(StatusCodes.Status500InternalServerError, "revert_missing", "Bill revert state is missing.");
        session.Status = Enum.Parse<SessionStatus>(revert.Status);
        session.EndedAtUtc = null;
        foreach (var seg in revert.Segments)
        {
            session.Segments.First(s => s.Id == seg.Id).EndUtc = seg.EndUtc;
        }

        foreach (var pause in revert.Pauses)
        {
            session.Pauses.First(p => p.Id == pause.Id).EndUtc = pause.EndUtc;
        }
    }

    private async Task<T> WithSessionBillLockAsync<T>(
        Guid sessionId,
        Func<PlaySessionEntity, CancellationToken, Task<T>> action,
        CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                await shiftGate.EnsureOpenShiftForMoneyAsync(ct);
                await db.Database.ExecuteSqlRawAsync(
                    """SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE NOWAIT""",
                    sessionId);
            }
            catch (Exception ex) when (PostgresErrors.IsLockNotAvailable(ex) || PostgresErrors.IsDeadlock(ex))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "session_busy", "Session is being updated.");
            }

            var session = await db.Sessions
                .Include(s => s.Station)!.ThenInclude(st => st!.Group)
                .Include(s => s.Segments)
                .Include(s => s.Pauses)
                .Include(s => s.PendingBill)
                .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
            try
            {
                var result = await action(session, ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            }
            catch (DbUpdateConcurrencyException) when (policies.ConcurrentBillActionReturns409)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "stale_bill", "Bill was updated elsewhere; refresh and retry.");
            }
            catch (Exception ex) when (PostgresErrors.IsDeadlock(ex))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "session_busy", "Session is being updated.");
            }
        });
    }

    private Task WithSessionBillLockAsync(
        Guid sessionId,
        Func<PlaySessionEntity, CancellationToken, Task> action,
        CancellationToken ct)
        => WithSessionBillLockAsync(sessionId, async (s, inner) =>
        {
            await action(s, inner);
            return false;
        }, ct);

    private static (long Level, long Birthday) SplitMemberDiscounts(MemberBillResult? detail)
    {
        if (detail?.InvoicePreview is not { } preview)
        {
            return (0, 0);
        }

        long level = 0;
        long birthday = 0;
        foreach (var line in preview.Lines.Where(l => l.Kind == InvoiceLineKind.Discount))
        {
            var amount = -line.AmountToman;
            if (line.Description.Contains("Birthday", StringComparison.OrdinalIgnoreCase))
            {
                birthday = MoneyMath.CheckedAdd(birthday, amount);
            }
            else
            {
                level = MoneyMath.CheckedAdd(level, amount);
            }
        }

        return (level, birthday);
    }
}

internal sealed record AwaitingBillTileItem(
    Guid SessionId,
    DateTime StartedAtUtc,
    DateTime FrozenAtUtc,
    long CollectibleToman);

public sealed class OperatorGridService(
    AppDbContext db,
    SessionService sessions,
    IClock clock,
    RateConfigService rates,
    IKioskServerProcessStartClock processStartClock)
{
    public async Task<IReadOnlyList<object>> GetGridAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var rateLines = await db.RateLines.AsNoTracking().ToListAsync(ct);
        var internetStates = await db.StationInternetStates.AsNoTracking().ToDictionaryAsync(s => s.StationId, ct);
        var kioskDevices = await db.KioskDevices.AsNoTracking().Where(d => !d.IsRevoked).ToListAsync(ct);
        var stations = await db.Stations.AsNoTracking()
            .Include(s => s.Group)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Id)
            .ToListAsync(ct);
        var openFreeRows = await db.KioskFreeUses.AsNoTracking()
            .Where(r => r.EndedAtUtc == null)
            .ToListAsync(ct);
        var deviceIds = openFreeRows.Select(r => r.KioskDeviceId).Distinct().ToList();
        var lastSeenByDevice = deviceIds.Count == 0
            ? new Dictionary<Guid, DateTime?>()
            : await db.KioskDevices.AsNoTracking()
                .Where(d => deviceIds.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, d => d.LastSeenUtc, ct);
        var openFreeUses = openFreeRows.ToDictionary(
            r => r.StationId,
            r => KioskFreeUseReadModel.ForOpenRow(
                r,
                lastSeenByDevice.GetValueOrDefault(r.KioskDeviceId),
                now));

        var openSessions = await db.Sessions.AsNoTracking()
            .Include(s => s.PendingBill)
            .Include(s => s.Customer)
            .Include(s => s.CurrentGameTitle)
            .Where(s => s.Status != SessionStatus.Closed)
            .ToListAsync(ct);
        var byStation = openSessions
            .GroupBy(s => s.StationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var tiles = new List<object>();
        foreach (var station in stations)
        {
            if (!byStation.TryGetValue(station.Id, out var onStation))
            {
                var idleStatus = openFreeUses.ContainsKey(station.Id)
                    ? "FreeUse"
                    : station.OperationalState switch
                    {
                        StationOperationalState.Broken => "Broken",
                        StationOperationalState.Reserved => "Reserved",
                        _ => "Free",
                    };
                var idleInet = BuildInternetFields(station, null, null, internetStates, kioskDevices, rateLines, now);
                tiles.Add(new
                {
                    id = station.Id,
                    station.Name,
                    station.GroupId,
                    groupKind = station.Group?.Kind.ToString(),
                    station.DefaultPlayerCount,
                    mode = station.DefaultPlayMode.ToString(),
                    defaultPlayMode = station.DefaultPlayMode.ToString(),
                    operationalState = station.OperationalState.ToString(),
                    status = idleStatus,
                    amountToman = (long?)null,
                    sessionId = (Guid?)null,
                    currentGameTitleId = (int?)null,
                    currentGameTitleName = (string?)null,
                    freeUse = openFreeUses.TryGetValue(station.Id, out var fu)
                        ? (object)new
                        {
                            startedAtUtc = fu.StartedAtUtc,
                            lastContactUtc = fu.LastContactUtc,
                            noContact = fu.NoContact,
                        }
                        : null,
                    internetOn = idleInet.InternetOn,
                    internetDesiredOn = idleInet.InternetDesiredOn,
                    internetPending = idleInet.InternetPending,
                    internetError = idleInet.InternetError,
                    kioskConnected = idleInet.KioskConnected,
                    kioskLastSeenUtc = idleInet.KioskLastSeenUtc,
                    internetToggleAllowed = idleInet.InternetToggleAllowed,
                    offlineRateAvailable = idleInet.OfflineRateAvailable,
                    snapshotOfflineRatesMissing = !idleInet.SnapshotHasOfflineRates,
                    nextHourlyToman = idleInet.NextHourlyToman,
                    nextBand = idleInet.NextBand,
                    awaitingBills = Array.Empty<AwaitingBillTileItem>(),
                });
                continue;
            }

            var session = PickTileSession(onStation);
            var status = MapStatus(session);
            long? amount = null;
            if (status is "Playing" or "Paused")
            {
                var loaded = await db.Sessions
                    .Include(s => s.Station)!.ThenInclude(st => st!.Group)
                    .Include(s => s.Segments)
                    .Include(s => s.Pauses)
                    .FirstAsync(s => s.Id == session.Id, ct);
                amount = await sessions.LiveAmountAsync(loaded, ct);
            }
            else if (session.PendingBill is not null)
            {
                amount = session.PendingBill.CollectibleToman;
            }

            Guid? openSaleId = null;
            if (status is "Playing" or "Paused")
            {
                openSaleId = await db.OpenSales.AsNoTracking()
                    .Where(o => o.SessionId == session.Id)
                    .Select(o => (Guid?)o.Id)
                    .FirstOrDefaultAsync(ct);
            }

            var playInet = BuildInternetFields(
                station,
                session,
                await LoadSessionSnapshotAsync(session, ct),
                internetStates,
                kioskDevices,
                rateLines,
                now);
            tiles.Add(new
            {
                id = station.Id,
                station.Name,
                station.GroupId,
                groupKind = station.Group?.Kind.ToString(),
                station.DefaultPlayerCount,
                mode = session.Mode.ToString(),
                defaultPlayMode = station.DefaultPlayMode.ToString(),
                playMode = session.Mode.ToString(),
                playerCount = session.PlayerCount,
                operationalState = station.OperationalState.ToString(),
                status,
                amountToman = amount,
                sessionId = session.Id,
                rowVersion = session.RowVersion,
                openSaleId,
                linkedCustomer = CustomerMapper.ToLinkedChip(session.Customer),
                currentGameTitleId = session.CurrentGameTitleId,
                currentGameTitleName = session.CurrentGameTitle?.Name,
                currentGameRatedPlayerCounts = await ResolveGameRatedPlayerCountsAsync(session, ct),
                internetOn = playInet.InternetOn,
                internetDesiredOn = playInet.InternetDesiredOn,
                internetPending = playInet.InternetPending,
                internetError = playInet.InternetError,
                kioskConnected = playInet.KioskConnected,
                kioskLastSeenUtc = playInet.KioskLastSeenUtc,
                internetToggleAllowed = playInet.InternetToggleAllowed,
                offlineRateAvailable = playInet.OfflineRateAvailable,
                snapshotOfflineRatesMissing = !playInet.SnapshotHasOfflineRates,
                nextHourlyToman = playInet.NextHourlyToman,
                nextBand = playInet.NextBand,
                awaitingBills = SelectAwaitingBills(onStation, session.Id),
            });
        }

        tiles.Add(new
        {
            id = BuffetSaleConstants.VirtualStationId,
            name = "بوفه",
            groupId = BuffetSaleConstants.VirtualGroupId,
            defaultPlayerCount = 0,
            mode = "BuffetOnly",
            status = "Buffet only",
            amountToman = (long?)null,
            sessionId = (Guid?)null,
            openSaleId = (Guid?)null,
            awaitingBills = Array.Empty<AwaitingBillTileItem>(),
        });

        return tiles;
    }

    private async Task<int[]?> ResolveGameRatedPlayerCountsAsync(PlaySessionEntity session, CancellationToken ct)
    {
        if (session.CurrentGameTitleId is not int gameId)
        {
            return null;
        }

        var mode = session.Mode.ToString();
        var lines = await db.GameRateLines.AsNoTracking()
            .Where(r => r.GameTitleId == gameId && r.PlayMode == mode && r.HourlyToman > 0)
            .ToListAsync(ct);
        if (lines.Count == 0)
        {
            return Array.Empty<int>();
        }

        if (session.Mode == PlayMode.Online)
        {
            return [session.PlayerCount];
        }

        return lines
            .Where(r => r.PlayerCount is int)
            .Select(r => r.PlayerCount!.Value)
            .Distinct()
            .OrderBy(x => x)
            .ToArray();
    }

    internal static IReadOnlyList<AwaitingBillTileItem> SelectAwaitingBills(
        IReadOnlyList<PlaySessionEntity> onStation,
        Guid primarySessionId)
    {
        static bool IsWaitingBill(PlaySessionEntity s) =>
            (s.Status is SessionStatus.AwaitingPayment or SessionStatus.BillOpen)
            && s.PendingBill is not null;

        return onStation
            .Where(s => IsWaitingBill(s) && s.Id != primarySessionId)
            .OrderBy(s => s.StartedAtUtc)
            .ThenBy(s => s.Id)
            .Select(s => new AwaitingBillTileItem(
                s.Id,
                s.StartedAtUtc,
                s.PendingBill!.FrozenAtUtc,
                s.PendingBill!.CollectibleToman))
            .ToList();
    }

    private static PlaySessionEntity PickTileSession(IReadOnlyList<PlaySessionEntity> onStation)
    {
        if (onStation.Count == 1)
        {
            return onStation[0];
        }

        static int Priority(SessionStatus status) => status switch
        {
            SessionStatus.Open => 0,
            SessionStatus.Paused => 1,
            SessionStatus.BillOpen => 2,
            SessionStatus.AwaitingPayment => 3,
            SessionStatus.ManualSettle => 4,
            _ => 5,
        };

        return onStation
            .OrderBy(s => Priority(s.Status))
            .ThenByDescending(s => s.StartedAtUtc)
            .First();
    }

    private static string MapStatus(PlaySessionEntity session) => session.Status switch
    {
        SessionStatus.Open => "Playing",
        SessionStatus.Paused => "Paused",
        SessionStatus.BillOpen or SessionStatus.AwaitingPayment => "Waiting for payment",
        SessionStatus.ManualSettle => "Manual settle",
        _ => "Free",
    };

    private async Task<BranchRatesSnapshot?> LoadSessionSnapshotAsync(PlaySessionEntity session, CancellationToken ct)
    {
        if (session.RateCardSnapshotId == 0)
        {
            return null;
        }

        return await rates.LoadSnapshotAsync(session.RateCardSnapshotId, ct);
    }

    private InternetGridFields BuildInternetFields(
        StationEntity station,
        PlaySessionEntity? session,
        BranchRatesSnapshot? sessionSnapshot,
        IReadOnlyDictionary<string, StationInternetStateEntity> internetStates,
        IReadOnlyList<KioskDeviceEntity> kioskDevices,
        IReadOnlyList<RateLineEntity> rateLines,
        DateTime now)
    {
        if (station.Group?.Kind != StationKind.Pc)
        {
            return InternetGridFields.Empty;
        }

        internetStates.TryGetValue(station.Id, out var inet);
        var device = kioskDevices.Where(d => d.StationId == station.Id)
            .OrderByDescending(d => d.PairedAtUtc)
            .FirstOrDefault();
        var kioskConnected = KioskLastSeenConnectivity.IsConnected(
            device?.LastSeenUtc,
            now,
            processStartClock.ProcessStartedUtc);
        var pending = inet is null || StationInternetStateService.IsPending(inet);
        var offlineRateAvailable = PcRateCardSupport.HasOfflineRates(rateLines, station.GroupId);
        var snapshotHasOffline = sessionSnapshot is not null
            && PcRateCardSupport.HasOfflineRates(sessionSnapshot.Card, station.GroupId);
        bool? internetOn = session is null || session.Status is not (SessionStatus.Open or SessionStatus.Paused)
            ? null
            : session.Mode == PlayMode.Online;
        string? nextBand = null;
        long? nextHourly = null;
        if (session is not null && sessionSnapshot is not null && session.Status == SessionStatus.Open)
        {
            var targetMode = session.Mode == PlayMode.Online ? PlayMode.Offline : PlayMode.Online;
            if (targetMode == PlayMode.Offline && !snapshotHasOffline)
            {
                nextHourly = null;
                nextBand = null;
            }
            else
            {
                (nextHourly, nextBand) = PcInternetRatePreview.Resolve(
                    sessionSnapshot.Card,
                    station.GroupId,
                    targetMode,
                    now);
            }
        }

        var toggleAllowed = session?.Status == SessionStatus.Open
            && offlineRateAvailable
            && snapshotHasOffline
            && session.PendingBill is null;
        return new InternetGridFields(
            internetOn,
            inet?.DesiredOn ?? true,
            pending,
            inet?.LastError,
            kioskConnected,
            device?.LastSeenUtc,
            toggleAllowed,
            offlineRateAvailable,
            snapshotHasOffline,
            nextHourly,
            nextBand);
    }

    private sealed record InternetGridFields(
        bool? InternetOn,
        bool InternetDesiredOn,
        bool InternetPending,
        string? InternetError,
        bool KioskConnected,
        DateTime? KioskLastSeenUtc,
        bool InternetToggleAllowed,
        bool OfflineRateAvailable,
        bool SnapshotHasOfflineRates,
        long? NextHourlyToman,
        string? NextBand)
    {
        public static InternetGridFields Empty { get; } = new(null, true, false, null, false, null, false, false, false, null, null);
    }

}

public sealed class OperatorInvoiceService(
    AppDbContext db,
    AuditService audit,
    OperatorContext context,
    OperatorPolicies policies,
    OperatorMemberBillingService memberBilling)
{
    public async Task<InvoiceEntity> GetAsync(long number, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking()
            .Include(i => i.PaymentLines)
            .Include(i => i.Customer)
            .Include(i => i.Session)!.ThenInclude(s => s!.Station)
            .FirstOrDefaultAsync(i => i.Number == number, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Invoice not found.");
        return invoice;
    }

    public async Task SetOperatorNoteAsync(long number, string? note, CancellationToken ct)
    {
        if (context.Role == UserRole.Operator || context.Role is UserRole.Manager or UserRole.Owner)
        {
            var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Number == number, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Invoice not found.");
            invoice.OperatorNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            await audit.AppendAsync("invoice.operator_note", new { number, note = invoice.OperatorNote }, ct);
            await db.SaveChangesAsync(ct);
            return;
        }

        throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Not allowed.");
    }

    public async Task VoidAsync(long number, string? reason, bool? restockBuffet, CancellationToken ct)
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Only a manager may void an invoice.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "reason_required", "Void reason is required.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync(
                """SELECT "Id" FROM invoices WHERE "Number" = {0} FOR UPDATE""",
                number);
            var invoice = await db.Invoices
                .Include(i => i.CatalogLines)
                .Include(i => i.PaymentLines)
                .FirstOrDefaultAsync(i => i.Number == number, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Invoice not found.");
            if (invoice.Status == "void")
            {
                await tx.CommitAsync(ct);
                return;
            }

            var closeRecordId = await db.Invoices.AsNoTracking()
                .Where(i => i.Id == invoice.Id)
                .Select(i => i.CloseRecordId)
                .SingleAsync(ct);
            if (closeRecordId is not null)
            {
                throw new ApiException(
                    StatusCodes.Status409Conflict,
                    "invoice_in_closed_period",
                    "Invoice belongs to a closed shift or working day.");
            }

            await db.Entry(invoice).Collection(i => i.CatalogLines).LoadAsync(ct);

            var effectiveRestock = restockBuffet is null or true;
            var before = new { invoice.Status, invoice.CollectibleToman, restockBuffet = effectiveRestock };
            invoice.Status = "void";
            invoice.VoidReason = reason.Trim();

            foreach (var paymentLine in invoice.PaymentLines.OrderBy(p => p.Id))
            {
                await db.Database.ExecuteSqlRawAsync(
                    """SELECT "Id" FROM payment_lines WHERE "Id" = {0} FOR UPDATE""",
                    paymentLine.Id);
            }

            await memberBilling.ReverseInvoiceEffectsAsync(invoice, ct);

            var stockAudit = new List<object>();
            if (effectiveRestock && invoice.CatalogLines.Count > 0)
            {
                var catalogIds = invoice.CatalogLines.Select(l => l.CatalogItemId).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
                foreach (var catalogItemId in catalogIds)
                {
                    await db.Database.ExecuteSqlRawAsync(
                        """SELECT "Id" FROM catalog_items WHERE "Id" = {0} FOR UPDATE""",
                        catalogItemId);
                }

                foreach (var line in invoice.CatalogLines)
                {
                    var item = await db.CatalogItems.FirstOrDefaultAsync(i => i.Id == line.CatalogItemId, ct);
                    if (item is null || item.Kind != CatalogProductKind.Stocked)
                    {
                        stockAudit.Add(new { catalogItemId = line.CatalogItemId, skipped = true, reason = item is null ? "missing" : "unstocked" });
                        continue;
                    }

                    var beforeQty = item.StockQuantity ?? 0;
                    item.StockQuantity = beforeQty + line.Quantity;
                    stockAudit.Add(new
                    {
                        catalogItemId = line.CatalogItemId,
                        quantity = line.Quantity,
                        before = beforeQty,
                        after = item.StockQuantity,
                    });
                }
            }

            audit.Stage(
                "invoice.void",
                new
                {
                    number,
                    reason = reason.Trim(),
                    restockBuffet = effectiveRestock,
                    before,
                    after = new { invoice.Status },
                    stock = stockAudit,
                });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<IReadOnlyList<object>> ListPendingCardToCardAsync(CancellationToken ct)
    {
        var rows = await db.PaymentLines.AsNoTracking()
            .Include(p => p.Invoice)
            .Where(p => p.Method == PaymentMethod.CardToCard
                        && p.ConfirmationStatus == PaymentConfirmationStatus.Pending
                        && p.Invoice != null
                        && p.Invoice.Status != "void")
            .OrderBy(p => p.Id)
            .Select(p => new PendingCardToCardRow(
                p.Id,
                p.Invoice!.Number,
                p.AmountToman,
                p.DestinationCardId,
                p.Reference,
                p.Invoice!.SessionId))
            .ToListAsync(ct);
        return rows.Cast<object>().ToList();
    }

    private sealed record PendingCardToCardRow(
        long Id,
        long InvoiceNumber,
        long AmountToman,
        string? DestinationCardId,
        string? Reference,
        Guid? SessionId);

    public async Task ConfirmCardToCardAsync(long paymentLineId, CancellationToken ct)
    {
        if (!policies.OperatorMayConfirmCardToCard)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Card-to-card confirmation is disabled.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoiceId = await db.PaymentLines.AsNoTracking()
            .Where(p => p.Id == paymentLineId)
            .Select(p => p.InvoiceId)
            .FirstOrDefaultAsync(ct);
        if (invoiceId == Guid.Empty)
        {
            throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Payment line not found.");
        }

        await db.Database.ExecuteSqlRawAsync(
            """SELECT "Id" FROM invoices WHERE "Id" = {0} FOR UPDATE""",
            invoiceId);
        var invoiceStatus = await db.Invoices.AsNoTracking()
            .Where(i => i.Id == invoiceId)
            .Select(i => i.Status)
            .SingleAsync(ct);
        if (invoiceStatus == "void")
        {
            throw new ApiException(StatusCodes.Status409Conflict, "invoice_voided", "Invoice is voided.");
        }

        var updated = await db.PaymentLines
            .Where(p => p.Id == paymentLineId && p.ConfirmationStatus == PaymentConfirmationStatus.Pending)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.ConfirmationStatus, PaymentConfirmationStatus.Confirmed),
                ct);
        if (updated == 0)
        {
            var exists = await db.PaymentLines.AsNoTracking().AnyAsync(p => p.Id == paymentLineId, ct);
            if (!exists)
            {
                throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Payment line not found.");
            }

            throw new ApiException(StatusCodes.Status409Conflict, "not_pending", "Payment is not pending.");
        }

        await audit.AppendAsync("payment.card_to_card_confirmed", new { paymentLineId }, ct);
        await tx.CommitAsync(ct);
    }

    public async Task RejectCardToCardAsync(long paymentLineId, CancellationToken ct)
    {
        if (!policies.OperatorMayConfirmCardToCard)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Card-to-card confirmation is disabled.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoiceId = await db.PaymentLines.AsNoTracking()
            .Where(p => p.Id == paymentLineId)
            .Select(p => p.InvoiceId)
            .FirstOrDefaultAsync(ct);
        if (invoiceId == Guid.Empty)
        {
            throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Payment line not found.");
        }

        await db.Database.ExecuteSqlRawAsync(
            """SELECT "Id" FROM invoices WHERE "Id" = {0} FOR UPDATE""",
            invoiceId);
        var invoiceStatus = await db.Invoices.AsNoTracking()
            .Where(i => i.Id == invoiceId)
            .Select(i => i.Status)
            .SingleAsync(ct);
        if (invoiceStatus == "void")
        {
            throw new ApiException(StatusCodes.Status409Conflict, "invoice_voided", "Invoice is voided.");
        }

        var updated = await db.PaymentLines
            .Where(p => p.Id == paymentLineId && p.ConfirmationStatus == PaymentConfirmationStatus.Pending)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.ConfirmationStatus, PaymentConfirmationStatus.Rejected),
                ct);
        if (updated == 0)
        {
            var exists = await db.PaymentLines.AsNoTracking().AnyAsync(p => p.Id == paymentLineId, ct);
            if (!exists)
            {
                throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Payment line not found.");
            }

            throw new ApiException(StatusCodes.Status409Conflict, "not_pending", "Payment is not pending.");
        }

        var line = await db.PaymentLines.AsNoTracking().FirstAsync(p => p.Id == paymentLineId, ct);
        if (policies.RejectedCardToCardGoesToManagerUnpaidList)
        {
            db.RejectedCardToCard.Add(new RejectedCardToCardEntity
            {
                PaymentLineId = line.Id,
                AmountToman = line.AmountToman,
                RecordedAtUtc = DateTime.UtcNow,
            });
        }

        await audit.AppendAsync("payment.card_to_card_rejected", new { paymentLineId }, ct);
        await tx.CommitAsync(ct);
    }
}

public sealed class ManualSettleQueueService(AppDbContext db, OperatorPolicies policies, OperatorContext context)
{
    public async Task<IReadOnlyList<object>> ListAsync(CancellationToken ct)
    {
        var rows = await db.Sessions.AsNoTracking()
            .Include(s => s.Station)
            .Where(s => s.Status == SessionStatus.ManualSettle
                || (s.Status == SessionStatus.AwaitingPayment && s.ManualSettleReason != null))
            .OrderBy(s => s.StartedAtUtc)
            .Select(s => new
            {
                sessionId = s.Id,
                stationId = s.StationId,
                startedAtUtc = s.StartedAtUtc,
                lastCheckpointUtc = s.LastCheckpointUtc,
                reason = s.ManualSettleReason,
            })
            .ToListAsync(ct);
        return rows.Cast<object>().ToList();
    }

    public void EnsureMayResolve()
    {
        if (!policies.OperatorMayResolveManualSettle && context.Role == UserRole.Operator)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manual settle resolution is manager-only.");
        }
    }
}
