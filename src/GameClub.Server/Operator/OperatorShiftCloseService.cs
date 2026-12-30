using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Kiosk.Core.Admin;
using GameClub.Server.Kiosk;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed record WorkingDayInput(int Year, int Month, int Day);

public sealed record CloseSessionAction(Guid SessionId, string Action);

public sealed class OperatorShiftCloseService(
    AppDbContext db,
    IClock clock,
    AuditService audit,
    OperatorContext op,
    OperatorShiftGate shiftGate,
    OperatorBillService bills)
{
    private const int OpenShiftAdvisoryLock = 884_2001;
    public async Task<object> GetLiveStateAsync(CancellationToken ct)
    {
        var settings = await shiftGate.LoadSettingsAsync(ct);
        var openShift = await shiftGate.GetOpenShiftTrackedAsync(ct);
        DateTime? lastCloseUtc = null;
        if (!settings.ShiftsEnabled)
        {
            lastCloseUtc = await db.CloseRecords.AsNoTracking()
                .Where(c => c.ShiftId == null)
                .OrderByDescending(c => c.ClosedAtUtc)
                .Select(c => (DateTime?)c.ClosedAtUtc)
                .FirstOrDefaultAsync(ct);
        }

        return new
        {
            settings.ShiftsEnabled,
            settings.MultiOperatorEnabled,
            settings.KioskFreeUseIdleMinutes,
            settings.ShowErrorCode,
            openShift = openShift is null
                ? null
                : new
                {
                    openShift.Id,
                    openShift.OpenedAtUtc,
                    openShift.OpeningFloatToman,
                    openShift.OpenedByUserId,
                },
            lastWorkingPeriodCloseUtc = lastCloseUtc,
        };
    }

    public async Task<object> UpdateSettingsAsync(
        bool? shiftsEnabled,
        bool? multiOperatorEnabled,
        bool? showErrorCode,
        CancellationToken ct)
    {
        if (op.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Only a manager may change cafe settings.");
        }

        var row = await db.BranchCafeSettings.FirstOrDefaultAsync(ct);
        if (row is null)
        {
            row = new BranchCafeSettingsEntity();
            db.BranchCafeSettings.Add(row);
        }

        var before = new { row.ShiftsEnabled, row.MultiOperatorEnabled, row.KioskFreeUseIdleMinutes, row.ShowErrorCode };
        if (shiftsEnabled is bool se)
        {
            row.ShiftsEnabled = se;
        }

        if (multiOperatorEnabled is bool mo)
        {
            row.MultiOperatorEnabled = mo;
        }
        if (showErrorCode is bool show)
        {
            row.ShowErrorCode = show;
        }

        await audit.AppendAsync(
            "cafe.settings",
            new { before, after = new { row.ShiftsEnabled, row.MultiOperatorEnabled, row.KioskFreeUseIdleMinutes, row.ShowErrorCode } },
            ct);
        await db.SaveChangesAsync(ct);
        return new { row.ShiftsEnabled, row.MultiOperatorEnabled, row.KioskFreeUseIdleMinutes, row.ShowErrorCode };
    }

    public async Task<object> UpdateKioskFreeUseIdleMinutesAsync(int kioskFreeUseIdleMinutes, CancellationToken ct)
    {
        if (op.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(
                StatusCodes.Status403Forbidden,
                KioskFreeIdleSettingCodes.Forbidden,
                KioskOpStrings.MgrFreeIdleErrForbidden);
        }

        var validated = KioskOperatorLockService.ValidateIdleMinutes(kioskFreeUseIdleMinutes);

        var row = await db.BranchCafeSettings.FirstOrDefaultAsync(ct);
        if (row is null)
        {
            row = new BranchCafeSettingsEntity();
            db.BranchCafeSettings.Add(row);
        }

        var before = row.KioskFreeUseIdleMinutes;
        row.KioskFreeUseIdleMinutes = validated;
        await audit.AppendAsync(
            "cafe.settings.kiosk_free_idle",
            new { before, after = row.KioskFreeUseIdleMinutes },
            ct);
        await db.SaveChangesAsync(ct);
        return new { row.ShiftsEnabled, row.MultiOperatorEnabled, row.KioskFreeUseIdleMinutes };
    }

    public Task<object> OpenShiftAsync(System.Text.Json.JsonElement openingFloatTomanEl, CancellationToken ct)
        => OpenShiftCoreAsync(OperatorStrictMoneyJson.ParseMoney(openingFloatTomanEl), ct);

    public Task<object> OpenShiftAsync(long openingFloatToman, CancellationToken ct)
        => OpenShiftCoreAsync(openingFloatToman, ct);

    private async Task<object> OpenShiftCoreAsync(long openingFloatToman, CancellationToken ct)
    {
        var settings = await shiftGate.LoadSettingsAsync(ct);
        if (!settings.ShiftsEnabled)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "shifts_disabled", "Shifts are disabled.");
        }

        if (openingFloatToman < 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_float", "Opening float must be non-negative.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", OpenShiftAdvisoryLock);
        if (await db.Shifts.AnyAsync(s => s.Status == ShiftStatus.Open, ct))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "shift_open", "A shift is already open.");
        }

        if (op.UserId is not Guid userId)
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, "unauthorized", "Operator login required.");
        }

        var shift = new ShiftEntity
        {
            Id = Guid.NewGuid(),
            Status = ShiftStatus.Open,
            OpenedAtUtc = clock.UtcNow.UtcDateTime,
            OpeningFloatToman = openingFloatToman,
            OpenedByUserId = userId,
        };
        db.Shifts.Add(shift);
        await audit.AppendAsync("shift.open", new { shift.Id, openingFloatToman }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { shift.Id, shift.OpenedAtUtc, shift.OpeningFloatToman };
    }

    public async Task<object> PreviewCloseAsync(CancellationToken ct)
    {
        var settings = await shiftGate.LoadSettingsAsync(ct);
        var shift = settings.ShiftsEnabled
            ? await shiftGate.GetOpenShiftTrackedAsync(ct)
                ?? throw new ApiException(StatusCodes.Status409Conflict, "no_open_shift", "No shift is open.")
            : null;

        var periodStart = shift?.OpenedAtUtc
            ?? await GetLastWorkingDayCloseUtcAsync(ct)
            ?? DateTime.UnixEpoch;

        var expected = await BuildExpectedAsync(shift?.Id, periodStart, settings.ShiftsEnabled, ct);
        var received = await BuildReceivedAsync(shift?.Id, periodStart, settings.ShiftsEnabled, ct);
        var walletPresentation = await BuildWalletPresentationAsync(shift?.Id, periodStart, ct);
        var openSessions = await ListOpenSessionsForCloseAsync(ct);
        var pendingC2c = await ListPendingC2cForPeriodAsync(shift?.Id, periodStart, ct);
        var pendingWallet = await ListPendingWalletForPeriodAsync(shift?.Id, periodStart, ct);
        var destinationBreakdown = await DestinationBreakdownAsync(shift?.Id, periodStart, ct);
        var auditFacts = await ShiftAuditFactsAsync(periodStart, ct);
        var writeOffQuery = db.Invoices.AsNoTracking()
            .Include(i => i.Session)
            .Where(i => i.Status != "void" && i.WriteOffToman > 0 && i.IssuedAtUtc >= periodStart);
        if (settings.ShiftsEnabled && shift is not null)
        {
            writeOffQuery = writeOffQuery.Where(i => i.ShiftId == shift.Id);
        }

        var writeOffRows = await writeOffQuery.OrderBy(i => i.IssuedAtUtc).ToListAsync(ct);
        var writeOffs = writeOffRows.Select(i => new
        {
            invoiceNumber = i.Number,
            sessionId = i.SessionId,
            stationId = i.Session?.StationId,
            writeOffToman = i.WriteOffToman,
        }).ToList();
        var writeOffTotalToman = writeOffRows.Sum(i => i.WriteOffToman);
        return new
        {
            settings.ShiftsEnabled,
            shiftId = shift?.Id,
            openingFloatToman = shift?.OpeningFloatToman ?? 0,
            expected = new
            {
                cashExpected = expected.CashExpected,
                cardReaderExpected = expected.CardReaderExpected,
                cardToCardConfirmedExpected = expected.CardToCardConfirmedExpected,
                cardToCardPending = expected.CardToCardPending,
            },
            received = new
            {
                cashReceived = received.CashExpected,
                cardReaderReceived = received.CardReaderExpected,
                cardToCardConfirmedReceived = received.CardToCardConfirmedExpected,
            },
            giftIssuedToman = walletPresentation.GiftIssuedToman,
            postCloseCorrections = walletPresentation.PostCloseCorrections,
            openSessions,
            pendingCardToCard = pendingC2c,
            pendingWalletTopUps = pendingWallet,
            destinationCards = destinationBreakdown,
            audit = auditFacts,
            writeOffTotalToman,
            writeOffs,
        };
    }

    public Task<object> CloseAsync(
        WorkingDayInput workingDay,
        System.Text.Json.JsonElement actualCashTomanEl,
        System.Text.Json.JsonElement actualCardReaderTomanEl,
        string? discrepancyExplanation,
        IReadOnlyList<CloseSessionAction> sessionActions,
        Guid? nextRecipientUserId,
        CancellationToken ct)
        => CloseCoreAsync(
            workingDay,
            OperatorStrictMoneyJson.ParseMoney(actualCashTomanEl),
            OperatorStrictMoneyJson.ParseMoney(actualCardReaderTomanEl),
            discrepancyExplanation,
            sessionActions,
            nextRecipientUserId,
            ct);

    public Task<object> CloseAsync(
        WorkingDayInput workingDay,
        long actualCashToman,
        long actualCardReaderToman,
        string? discrepancyExplanation,
        IReadOnlyList<CloseSessionAction> sessionActions,
        Guid? nextRecipientUserId,
        CancellationToken ct)
        => CloseCoreAsync(
            workingDay,
            actualCashToman,
            actualCardReaderToman,
            discrepancyExplanation,
            sessionActions,
            nextRecipientUserId,
            ct);

    private async Task<object> CloseCoreAsync(
        WorkingDayInput workingDay,
        long actualCashToman,
        long actualCardReaderToman,
        string? discrepancyExplanation,
        IReadOnlyList<CloseSessionAction> sessionActions,
        Guid? nextRecipientUserId,
        CancellationToken ct)
    {
        _ = new LocalDate(workingDay.Year, workingDay.Month, workingDay.Day);
        var settings = await shiftGate.LoadSettingsAsync(ct);
        var openSessionIds = await db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Closed)
            .Select(s => s.Id)
            .ToListAsync(ct);
        var actionBySession = sessionActions
            .GroupBy(a => a.SessionId)
            .ToDictionary(g => g.Key, g => g.Last().Action);
        foreach (var sessionId in openSessionIds)
        {
            if (!actionBySession.TryGetValue(sessionId, out var action)
                || (action != "carry" && action != "settle"))
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "session_disposition_required",
                    "Every open session must be settled or carried forward before close.");
            }
        }

        var strategy = db.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                ShiftEntity? shift = null;
                DateTime periodStart;
                if (settings.ShiftsEnabled)
                {
                    shift = await shiftGate.GetOpenShiftForUpdateAsync(ct)
                        ?? throw new ApiException(StatusCodes.Status409Conflict, "no_open_shift", "No shift is open.");
                    if (shift.Status != ShiftStatus.Open)
                    {
                        throw new ApiException(StatusCodes.Status409Conflict, "already_closed", "Shift is already closed.");
                    }

                    periodStart = shift.OpenedAtUtc;
                }
                else
                {
                    var periodStartBeforeLock = await GetLastWorkingDayCloseUtcAsync(ct) ?? DateTime.UnixEpoch;
                    await db.Database.ExecuteSqlRawAsync(
                        "SELECT pg_advisory_xact_lock({0})",
                        WorkingDayAdvisoryLocks.CloseKey);
                    var periodStartAfterLock = await GetLastWorkingDayCloseUtcAsync(ct) ?? DateTime.UnixEpoch;
                    if (periodStartAfterLock != periodStartBeforeLock
                        && !await HasUnstampedMoneySinceAsync(periodStartBeforeLock, ct))
                    {
                        throw new ApiException(
                            StatusCodes.Status409Conflict,
                            "already_closed",
                            "This working period is already closed.");
                    }

                    periodStart = periodStartBeforeLock;
                    if (await db.CloseRecords.AnyAsync(
                            c => c.ShiftId == null && c.PeriodOpenedAtUtc == periodStart,
                            ct))
                    {
                        throw new ApiException(StatusCodes.Status409Conflict, "already_closed", "This working period is already closed.");
                    }
                }

                await LockPeriodInvoicesForCloseAsync(shift?.Id, periodStart, ct);

                foreach (var action in sessionActions.Where(a => a.Action == "settle"))
                {
                    await bills.SettleSessionDuringCloseAsync(action.SessionId, ct);
                }

                var expected = await BuildExpectedAsync(shift?.Id, periodStart, settings.ShiftsEnabled, ct);
                var received = await BuildReceivedAsync(shift?.Id, periodStart, settings.ShiftsEnabled, ct);
                var walletPresentation = await BuildWalletPresentationAsync(shift?.Id, periodStart, ct);
                var discrepancies = new[]
                {
                    actualCashToman - expected.CashExpected,
                    actualCardReaderToman - expected.CardReaderExpected,
                };
                if (discrepancies.Any(d => d != 0) && string.IsNullOrWhiteSpace(discrepancyExplanation))
                {
                    throw new ApiException(StatusCodes.Status400BadRequest, "explanation_required", "Discrepancy explanation is required.");
                }

                var closeId = Guid.NewGuid();
                var closeRecord = new CloseRecordEntity
                {
                    Id = closeId,
                    ShiftId = shift?.Id,
                    PeriodOpenedAtUtc = periodStart,
                    ClosedAtUtc = clock.UtcNow.UtcDateTime,
                    WorkingDayYear = workingDay.Year,
                    WorkingDayMonth = workingDay.Month,
                    WorkingDayDay = workingDay.Day,
                    ActualCashToman = actualCashToman,
                    ActualCardReaderToman = actualCardReaderToman,
                    DiscrepancyExplanation = discrepancyExplanation?.Trim(),
                    NextRecipientUserId = nextRecipientUserId,
                    ClosedByUserId = op.UserId ?? throw new ApiException(StatusCodes.Status401Unauthorized, "unauthorized", "Operator login required."),
                };
                db.CloseRecords.Add(closeRecord);

                foreach (var action in sessionActions.Where(a => a.Action == "carry"))
                {
                    await db.Database.ExecuteSqlRawAsync(
                        """SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE""",
                        action.SessionId);
                    var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == action.SessionId, ct)
                        ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
                    session.CarriedAtCloseRecordId = closeId;
                }

                if (shift is not null)
                {
                    shift.Status = ShiftStatus.Closed;
                    shift.ClosedAtUtc = closeRecord.ClosedAtUtc;
                }

                await StampPeriodInvoicesAsync(shift?.Id, periodStart, closeRecord, ct);
                await FinalizeUnstampedWalletTopUpsAsync(shift?.Id, periodStart, closeRecord, ct);
                await audit.AppendAsync(
                    settings.ShiftsEnabled ? "shift.close" : "working_day.close",
                    new
                    {
                        closeRecord.Id,
                        shiftId = shift?.Id,
                        workingDay,
                        actualCashToman,
                        actualCardReaderToman,
                        expected,
                        discrepancies,
                    },
                    ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return new
                {
                    closeRecordId = closeRecord.Id,
                    shiftId = shift?.Id,
                    workingDay,
                    expected,
                    received = new
                    {
                        cashReceived = received.CashExpected,
                        cardReaderReceived = received.CardReaderExpected,
                        cardToCardConfirmedReceived = received.CardToCardConfirmedExpected,
                    },
                    giftIssuedToman = walletPresentation.GiftIssuedToman,
                    postCloseCorrections = walletPresentation.PostCloseCorrections,
                    actualCashToman,
                    actualCardReaderToman,
                };
            });
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsCloseRecordShiftUniqueViolation(ex))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "already_closed", "Shift is already closed.");
        }
        catch (Exception ex) when (PostgresErrors.IsDeadlock(ex))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "shift_busy", "Shift is being updated.");
        }
    }

    private async Task<DateTime?> GetLastWorkingDayCloseUtcAsync(CancellationToken ct)
        => await db.CloseRecords.AsNoTracking()
            .Where(c => c.ShiftId == null)
            .OrderByDescending(c => c.ClosedAtUtc)
            .Select(c => (DateTime?)c.ClosedAtUtc)
            .FirstOrDefaultAsync(ct);

    private async Task FinalizeUnstampedWalletTopUpsAsync(
        Guid? shiftId,
        DateTime periodStart,
        CloseRecordEntity close,
        CancellationToken ct)
    {
        IQueryable<WalletLedgerEntryEntity> query = db.WalletLedger
            .Where(w => (w.Kind == WalletLedgerKind.TopUpReal || w.Kind == WalletLedgerKind.Correction || w.Kind == WalletLedgerKind.TopUpGift)
                        && w.WorkingDayYear == null);
        if (shiftId is Guid sid)
        {
            query = query.Where(w => w.ShiftId == sid || (w.ShiftId == null && w.AtUtc >= periodStart));
        }
        else
        {
            query = query.Where(w => w.ShiftId == null && w.AtUtc >= periodStart);
        }

        await query.ExecuteUpdateAsync(
            s => s.SetProperty(w => w.WorkingDayYear, close.WorkingDayYear)
                .SetProperty(w => w.WorkingDayMonth, close.WorkingDayMonth)
                .SetProperty(w => w.WorkingDayDay, close.WorkingDayDay),
            ct);
    }

    private async Task<bool> HasUnstampedMoneySinceAsync(DateTime periodStartUtc, CancellationToken ct)
    {
        var hasInvoices = await db.Invoices.AsNoTracking().AnyAsync(
            i => i.CloseRecordId == null
                 && i.Status != "void"
                 && i.IssuedAtUtc >= periodStartUtc,
            ct);
        if (hasInvoices)
        {
            return true;
        }

        return await db.WalletLedger.AsNoTracking().AnyAsync(
            w => w.WorkingDayYear == null
                 && (w.Kind == WalletLedgerKind.TopUpReal || w.Kind == WalletLedgerKind.Correction)
                 && w.AtUtc >= periodStartUtc,
            ct);
    }

    private async Task LockPeriodInvoicesForCloseAsync(Guid? shiftId, DateTime periodStart, CancellationToken ct)
    {
        if (shiftId is Guid sid)
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                SELECT "Id" FROM invoices
                WHERE "CloseRecordId" IS NULL AND "Status" <> 'void'
                  AND "ShiftId" = {0} AND "WorkingDayYear" IS NULL
                ORDER BY "Id" FOR UPDATE
                """,
                sid);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                SELECT "Id" FROM invoices
                WHERE "CloseRecordId" IS NULL AND "Status" <> 'void'
                  AND "IssuedAtUtc" >= {0} AND "WorkingDayYear" IS NULL
                ORDER BY "Id" FOR UPDATE
                """,
                periodStart);
        }
    }

    private async Task StampPeriodInvoicesAsync(Guid? shiftId, DateTime periodStart, CloseRecordEntity close, CancellationToken ct)
    {
        IQueryable<InvoiceEntity> query = db.Invoices.Where(i => i.CloseRecordId == null && i.Status != "void");
        if (shiftId is Guid sid)
        {
            query = query.Where(i => i.ShiftId == sid && i.WorkingDayYear == null);
        }
        else
        {
            query = query.Where(i => i.IssuedAtUtc >= periodStart && i.WorkingDayYear == null);
        }

        var invoices = await query.ToListAsync(ct);
        foreach (var invoice in invoices)
        {
            invoice.CloseRecordId = close.Id;
            invoice.WorkingDayYear = close.WorkingDayYear;
            invoice.WorkingDayMonth = close.WorkingDayMonth;
            invoice.WorkingDayDay = close.WorkingDayDay;
        }

        IQueryable<WalletLedgerEntryEntity> walletQuery = db.WalletLedger
            .Where(w => (w.Kind == WalletLedgerKind.TopUpReal || w.Kind == WalletLedgerKind.Correction || w.Kind == WalletLedgerKind.TopUpGift)
                        && w.WorkingDayYear == null);
        if (shiftId is Guid sid2)
        {
            walletQuery = walletQuery.Where(w => w.ShiftId == sid2);
        }
        else
        {
            walletQuery = walletQuery.Where(w => w.AtUtc >= periodStart && w.ShiftId == null);
        }

        foreach (var row in await walletQuery.ToListAsync(ct))
        {
            row.WorkingDayYear = close.WorkingDayYear;
            row.WorkingDayMonth = close.WorkingDayMonth;
            row.WorkingDayDay = close.WorkingDayDay;
        }
    }

    private sealed record ExpectedTotals(long CashExpected, long CardReaderExpected, long CardToCardConfirmedExpected, long CardToCardPending);

    private async Task<ExpectedTotals> BuildExpectedAsync(Guid? shiftId, DateTime periodStart, bool shiftsEnabled, CancellationToken ct)
    {
        long opening = 0;
        if (shiftsEnabled && shiftId is Guid sid)
        {
            opening = await db.Shifts.AsNoTracking().Where(s => s.Id == sid).Select(s => s.OpeningFloatToman).FirstAsync(ct);
        }

        IQueryable<InvoiceEntity> invQ = db.Invoices.AsNoTracking()
            .Include(i => i.PaymentLines)
            .Where(i => i.Status == "confirmed");
        if (shiftId is Guid shift)
        {
            invQ = invQ.Where(i => i.ShiftId == shift);
        }
        else
        {
            invQ = invQ.Where(i => i.CloseRecordId == null && i.IssuedAtUtc >= periodStart);
        }

        var invoices = await invQ.ToListAsync(ct);
        long cash = opening;
        long card = 0;
        long c2cConfirmed = 0;
        long c2cPending = 0;
        foreach (var invoice in invoices)
        {
            foreach (var line in invoice.PaymentLines)
            {
                if (line.Method == PaymentMethod.Cash)
                {
                    cash = MoneyMath.CheckedAdd(cash, line.AmountToman);
                }
                else if (line.Method == PaymentMethod.CardReader)
                {
                    card = MoneyMath.CheckedAdd(card, line.AmountToman);
                }
                else if (line.Method == PaymentMethod.CardToCard)
                {
                    if (line.ConfirmationStatus == PaymentConfirmationStatus.Pending)
                    {
                        c2cPending = MoneyMath.CheckedAdd(c2cPending, line.AmountToman);
                    }
                    else if (line.ConfirmationStatus == PaymentConfirmationStatus.Confirmed
                             || line.ConfirmationStatus == PaymentConfirmationStatus.Settled)
                    {
                        c2cConfirmed = MoneyMath.CheckedAdd(c2cConfirmed, line.AmountToman);
                    }
                }
            }
        }

        IQueryable<WalletLedgerEntryEntity> topUpQ = db.WalletLedger.AsNoTracking()
            .Where(w => (w.Kind == WalletLedgerKind.TopUpReal || w.Kind == WalletLedgerKind.Correction) && !w.IsPostCloseAdjustment);
        if (shiftId is Guid s)
        {
            topUpQ = topUpQ.Where(w => w.ShiftId == s);
        }
        else
        {
            topUpQ = topUpQ.Where(w => w.AtUtc >= periodStart && w.ShiftId == null && w.WorkingDayYear == null);
        }

        foreach (var row in await topUpQ.ToListAsync(ct))
        {
            switch (row.Method)
            {
                case PaymentMethod.Cash:
                    cash = MoneyMath.CheckedAdd(cash, row.RealDeltaToman);
                    break;
                case PaymentMethod.CardReader:
                    card = MoneyMath.CheckedAdd(card, row.RealDeltaToman);
                    break;
                case PaymentMethod.CardToCard:
                    c2cConfirmed = MoneyMath.CheckedAdd(c2cConfirmed, row.RealDeltaToman);
                    break;
            }
        }

        return new ExpectedTotals(cash, card, c2cConfirmed, c2cPending);
    }

    private async Task<ExpectedTotals> BuildReceivedAsync(Guid? shiftId, DateTime periodStart, bool shiftsEnabled, CancellationToken ct)
    {
        long opening = 0;
        if (shiftsEnabled && shiftId is Guid sid)
        {
            opening = await db.Shifts.AsNoTracking().Where(s => s.Id == sid).Select(s => s.OpeningFloatToman).FirstAsync(ct);
        }

        IQueryable<InvoiceEntity> invQ = db.Invoices.AsNoTracking()
            .Include(i => i.PaymentLines)
            .Where(i => i.Status == "confirmed");
        if (shiftId is Guid shift)
        {
            invQ = invQ.Where(i => i.ShiftId == shift);
        }
        else
        {
            invQ = invQ.Where(i => i.CloseRecordId == null && i.IssuedAtUtc >= periodStart);
        }

        var invoices = await invQ.ToListAsync(ct);
        long cash = opening;
        long card = 0;
        long c2cConfirmed = 0;
        long c2cPending = 0;
        foreach (var invoice in invoices)
        {
            foreach (var line in invoice.PaymentLines)
            {
                if (line.Method == PaymentMethod.Cash)
                {
                    cash = MoneyMath.CheckedAdd(cash, line.AmountToman);
                }
                else if (line.Method == PaymentMethod.CardReader)
                {
                    card = MoneyMath.CheckedAdd(card, line.AmountToman);
                }
                else if (line.Method == PaymentMethod.CardToCard)
                {
                    if (line.ConfirmationStatus == PaymentConfirmationStatus.Pending)
                    {
                        c2cPending = MoneyMath.CheckedAdd(c2cPending, line.AmountToman);
                    }
                    else if (line.ConfirmationStatus == PaymentConfirmationStatus.Confirmed
                             || line.ConfirmationStatus == PaymentConfirmationStatus.Settled)
                    {
                        c2cConfirmed = MoneyMath.CheckedAdd(c2cConfirmed, line.AmountToman);
                    }
                }
            }
        }

        IQueryable<WalletLedgerEntryEntity> topUpQ = db.WalletLedger.AsNoTracking()
            .Where(w => w.Kind == WalletLedgerKind.TopUpReal || w.Kind == WalletLedgerKind.Correction);
        if (shiftId is Guid s)
        {
            topUpQ = topUpQ.Where(w => w.ShiftId == s);
        }
        else
        {
            topUpQ = topUpQ.Where(w => w.AtUtc >= periodStart && w.ShiftId == null && w.WorkingDayYear == null);
        }

        foreach (var row in await topUpQ.ToListAsync(ct))
        {
            switch (row.Method)
            {
                case PaymentMethod.Cash:
                    cash = MoneyMath.CheckedAdd(cash, row.RealDeltaToman);
                    break;
                case PaymentMethod.CardReader:
                    card = MoneyMath.CheckedAdd(card, row.RealDeltaToman);
                    break;
                case PaymentMethod.CardToCard:
                    c2cConfirmed = MoneyMath.CheckedAdd(c2cConfirmed, row.RealDeltaToman);
                    break;
            }
        }

        return new ExpectedTotals(cash, card, c2cConfirmed, c2cPending);
    }

    private sealed record WalletPresentation(long GiftIssuedToman, object PostCloseCorrections);

    private async Task<WalletPresentation> BuildWalletPresentationAsync(Guid? shiftId, DateTime periodStart, CancellationToken ct)
    {
        IQueryable<WalletLedgerEntryEntity> walletQ = db.WalletLedger.AsNoTracking();
        if (shiftId is Guid sid)
        {
            walletQ = walletQ.Where(w => w.ShiftId == sid);
        }
        else
        {
            walletQ = walletQ.Where(w => w.AtUtc >= periodStart && w.ShiftId == null && w.WorkingDayYear == null);
        }

        var walletRows = await walletQ.ToListAsync(ct);
        var giftIssued = OperatorMemberWalletService.SumGiftIssuedToman(
            walletRows.Where(w => w.Kind is WalletLedgerKind.TopUpGift or WalletLedgerKind.Correction));
        var post = ShiftIncomeMath.SumPostCloseCorrections(walletRows);
        return new WalletPresentation(
            giftIssued,
            new { cash = post.Cash, card = post.Card, c2c = post.C2c, gift = post.Gift });
    }

    private async Task<IReadOnlyList<object>> ListOpenSessionsForCloseAsync(CancellationToken ct)
    {
        var rows = await db.Sessions.AsNoTracking()
            .Include(s => s.Station)
            .Where(s => s.Status != SessionStatus.Closed)
            .OrderBy(s => s.StartedAtUtc)
            .Select(s => new { sessionId = s.Id, stationId = s.StationId, status = s.Status.ToString() })
            .ToListAsync(ct);
        return rows.Cast<object>().ToList();
    }

    private async Task<IReadOnlyList<object>> ListPendingC2cForPeriodAsync(Guid? shiftId, DateTime periodStart, CancellationToken ct)
    {
        var q = from p in db.PaymentLines.AsNoTracking()
                join i in db.Invoices.AsNoTracking() on p.InvoiceId equals i.Id
                where p.Method == PaymentMethod.CardToCard
                      && p.ConfirmationStatus == PaymentConfirmationStatus.Pending
                      && i.Status != "void"
                select new { p, i };
        if (shiftId is Guid s)
        {
            q = q.Where(x => x.i.ShiftId == s);
        }
        else
        {
            q = q.Where(x => x.i.IssuedAtUtc >= periodStart && x.i.CloseRecordId == null);
        }

        return (await q.Select(x => new
        {
            paymentLineId = x.p.Id,
            invoiceNumber = x.i.Number,
            x.p.AmountToman,
            x.p.DestinationCardId,
            x.p.Reference,
        }).ToListAsync(ct)).Cast<object>().ToList();
    }

    private async Task<IReadOnlyList<object>> ListPendingWalletForPeriodAsync(Guid? shiftId, DateTime periodStart, CancellationToken ct)
    {
        var q = db.PendingWalletTopUps.AsNoTracking()
            .Where(p => p.Status == PendingWalletTopUpStatus.Pending);
        if (shiftId is Guid s)
        {
            q = q.Where(p => p.ShiftId == s);
        }
        else
        {
            q = q.Where(p => p.CreatedAtUtc >= periodStart);
        }

        return (await q.Select(p => new { p.Id, p.AmountToman, method = p.Method.ToString(), p.DestinationCardId }).ToListAsync(ct))
            .Cast<object>()
            .ToList();
    }

    private async Task<IReadOnlyList<object>> DestinationBreakdownAsync(Guid? shiftId, DateTime periodStart, CancellationToken ct)
    {
        var invoiceQ = from p in db.PaymentLines.AsNoTracking()
                join i in db.Invoices.AsNoTracking() on p.InvoiceId equals i.Id
                where p.Method == PaymentMethod.CardToCard
                      && p.DestinationCardId != null
                      && i.Status != "void"
                      && (p.ConfirmationStatus == PaymentConfirmationStatus.Confirmed
                          || p.ConfirmationStatus == PaymentConfirmationStatus.Settled)
                select new { p, i };
        if (shiftId is Guid s)
        {
            invoiceQ = invoiceQ.Where(x => x.i.ShiftId == s);
        }
        else
        {
            invoiceQ = invoiceQ.Where(x => x.i.CloseRecordId == null && x.i.IssuedAtUtc >= periodStart);
        }

        var invoiceRows = await invoiceQ
            .Select(x => new { CardId = x.p.DestinationCardId!, Amount = x.p.AmountToman })
            .ToListAsync(ct);

        IQueryable<WalletLedgerEntryEntity> walletQ = ShiftIncomeMath.WhereWalletMoneyExpected(db.WalletLedger.AsNoTracking())
            .Where(w => w.Method == PaymentMethod.CardToCard && w.DestinationCardId != null);
        if (shiftId is Guid sid)
        {
            walletQ = walletQ.Where(w => w.ShiftId == sid);
        }
        else
        {
            walletQ = walletQ.Where(w => w.AtUtc >= periodStart && w.ShiftId == null && w.WorkingDayYear == null);
        }

        var walletRows = await walletQ
            .Select(w => new { CardId = w.DestinationCardId!, Amount = w.RealDeltaToman })
            .ToListAsync(ct);

        var grouped = invoiceRows.Concat(walletRows)
            .GroupBy(x => x.CardId)
            .Select(g => new { destinationCardId = g.Key, totalToman = g.Sum(x => x.Amount) })
            .Where(g => g.totalToman > 0)
            .ToList();
        grouped.Sort((a, b) => StringComparer.Ordinal.Compare(a.destinationCardId, b.destinationCardId));
        return grouped.Cast<object>().ToList();
    }

    private async Task<object> ShiftAuditFactsAsync(DateTime periodStart, CancellationToken ct)
    {
        var cancellationEntries = await db.AuditLog.AsNoTracking()
            .Where(a => a.AtUtc >= periodStart && a.Action == "bill.cancel")
            .Select(a => a.DetailsJson)
            .ToListAsync(ct);
        var cancellations = cancellationEntries.Count;
        var stationCounts = new Dictionary<string, int>();
        foreach (var detailsJson in cancellationEntries)
        {
            try
            {
                using var doc = JsonDocument.Parse(detailsJson);
                if (!doc.RootElement.TryGetProperty("sessionId", out var sidProp))
                {
                    continue;
                }

                if (!Guid.TryParse(sidProp.GetString(), out var sessionId))
                {
                    continue;
                }

                var stationId = await db.Sessions.AsNoTracking()
                    .Where(s => s.Id == sessionId)
                    .Select(s => s.StationId)
                    .FirstOrDefaultAsync(ct);
                if (stationId is null)
                {
                    continue;
                }

                stationCounts[stationId] = stationCounts.GetValueOrDefault(stationId) + 1;
            }
            catch (JsonException)
            {
                // ignore malformed audit rows
            }
        }

        var discounts = await db.AuditLog.AsNoTracking()
            .Where(a => a.AtUtc >= periodStart && a.Action.Contains("discount"))
            .CountAsync(ct);
        var ss17PerStation = stationCounts
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new { stationId = kv.Key, cancellationCount = kv.Value })
            .ToList();
        return new
        {
            cancellations,
            discounts,
            stationCancelCounts = stationCounts.Values.Sum(),
            ss17PerStation,
        };
    }
}
