using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Hubs;
using GameClub.Server.Operator;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GameClub.Server.Services;

public static class TimeMapping
{
    public static DateTimeOffset ToTehran(DateTime utc)
        => TehranTime.FromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc));

    public static DateTime ToUtc(DateTimeOffset tehran) => TehranTime.Ensure(tehran).UtcDateTime;
}

public sealed class AuditService(
    AppDbContext db,
    IClock clock,
    Operator.OperatorContext operatorContext,
    AuditActorContext? auditActorContext = null)
{
    public async Task AppendAsync(string action, object details, CancellationToken ct = default)
    {
        Stage(action, details);
        await db.SaveChangesAsync(ct);
    }

    public void Stage(string action, object details)
    {
        Guid? actorUserId;
        string? actorKind;
        if (operatorContext.UserId is Guid userId)
        {
            actorUserId = userId;
            actorKind = "operator";
        }
        else if (auditActorContext?.NonOperatorKind is "system" or "machine-key")
        {
            actorUserId = null;
            actorKind = auditActorContext.NonOperatorKind;
        }
        else
        {
            actorUserId = null;
            actorKind = null;
        }

        db.AuditLog.Add(new AuditLogEntry
        {
            AtUtc = clock.UtcNow.UtcDateTime,
            Action = action,
            DetailsJson = JsonSerializer.Serialize(details),
            ActorUserId = actorUserId,
            ActorKind = actorKind,
        });
    }
}

public sealed class StationService(AppDbContext db, AuditService audit, Operator.OperatorContext context)
{
    public const string DefaultsAuditAction = "settings.station_defaults";

    public async Task<IReadOnlyList<StationEntity>> ListAsync(CancellationToken ct)
        => await db.Stations.AsNoTracking().Include(s => s.Group).OrderBy(s => s.Id).ToListAsync(ct);

    public async Task<StationEntity> GetAsync(string stationId, CancellationToken ct)
    {
        var id = StationIdNormalizer.Normalize(stationId);
        return await db.Stations.AsNoTracking().Include(s => s.Group).FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
    }

    /// <summary>
    /// Manager/Owner-only station defaults update with audit on real change (Issue #13 / 049).
    /// Role gate runs first (before normalize/lookup). Station mutate + audit share one SaveChanges.
    /// </summary>
    public async Task<StationEntity> UpdateDefaultsAsync(
        string stationId,
        int? playerCount,
        string? mode,
        CancellationToken ct)
    {
        RequireManager();

        var id = StationIdNormalizer.Normalize(stationId);
        var station = await db.Stations.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");

        var beforeCount = station.DefaultPlayerCount;
        var beforeMode = station.DefaultPlayMode;

        if (playerCount is int pc && pc is >= 1 and <= 4)
        {
            station.DefaultPlayerCount = pc;
        }

        if (mode is not null && Enum.TryParse<PlayMode>(mode, true, out var parsed))
        {
            station.DefaultPlayMode = parsed;
        }

        if (station.DefaultPlayerCount == beforeCount && station.DefaultPlayMode == beforeMode)
        {
            return station;
        }

        await audit.AppendAsync(
            DefaultsAuditAction,
            new
            {
                stationId = id,
                before = new { playerCount = beforeCount, mode = beforeMode.ToString() },
                after = new { playerCount = station.DefaultPlayerCount, mode = station.DefaultPlayMode.ToString() },
            },
            ct);
        return station;
    }

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }

    public async Task<StationEntity> RegisterAsync(string rawId, string name, string groupId, CancellationToken ct)
    {
        var id = StationIdNormalizer.Normalize(rawId);
        if (string.IsNullOrEmpty(id))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_station", "Station id is required.");
        }

        var group = await db.StationGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId, ct);
        if (group is null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "unknown_group", $"Unknown group '{groupId}'.");
        }

        if (await db.Stations.AnyAsync(s => s.Id == id, ct))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "duplicate_station", $"Station '{id}' already exists.");
        }

        try
        {
            var station = new StationEntity { Id = id, Name = name, GroupId = groupId };
            db.Stations.Add(station);
            await audit.AppendAsync("station.register", new { stationId = id, groupId }, ct);
            return station;
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsStationIdUniqueViolation(ex))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "duplicate_station", $"Station '{id}' already exists.");
        }
    }

    public async Task<StationEntity> UpdateAsync(string stationId, string? name, string? groupId, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var id = StationIdNormalizer.Normalize(stationId);
            await db.Database.ExecuteSqlRawAsync(
                """SELECT 1 FROM stations WHERE "Id" = {0} FOR UPDATE""",
                id);
            var station = await db.Stations.FirstOrDefaultAsync(s => s.Id == id, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
            if (!station.IsActive)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "inactive", "Station is deactivated.");
            }

            if (name is not null)
            {
                station.Name = name;
            }

            if (groupId is not null)
            {
                _ = await db.StationGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId, ct)
                    ?? throw new ApiException(StatusCodes.Status400BadRequest, "unknown_group", $"Unknown group '{groupId}'.");
            }

            if (groupId is not null && !string.Equals(groupId, station.GroupId, StringComparison.Ordinal))
            {
                if (await db.Sessions.AnyAsync(s => s.StationId == id && s.Status != SessionStatus.Closed, ct))
                {
                    throw new ApiException(StatusCodes.Status409Conflict, "station_busy", "Station has an active session; group cannot change.");
                }

                station.GroupId = groupId;
            }

            await audit.AppendAsync("station.update", new { stationId = id, name, groupId }, ct);
            await tx.CommitAsync(ct);
            return station;
        });
    }

    public async Task<StationEntity> DeactivateAsync(string stationId, CancellationToken ct)
    {
        if (string.Equals(
                StationIdNormalizer.Normalize(stationId),
                StationIdNormalizer.Normalize(BuffetSaleConstants.VirtualStationId),
                StringComparison.Ordinal))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "not_eligible", "Station cannot be deactivated.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var id = StationIdNormalizer.Normalize(stationId);
            await db.Database.ExecuteSqlRawAsync("""SELECT 1 FROM stations WHERE "Id" = {0} FOR UPDATE""", id);
            var station = await db.Stations.FirstOrDefaultAsync(s => s.Id == id, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
            if (!station.IsActive)
            {
                await tx.CommitAsync(ct);
                return station;
            }

            if (await db.Sessions.AnyAsync(s => s.StationId == id && s.Status != SessionStatus.Closed, ct))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "station_busy", "Station has an active session.");
            }

            station.IsActive = false;
            await audit.AppendAsync("station.deactivate", new { stationId = id }, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return station;
        });
    }

    public async Task<StationEntity> UpdateGroupAsync(string stationId, string groupId, CancellationToken ct)
        => await UpdateAsync(stationId, null, groupId, ct);
}

public sealed class SessionBilling(AppDbContext db, RateConfigService rates)
{
    public async Task<SessionCharge> BuildChargeAsync(PlaySessionEntity session, DateTime endUtc, CancellationToken ct = default)
    {
        var snapshot = await LoadSnapshotForSessionAsync(session, ct);
        return BuildCharge(session, endUtc, snapshot);
    }

    private async Task<BranchRatesSnapshot> LoadSnapshotForSessionAsync(PlaySessionEntity session, CancellationToken ct)
    {
        if (session.RateCardSnapshotId != 0)
        {
            return await rates.LoadSnapshotAsync(session.RateCardSnapshotId, ct);
        }

        return await rates.LoadAsync(ct);
    }

    public SessionCharge BuildCharge(PlaySessionEntity session, DateTime endUtc, BranchRatesSnapshot snapshot)
    {
        var directory = BuildDirectory();
        var segments = new List<PlaySegment>();
        foreach (var seg in session.Segments.OrderBy(s => s.StartUtc))
        {
            var rawEnd = seg.EndUtc ?? endUtc;
            var end = rawEnd;
            var startUtc = seg.StartUtc;
            if (seg.Kind == StationKind.Pc)
            {
                end = SessionPrepaidRecalculator.TrimPcSegmentEnd(seg, rawEnd, endUtc);
                startUtc = SessionPrepaidRecalculator.TrimPcSegmentStart(seg, end, endUtc);
                if (end <= startUtc)
                {
                    continue;
                }
            }

            string? gameDisplayName = null;
            if (seg.GameTitleId is int gameId)
            {
                gameDisplayName = seg.GameTitle?.Name;
                if (gameDisplayName is null)
                {
                    gameDisplayName = db.GameTitles.AsNoTracking()
                        .Where(g => g.Id == gameId)
                        .Select(g => g.Name)
                        .FirstOrDefault();
                }
            }

            segments.Add(new PlaySegment(
                seg.SegmentKey,
                TimeMapping.ToTehran(startUtc),
                TimeMapping.ToTehran(end),
                seg.StationId,
                seg.GroupId,
                seg.Mode,
                seg.PlayerCount,
                seg.Kind,
                seg.GameTitleId,
                seg.GameHourlyRateToman,
                seg.GameNightHourlyRateToman,
                seg.SplitReason,
                gameDisplayName));
        }

        IReadOnlyList<PauseInterval>? pauses = null;
        if (session.Pauses.Count > 0)
        {
            pauses = session.Pauses
                .Select(p => new PauseInterval(
                    TimeMapping.ToTehran(p.StartUtc),
                    TimeMapping.ToTehran(p.EndUtc ?? endUtc)))
                .ToList();
        }

        var billingSession = new Session(session.Id.ToString(), segments, pauses);
        return SessionPricer.Price(billingSession, snapshot.Card, stations: directory);
    }

    private StationDirectory BuildDirectory()
    {
        var groups = db.StationGroups.AsNoTracking().AsEnumerable()
            .Select(g => new StationGroup(g.Id, g.Name, g.Kind));
        var stations = db.Stations.AsNoTracking().AsEnumerable()
            .Select(s => new Station(s.Id, s.Name, s.GroupId));
        return new StationDirectory(groups, stations);
    }
}

public sealed class SessionCloser(
    AppDbContext db,
    IClock clock,
    SessionBilling billing,
    OperatorMemberBillingService memberBilling,
    Operator.OperatorShiftGate shiftGate,
    Operator.OperatorContext operatorContext)
{
    public async Task<InvoiceEntity> FinalizeFromPendingAsync(
        PlaySessionEntity session,
        PendingBillEntity bill,
        IReadOnlyList<OperatorBillService.PaymentInput> payments,
        BillAmounts amounts,
        CancellationToken ct)
    {
        await shiftGate.EnsureOpenShiftForMoneyAsync(ct);
        var shiftId = await shiftGate.RequireOpenShiftIdAsync(ct);
        var openSale = await db.OpenSales.Include(o => o.Lines).ThenInclude(l => l.CatalogItem)
            .FirstOrDefaultAsync(o => o.SessionId == session.Id, ct);
        var chargeForLines = await billing.BuildChargeAsync(session, bill.FrozenAtUtc, ct);
        var invoice = await CreateInvoiceAsync(
            amounts,
            bill,
            payments,
            session.Id,
            openSale?.Id,
            session.CustomerId,
            shiftId,
            chargeForLines,
            ct);
        if (openSale is not null)
        {
            CopyCatalogLines(invoice, openSale.Lines);
            db.OpenSaleLines.RemoveRange(openSale.Lines);
            db.OpenSales.Remove(openSale);
        }

        session.Status = SessionStatus.Closed;
        session.Invoice = invoice;
        db.Invoices.Add(invoice);
        db.PendingBills.Remove(bill);
        session.PendingBill = null;
        if (session.CustomerId is Guid customerId && amounts.Detail is not null)
        {
            var member = await db.CustomerMembers.FirstOrDefaultAsync(m => m.CustomerId == customerId, ct);
            if (member is null)
            {
                member = new CustomerMemberEntity { CustomerId = customerId };
                db.CustomerMembers.Add(member);
            }

            if (amounts.Detail.Allocation is { } allocation)
            {
                await memberBilling.ApplyWalletPaymentsAsync(customerId, member, allocation, invoice.Id, ct);
            }

            var charge = await billing.BuildChargeAsync(session, bill.FrozenAtUtc, ct);
            await memberBilling.PostConfirmEffectsAsync(customerId, member, amounts.Detail, invoice.Id, charge.TotalBilledMinutes, ct);
        }

        await db.SaveChangesAsync(ct);
        return invoice;
    }

    public async Task<InvoiceEntity> FinalizeBuffetOnlyAsync(
        OpenSaleEntity sale,
        PendingBillEntity bill,
        IReadOnlyList<OperatorBillService.PaymentInput> payments,
        BillAmounts amounts,
        CancellationToken ct)
    {
        await shiftGate.EnsureOpenShiftForMoneyAsync(ct);
        var shiftId = await shiftGate.RequireOpenShiftIdAsync(ct);
        var invoice = await CreateInvoiceAsync(amounts, bill, payments, null, sale.Id, sale.CustomerId, shiftId, null, ct);
        CopyCatalogLines(invoice, sale.Lines);
        db.OpenSaleLines.RemoveRange(sale.Lines);
        db.OpenSales.Remove(sale);
        db.Invoices.Add(invoice);
        db.PendingBills.Remove(bill);
        if (sale.CustomerId is Guid customerId && amounts.Detail is not null)
        {
            var member = await db.CustomerMembers.FirstOrDefaultAsync(m => m.CustomerId == customerId, ct)
                ?? new CustomerMemberEntity { CustomerId = customerId };
            if (!await db.CustomerMembers.AnyAsync(m => m.CustomerId == customerId, ct))
            {
                db.CustomerMembers.Add(member);
            }

            if (amounts.Detail.Allocation is { } allocation)
            {
                await memberBilling.ApplyWalletPaymentsAsync(customerId, member, allocation, invoice.Id, ct);
            }

            await memberBilling.PostConfirmEffectsAsync(customerId, member, amounts.Detail, invoice.Id, 0, ct);
        }

        await db.SaveChangesAsync(ct);
        return invoice;
    }

    private async Task<InvoiceEntity> CreateInvoiceAsync(
        BillAmounts amounts,
        PendingBillEntity bill,
        IReadOnlyList<OperatorBillService.PaymentInput> payments,
        Guid? sessionId,
        Guid? openSaleId,
        Guid? customerId,
        Guid? shiftId,
        SessionCharge? sessionCharge,
        CancellationToken ct)
    {
        var number = await NextInvoiceNumberAsync(ct);
        var writeOffToman = amounts.Detail?.PlaySettlement?.WriteOffToman ?? 0;
        if (writeOffToman == 0)
        {
            writeOffToman = amounts.Detail?.InvoicePreview.Lines
                .Where(l => l.Kind == InvoiceLineKind.WriteOff)
                .Sum(l => -l.AmountToman) ?? 0L;
        }
        var invoice = new InvoiceEntity
        {
            Id = Guid.NewGuid(),
            Number = number,
            SessionId = sessionId,
            OpenSaleId = openSaleId,
            ShiftId = shiftId,
            SettledByUserId = operatorContext.UserId,
            TimeGrossToman = amounts.TimeGrossToman,
            BuffetGrossToman = amounts.BuffetGrossToman,
            ServicesGrossToman = amounts.ServicesGrossToman,
            UnroundedPayableToman = amounts.UnroundedPayableToman,
            RoundingToman = amounts.RoundingToman,
            CollectibleToman = amounts.CollectibleToman,
            SurchargeToman = amounts.SurchargeToman,
            WriteOffToman = writeOffToman,
            DiscountToman = amounts.DiscountToman,
            LevelDiscountToman = SplitMemberDiscounts(amounts.Detail).Level,
            BirthdayDiscountToman = SplitMemberDiscounts(amounts.Detail).Birthday,
            BilledToUtc = bill.FrozenAtUtc,
            IssuedAtUtc = clock.UtcNow.UtcDateTime,
            Status = "confirmed",
            StopReason = bill.StopReason,
            CustomerId = customerId,
        };
        var paymentLines = CounterPaymentRecording.BuildPaymentLines(
            payments,
            amounts.Detail?.Allocation,
            customerId,
            amounts.CollectibleToman);

        // ADJ-1: validate built CardToCard lines against active destination_cards (bill + buffet chokepoint).
        await EnsureActiveDestinationCardsAsync(paymentLines, ct);

        foreach (var line in paymentLines)
        {
            invoice.PaymentLines.Add(line);
        }

        if (sessionCharge is not null)
        {
            foreach (var line in sessionCharge.Lines.Where(l => l.AmountToman > 0))
            {
                invoice.TimeLines.Add(Operator.Ss14BillDisplay.ToInvoiceTimeLine(invoice.Id, line));
            }
        }

        return invoice;
    }

    private async Task EnsureActiveDestinationCardsAsync(
        IReadOnlyList<PaymentLineEntity> paymentLines,
        CancellationToken ct)
    {
        var distinctIds = paymentLines
            .Where(l => l.Method == PaymentMethod.CardToCard && l.DestinationCardId is not null)
            .Select(l => l.DestinationCardId!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        foreach (var id in distinctIds)
        {
            var active = await db.DestinationCards.AsNoTracking()
                .AnyAsync(c => c.Id == id && c.IsActive, ct);
            if (!active)
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    CounterPaymentRecording.DestinationCardInvalidCode,
                    "Destination card is not valid.");
            }
        }
    }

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

    private static void CopyCatalogLines(InvoiceEntity invoice, IEnumerable<OpenSaleLineEntity> lines)
    {
        foreach (var line in lines)
        {
            invoice.CatalogLines.Add(new InvoiceCatalogLineEntity
            {
                CatalogItemId = line.CatalogItemId,
                Name = line.CatalogItem?.Name ?? line.CatalogItemId,
                Kind = line.Kind,
                Quantity = line.Quantity,
                UnitPriceToman = line.UnitPriceToman,
                LineTotalToman = line.LineTotalToman,
            });
        }
    }

    public Task<InvoiceEntity> CloseAsync(PlaySessionEntity session, DateTime endUtc, string auditReason, CancellationToken ct)
        => throw new InvalidOperationException("Sessions must close through operator bill confirmation with payment lines.");

    private async Task<long> NextInvoiceNumberAsync(CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "SELECT nextval('invoice_number_seq')";
            var value = await cmd.ExecuteScalarAsync(ct);
            return Convert.ToInt64(value);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}

public sealed class ManualSettleLockOptions
{
    public const int DefaultLockWaitTimeoutMs = 2000;

    private int lockWaitTimeoutMs = DefaultLockWaitTimeoutMs;

    public int LockWaitTimeoutMs
    {
        get => lockWaitTimeoutMs <= 0 ? DefaultLockWaitTimeoutMs : lockWaitTimeoutMs;
        set => lockWaitTimeoutMs = value;
    }
}

public sealed class SessionService(
    AppDbContext db,
    IClock clock,
    Kiosk.IKioskServerProcessStartClock processStart,
    AuditService audit,
    SessionBilling billing,
    RateConfigService rates,
    GameTariffService gameTariff,
    OperatorBillService operatorBills,
    Operator.OperatorShiftGate shiftGate,
    StationInternetStateService internetStates,
    IOperatorPanelNotifier panelNotifier,
    AuditActorContext auditActorContext,
    IOptions<ManualSettleLockOptions> manualSettleLock)
{
    public Task<SessionGameChangeResult> ChangeGameAsync(
        Guid sessionId,
        int? gameTitleId,
        uint? expectedVersion,
        Guid commandId,
        CancellationToken ct)
        => SessionGameSupport.ChangeGameAsync(
            db,
            clock,
            audit,
            billing,
            rates,
            gameTariff,
            panelNotifier,
            sessionId,
            gameTitleId,
            expectedVersion,
            commandId,
            ct);
    public Task<SessionTransferResult> TransferAsync(
        Guid sessionId,
        string targetStationId,
        bool markSourceBroken,
        uint? expectedVersion,
        Guid commandId,
        CancellationToken ct)
        => SessionTransferSupport.TransferAsync(
            db,
            clock,
            audit,
            billing,
            rates,
            internetStates,
            panelNotifier,
            sessionId,
            targetStationId,
            markSourceBroken,
            expectedVersion,
            commandId,
            ct);

    public Task<SessionInternetChangeResult> ChangeInternetAsync(
        Guid sessionId,
        bool on,
        uint? expectedVersion,
        Guid commandId,
        CancellationToken ct)
        => SessionInternetSupport.ChangeInternetAsync(
            db,
            clock,
            processStart,
            audit,
            billing,
            rates,
            internetStates,
            panelNotifier,
            sessionId,
            on,
            expectedVersion,
            commandId,
            ct);

    public async Task<PlaySessionEntity> StartAsync(
        string stationId,
        int playerCount,
        PlayMode mode,
        DateTimeOffset? startedAt,
        int? gameTitleId,
        CancellationToken ct)
    {
        if (startedAt.HasValue)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "client_start_time",
                "Session start time is set by the server; do not send startedAt.");
        }

        await shiftGate.EnsureMoneyRecordingAllowedAsync(ct);
        var openShiftId = await shiftGate.RequireOpenShiftIdAsync(ct);

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var normalizedId = StationIdNormalizer.Normalize(stationId);
            await db.Database.ExecuteSqlRawAsync(
                """SELECT 1 FROM stations WHERE "Id" = {0} FOR UPDATE""",
                normalizedId);
            var station = await db.Stations.Include(s => s.Group).FirstOrDefaultAsync(s => s.Id == normalizedId, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
            if (station.Group is null || string.IsNullOrWhiteSpace(station.GroupId))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "no_group", "Station has no group.");
            }

            if (!station.IsActive)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "inactive", "Station is deactivated.");
            }

            if (station.OperationalState != StationOperationalState.Available)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "target_unavailable", "Station cannot accept a new session.");
            }

            if (station.Group.Kind == StationKind.Pc)
            {
                var kioskProfile = await db.StationKioskProfiles.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.StationId == station.Id, ct);
                if (kioskProfile?.IsTestMode == true)
                {
                    throw new ApiException(StatusCodes.Status409Conflict, "test_mode", "Station is in test mode.");
                }
            }

            if (await db.Sessions.AnyAsync(
                    s => s.StationId == station.Id
                        && (s.Status == SessionStatus.Open
                            || s.Status == SessionStatus.Paused
                            || s.Status == SessionStatus.BillOpen
                            || s.Status == SessionStatus.AwaitingPayment),
                    ct))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "station_busy", "Station already has an open session.");
            }

            if (playerCount is < 1 or > 4)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "invalid_players", "Player count must be 1–4.");
            }

            if (station.Group.Kind == StationKind.Pc)
            {
                mode = PlayMode.Online;
                playerCount = 1;
            }

            var startUtc = clock.UtcNow.UtcDateTime;
            var rateSnapshot = await rates.CreateSnapshotEntityAsync(ct);

            var session = new PlaySessionEntity
            {
                Id = Guid.NewGuid(),
                StationId = station.Id,
                Status = SessionStatus.Open,
                StartedAtUtc = startUtc,
                Mode = mode,
                PlayerCount = playerCount,
                LastCheckpointUtc = station.Group.Kind == StationKind.Pc ? startUtc : null,
                RateCardSnapshot = rateSnapshot,
                OpenShiftId = openShiftId,
            };

            var firstSegment = new PlaySegmentEntity
            {
                SegmentKey = "a",
                StartUtc = startUtc,
                StationId = station.Id,
                GroupId = station.GroupId,
                Mode = mode,
                PlayerCount = playerCount,
                Kind = station.Group.Kind,
            };

            if (gameTitleId is not null)
            {
                if (station.Group.Kind != StationKind.Console)
                {
                    throw new ApiException(StatusCodes.Status400BadRequest, "not_console", "Game selection applies to consoles only.");
                }

                var title = await gameTariff.EnsureGameForSessionAsync(gameTitleId, mode, playerCount, ct);
                var (hourly, night) = await gameTariff.ResolveSnapshotsAsync(gameTitleId.Value, mode, playerCount, ct);
                gameTariff.ApplySnapshots(firstSegment, gameTitleId.Value, hourly, night);
                session.CurrentGameTitleId = gameTitleId;
                _ = title;
            }

            if (gameTitleId is null && station.Group.Kind != StationKind.Pc)
            {
                var card = rates.DeserializeSnapshot(rateSnapshot.Json).Card;
                try
                {
                    _ = RateResolver.Resolve(card, SpecialDayCalendar.Empty, TimeMapping.ToTehran(startUtc),
                        station.GroupId, mode, playerCount);
                }
                catch (BillingException ex) when (ex.Code == BillingErrors.TariffNotFound)
                {
                    throw new ApiException(StatusCodes.Status409Conflict, ex.Code, Operator.StationStartQuoteService.MissingTariffMessage);
                }
            }

            session.Segments.Add(firstSegment);

            db.Sessions.Add(session);
            if (station.Group.Kind == StationKind.Pc)
            {
                await internetStates.BumpDesiredAsync(
                    station.Id,
                    desiredOn: true,
                    startUtc,
                    userId: null,
                    "session_start",
                    session.Id,
                    ct);
            }

            try
            {
                await audit.AppendAsync("session.start", new { sessionId = session.Id, stationId = station.Id, playerCount, mode = mode.ToString() }, ct);
            }
            catch (DbUpdateException ex) when (PostgresErrors.IsActiveSessionUniqueViolation(ex))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "station_busy", "Station already has an open session.");
            }

            await tx.CommitAsync(ct);
            return session;
        });
    }

    public Task PauseAsync(Guid sessionId, CancellationToken ct)
        => ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Station!.Group!.Kind == StationKind.Pc)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "pc_pause", "Pause is not allowed on a PC station.");
            }

            if (session.Status == SessionStatus.ManualSettle)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
            }

            if (session.Status is SessionStatus.BillOpen or SessionStatus.AwaitingPayment)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "awaiting_payment", "Session already has an open bill.");
            }

            if (session.Status == SessionStatus.Paused)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "already_paused", "Session is already paused.");
            }

            var now = clock.UtcNow.UtcDateTime;
            session.Status = SessionStatus.Paused;
            session.Pauses.Add(new PauseIntervalEntity { StartUtc = now });
            try
            {
                await audit.AppendAsync("session.pause", new { sessionId }, innerCt);
            }
            catch (DbUpdateException ex) when (PostgresErrors.IsOpenPauseUniqueViolation(ex))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "already_paused", "Session is already paused.");
            }
        }, ct);

    public Task ResumeAsync(Guid sessionId, CancellationToken ct)
        => ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Status == SessionStatus.ManualSettle)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
            }

            if (session.Status is SessionStatus.BillOpen or SessionStatus.AwaitingPayment)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "awaiting_payment", "Session already has an open bill.");
            }

            if (session.Status != SessionStatus.Paused)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "not_paused", "Session is not paused.");
            }

            var openPause = session.Pauses.LastOrDefault(p => p.EndUtc is null)
                ?? throw new ApiException(StatusCodes.Status409Conflict, "not_paused", "No open pause.");
            openPause.EndUtc = clock.UtcNow.UtcDateTime;
            session.Status = SessionStatus.Open;
            await audit.AppendAsync("session.resume", new { sessionId }, innerCt);
        }, ct);

    public async Task<object> StopFromMachineKeyAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.Sessions
            .AsNoTracking()
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");

        if (session.Station?.Group?.Kind == StationKind.Console)
        {
            throw new ApiException(
                StatusCodes.Status403Forbidden,
                "machine_console_stop_forbidden",
                "Console sessions cannot be stopped with the machine key.");
        }

        using var _ = auditActorContext.BeginScope("machine-key");
        return await StopAsync(sessionId, ct);
    }

    public Task<object> StopAsync(Guid sessionId, CancellationToken ct)
        => StopAsync(sessionId, null, ct);

    public Task<object> StopAsync(Guid sessionId, DateTime? pcEndUtc, CancellationToken ct)
        => ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Status == SessionStatus.ManualSettle)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
            }

            if (session.Status is SessionStatus.AwaitingPayment or SessionStatus.BillOpen)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "awaiting_payment", "Session already has an open bill.");
            }

            if (session.Station!.Group!.Kind == StationKind.Pc)
            {
                var endUtc = pcEndUtc ?? session.LastCheckpointUtc ?? session.StartedAtUtc;
                var bill = await operatorBills.CreatePcPendingBillAsync(session, endUtc, "pc_stop", "logout", innerCt);
                await audit.AppendAsync("session.stop", new { sessionId, reason = "stop", pendingBillId = bill.Id }, innerCt);
                return PendingStopBody(bill);
            }

            var consoleEnd = clock.UtcNow.UtcDateTime;
            var consoleBill = await operatorBills.CreateMachineStopPendingBillAsync(session, consoleEnd, innerCt);
            await audit.AppendAsync("session.stop", new { sessionId, reason = "stop", pendingBillId = consoleBill.Id }, innerCt);
            return PendingStopBody(consoleBill);
        }, ct);

    public Task RecordCheckpointAsync(Guid sessionId, DateTimeOffset? at, CancellationToken ct)
        => ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Station!.Group!.Kind != StationKind.Pc)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "not_pc", "Checkpoints are for PC sessions only.");
            }

            if (session.Status is not SessionStatus.Open and not SessionStatus.Paused)
            {
                if (session.Status == SessionStatus.ManualSettle)
                {
                    throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
                }

                throw new ApiException(StatusCodes.Status409Conflict, "closed", "Session is closed.");
            }

            var serverNow = clock.UtcNow.UtcDateTime;
            var previous = session.LastCheckpointUtc ?? session.StartedAtUtc;
            DateTime? reportedUtc = null;

            if (at.HasValue)
            {
                reportedUtc = TimeMapping.ToUtc(TehranTime.Ensure(at.Value));
                if (reportedUtc > serverNow.AddSeconds(60))
                {
                    throw new ApiException(
                        StatusCodes.Status400BadRequest,
                        "checkpoint_in_future",
                        "Checkpoint time cannot be more than 60 seconds ahead of server time.");
                }

                if (reportedUtc < previous)
                {
                    session.Status = SessionStatus.ManualSettle;
                    session.ManualSettleReason = "rejected_checkpoint";
                    await audit.AppendAsync("session.manual_settle", new { sessionId, reason = "rejected_checkpoint" }, innerCt);
                    await db.SaveChangesAsync(innerCt);
                    return;
                }
            }

            DateTime acceptedUtc;
            if (reportedUtc is null)
            {
                acceptedUtc = serverNow;
            }
            else
            {
                var minReportServer = reportedUtc.Value <= serverNow ? reportedUtc.Value : serverNow;
                acceptedUtc = previous >= minReportServer ? previous : minReportServer;
            }

            session.LastCheckpointUtc = acceptedUtc;
            session.Checkpoints.Add(new CheckpointEntity { AtUtc = acceptedUtc });
            await audit.AppendAsync("session.checkpoint", new { sessionId, atUtc = acceptedUtc }, innerCt);
            await db.SaveChangesAsync(innerCt);
        }, ct);

    public Task RecordAcceptedCheckpointsAsync(Guid sessionId, IReadOnlyList<DateTime> acceptedUtc, CancellationToken ct)
        => ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Station!.Group!.Kind != StationKind.Pc)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "not_pc", "Checkpoints are for PC sessions only.");
            }

            if (session.Status is not SessionStatus.Open and not SessionStatus.Paused)
            {
                if (session.Status == SessionStatus.ManualSettle)
                {
                    throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
                }

                throw new ApiException(StatusCodes.Status409Conflict, "closed", "Session is closed.");
            }

            if (acceptedUtc.Count == 0)
            {
                return;
            }

            foreach (var at in acceptedUtc)
            {
                var previous = session.LastCheckpointUtc ?? session.StartedAtUtc;
                if (at < previous)
                {
                    session.Status = SessionStatus.ManualSettle;
                    session.ManualSettleReason = "rejected_checkpoint";
                    await audit.AppendAsync("session.manual_settle", new { sessionId, reason = "rejected_checkpoint" }, innerCt);
                    await db.SaveChangesAsync(innerCt);
                    return;
                }

                session.LastCheckpointUtc = at;
                session.Checkpoints.Add(new CheckpointEntity { AtUtc = at });
                await audit.AppendAsync("session.checkpoint", new { sessionId, atUtc = at }, innerCt);
            }

            await db.SaveChangesAsync(innerCt);
        }, ct);

    public Task ChangePlayerCountAsync(Guid sessionId, int playerCount, CancellationToken ct)
        => ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Station!.Group!.Kind != StationKind.Console)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "not_console", "Controller count changes apply to consoles only.");
            }

            if (session.Status == SessionStatus.ManualSettle)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
            }

            if (session.Status is SessionStatus.BillOpen or SessionStatus.AwaitingPayment)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "awaiting_payment", "Session already has an open bill.");
            }

            if (playerCount is < 1 or > 4)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "invalid_players", "Player count must be 1–4.");
            }

            if (session.PlayerCount == playerCount)
            {
                return;
            }

            var now = clock.UtcNow.UtcDateTime;
            var openSegment = session.Segments.SingleOrDefault(s => s.EndUtc is null)
                ?? throw new ApiException(StatusCodes.Status409Conflict, "awaiting_payment", "Session already has an open bill.");
            if (session.CurrentGameTitleId is int gameId)
            {
                _ = await gameTariff.ResolveSnapshotsAsync(gameId, session.Mode, playerCount, innerCt);
            }

            openSegment.EndUtc = now;
            var nextKey = SegmentKeySupport.Allocate(session.Segments.Count);
            var newSegment = new PlaySegmentEntity
            {
                SegmentKey = nextKey,
                StartUtc = now,
                StationId = session.StationId,
                GroupId = session.Station.GroupId,
                Mode = session.Mode,
                PlayerCount = playerCount,
                Kind = StationKind.Console,
            };
            if (session.CurrentGameTitleId is int activeGame)
            {
                var (hourly, night) = await gameTariff.ResolveSnapshotsAsync(activeGame, session.Mode, playerCount, innerCt);
                gameTariff.ApplySnapshots(newSegment, activeGame, hourly, night);
            }

            session.Segments.Add(newSegment);
            session.PlayerCount = playerCount;

            var snapshot = await rates.LoadSnapshotAsync(session.RateCardSnapshotId, innerCt);
            SessionPrepaidRecalculator.RecalcAmountPrepaid(session, newSegment, snapshot, now);
            await audit.AppendAsync("session.player_count", new { sessionId, playerCount }, innerCt);
        }, ct);

    public async Task<long> LiveAmountAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await LoadOpenSession(sessionId, ct);
        return await LiveAmountAsync(session, ct);
    }

    public async Task<long> LiveAmountAsync(PlaySessionEntity session, CancellationToken ct)
    {
        if (session.Status == SessionStatus.ManualSettle)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "manual_settle", "Session awaits manual settlement.");
        }

        if (session.Status is SessionStatus.BillOpen or SessionStatus.AwaitingPayment)
        {
            var pending = session.PendingBill
                ?? await db.PendingBills.AsNoTracking().FirstOrDefaultAsync(b => b.SessionId == session.Id, ct);
            if (pending is not null)
            {
                return pending.CollectibleToman;
            }
        }

        var endUtc = clock.UtcNow.UtcDateTime;
        var charge = await billing.BuildChargeAsync(session, endUtc, ct);
        return charge.TotalAmountToman;
    }

    public async Task<PendingBillEntity> ResolveManualSettleAsync(Guid sessionId, DateTimeOffset? endAt, CancellationToken ct)
    {
        return await ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            if (session.Status != SessionStatus.ManualSettle
                && !(session.Status == SessionStatus.AwaitingPayment && session.ManualSettleReason != null))
            {
                throw new ApiException(StatusCodes.Status409Conflict, "not_manual_settle", "Session is not awaiting manual settlement.");
            }

            var now = clock.UtcNow.UtcDateTime;
            var lastAccepted = session.LastCheckpointUtc ?? session.StartedAtUtc;
            DateTime endUtc;
            if (!endAt.HasValue)
            {
                endUtc = lastAccepted;
            }
            else
            {
                endUtc = TimeMapping.ToUtc(TehranTime.Ensure(endAt.Value));
                if (endUtc > now)
                {
                    throw new ApiException(StatusCodes.Status400BadRequest, "future_end", "End time cannot be in the future.");
                }

                if (endUtc < lastAccepted)
                {
                    throw new ApiException(StatusCodes.Status400BadRequest, "before_checkpoint", "End time must be at or after the last accepted checkpoint.");
                }
            }

            var reason = session.ManualSettleReason;
            PendingBillEntity pending;
            if (session.PendingBill is not null
                || await db.PendingBills.AnyAsync(b => b.SessionId == session.Id, innerCt))
            {
                pending = session.PendingBill
                    ?? await db.PendingBills.FirstAsync(b => b.SessionId == session.Id, innerCt);
            }
            else
            {
                pending = await operatorBills.CreatePcPendingBillAsync(session, endUtc, "manual_settle", reason, innerCt);
            }

            session.ManualSettleReason = null;
            await db.SaveChangesAsync(innerCt);
            await audit.AppendAsync("session.manual_settle_resolve", new { sessionId, endUtc, reason }, innerCt);
            return pending;
        }, ct, TimeSpan.FromMilliseconds(manualSettleLock.Value.LockWaitTimeoutMs));
    }

    private async Task<PlaySessionEntity> LoadOpenSession(Guid id, CancellationToken ct)
    {
        var session = await db.Sessions
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .Include(s => s.Segments)
            .Include(s => s.Pauses)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
        if (session.Status is SessionStatus.Closed)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "closed", "Session is closed.");
        }

        return session;
    }

    private async Task ExecuteWithSessionWriteLockAsync(
        Guid sessionId,
        Func<PlaySessionEntity, CancellationToken, Task> action,
        CancellationToken ct,
        TimeSpan? lockWaitTimeout = null)
    {
        _ = await ExecuteWithSessionWriteLockAsync(sessionId, async (session, innerCt) =>
        {
            await action(session, innerCt);
            return false;
        }, ct, lockWaitTimeout);
    }

    private async Task LockSessionRowForUpdateAsync(Guid sessionId, TimeSpan? lockWaitTimeout, CancellationToken ct)
    {
        try
        {
            if (lockWaitTimeout is null)
            {
                await db.Database.ExecuteSqlRawAsync(
                    """SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE NOWAIT""",
                    [sessionId],
                    ct);
                return;
            }

            var timeout = lockWaitTimeout.Value;
            if (timeout <= TimeSpan.Zero)
            {
                timeout = TimeSpan.FromMilliseconds(ManualSettleLockOptions.DefaultLockWaitTimeoutMs);
            }

            var timeoutMs = Math.Max(1, (int)Math.Ceiling(timeout.TotalMilliseconds));
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('lock_timeout', {0}, true)",
                [$"{timeoutMs}ms"],
                ct);
            await db.Database.ExecuteSqlRawAsync(
                """SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE""",
                [sessionId],
                ct);
        }
        catch (Exception ex) when (PostgresErrors.IsLockNotAvailable(ex))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "session_busy", "Session is being updated.");
        }
    }

    private async Task<T> ExecuteWithSessionWriteLockAsync<T>(
        Guid sessionId,
        Func<PlaySessionEntity, CancellationToken, Task<T>> action,
        CancellationToken ct,
        TimeSpan? lockWaitTimeout = null)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await LockSessionRowForUpdateAsync(sessionId, lockWaitTimeout, ct);

            var session = await db.Sessions
                .Include(s => s.Station)!.ThenInclude(st => st!.Group)
                .Include(s => s.Segments)
                .Include(s => s.Pauses)
                .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");
            if (session.Status == SessionStatus.Closed)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "closed", "Session is closed.");
            }

            var result = await action(session, ct);
            await tx.CommitAsync(ct);
            return result;
        });
    }

    private static object PendingStopBody(PendingBillEntity bill) => new
    {
        pending = true,
        unroundedPayableToman = bill.UnroundedPayableToman,
        roundingToman = bill.RoundingToman,
        collectibleToman = bill.CollectibleToman,
    };
}

public interface IDeadPcMonitor
{
    Task<int> RunDueClosuresAsync(CancellationToken ct);
}

public sealed class DeadPcMonitor(IServiceScopeFactory scopes, IClock clock, ILogger<DeadPcMonitor> logger) : IDeadPcMonitor
{
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    public async Task<int> RunDueClosuresAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        List<(Guid Id, DateTime EndUtc, string StationId)> due;
        using (var listScope = scopes.CreateScope())
        {
            var listDb = listScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var candidates = await listDb.Sessions
                .AsNoTracking()
                .Include(s => s.Station)!.ThenInclude(st => st!.Group)
                .Where(s => s.Status == SessionStatus.Open && s.LastCheckpointUtc != null)
                .ToListAsync(ct);
            due = candidates
                .Where(s => s.Station?.Group?.Kind == StationKind.Pc
                    && s.LastCheckpointUtc!.Value <= now - Timeout)
                .Select(s => (s.Id, s.LastCheckpointUtc!.Value, s.StationId))
                .ToList();
        }

        var closed = 0;
        foreach (var item in due)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var operatorBills = scope.ServiceProvider.GetRequiredService<OperatorBillService>();
                var audit = scope.ServiceProvider.GetRequiredService<AuditService>();
                var auditActorContext = scope.ServiceProvider.GetRequiredService<AuditActorContext>();
                using var actorScope = auditActorContext.BeginScope("system");
                var strategy = db.Database.CreateExecutionStrategy();
                var closedThis = false;
                await strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    try
                    {
                        await db.Database.ExecuteSqlRawAsync(
                            """SELECT "Id" FROM sessions WHERE "Id" = {0} FOR UPDATE NOWAIT""",
                            item.Id);
                    }
                    catch (Exception ex) when (PostgresErrors.IsLockNotAvailable(ex))
                    {
                        return;
                    }
                    var session = await db.Sessions
                        .Include(s => s.Station)!.ThenInclude(st => st!.Group)
                        .Include(s => s.Segments)
                        .Include(s => s.Pauses)
                        .FirstAsync(s => s.Id == item.Id, ct);
                    if (session.Status != SessionStatus.Open)
                    {
                        return;
                    }

                    var lastAccepted = session.LastCheckpointUtc ?? session.StartedAtUtc;
                    if (lastAccepted > now - Timeout)
                    {
                        return;
                    }

                    await operatorBills.CreatePcPendingBillAsync(session, lastAccepted, "auto_close", "auto-close", ct);
                    await audit.AppendAsync("session.stop", new { sessionId = session.Id, reason = "auto-close" }, ct);
                    await tx.CommitAsync(ct);
                    closedThis = true;
                });
                if (closedThis)
                {
                    closed++;
                }
            }
            catch (ApiException ex) when (ex.Code is "closed")
            {
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Dead-PC auto-close failed for session {SessionId} on station {StationId}", item.Id, item.StationId);
            }
        }

        return closed;
    }
}

public sealed class ApiException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;

    public string Code { get; } = code;

  public IReadOnlyDictionary<string, object>? Extras { get; init; }
}

public sealed class DatabaseSeed
{
    /// <summary>Role NAMES only (case-insensitive). Numeric strings such as "0" or "99" are refused even when the value is defined.</summary>
    internal static bool TryParseRoleName(string? value, out UserRole role)
    {
        role = default;
        var name = value?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        foreach (var candidate in Enum.GetNames<UserRole>())
        {
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))
            {
                role = Enum.Parse<UserRole>(candidate);
                return true;
            }
        }

        return false;
    }

    /// <param name="allowDefaultDevelopmentUsers">
    /// Only when true (Development, or an isolated gameclub_test_* database) may an empty InitialUsers list fall back
    /// to the built-in manager/operator users with PINs 1234/1111. Installed servers pass false: no InitialUsers means
    /// seeding fails instead of creating well-known PINs.
    /// </param>
    public static async Task EnsureAsync(
        AppDbContext db,
        IConfiguration? configuration = null,
        CancellationToken ct = default,
        bool allowDefaultDevelopmentUsers = false)
    {
        if (!await db.StationGroups.AnyAsync(ct))
        {
            db.StationGroups.AddRange(
                new StationGroupEntity { Id = PilotSeed.PcNormalGroupId, Name = "PC Normal", Kind = StationKind.Pc },
                new StationGroupEntity { Id = PilotSeed.PcVipGroupId, Name = "PC VIP", Kind = StationKind.Pc },
                new StationGroupEntity { Id = GameTimerReference.Ps5GroupId, Name = "PS5", Kind = StationKind.Console });
        }

        if (!await db.InvoiceNumbers.AnyAsync(ct))
        {
            db.InvoiceNumbers.Add(new InvoiceNumberSequence { Id = 1, NextNumber = 1 });
        }

        if (!await db.RateLines.AnyAsync(ct))
        {
            db.RateLines.AddRange(RateConfigService.PilotSeedLines());
        }

        if (!await db.BranchRounding.AnyAsync(ct))
        {
            db.BranchRounding.Add(new BranchRoundingEntity
            {
                Id = 1,
                Enabled = true,
                StepToman = 5_000,
                Direction = "Up",
                ApplyToWallet = true,
                WalletMinBillToman = 5_000,
                AllowWalletShortBalanceDebt = true,
            });
        }

        await db.SaveChangesAsync(ct);

        try
        {
            if (!await db.Stations.AnyAsync(s => s.Id == BuffetSaleConstants.VirtualStationId, ct))
            {
                if (!await db.StationGroups.AnyAsync(g => g.Id == BuffetSaleConstants.VirtualGroupId, ct))
                {
                    db.StationGroups.Add(new StationGroupEntity
                    {
                        Id = BuffetSaleConstants.VirtualGroupId,
                        Name = "Buffet only",
                        Kind = StationKind.TimedTable,
                    });
                }

                db.Stations.Add(new StationEntity
                {
                    Id = BuffetSaleConstants.VirtualStationId,
                    Name = "بوفه",
                    GroupId = BuffetSaleConstants.VirtualGroupId,
                    DefaultPlayerCount = 1,
                    DefaultPlayMode = PlayMode.Offline,
                    IsActive = true,
                });
            }

            if (!await db.StationGroups.AnyAsync(g => g.Id == PilotSeed.ConsoleGroupId, ct))
            {
                db.StationGroups.Add(new StationGroupEntity
                {
                    Id = PilotSeed.ConsoleGroupId,
                    Name = "کنسول",
                    Kind = StationKind.Console,
                });
            }

            if (!await db.StationGroups.AnyAsync(g => g.Id == PilotSeed.TableGroupId, ct))
            {
                db.StationGroups.Add(new StationGroupEntity
                {
                    Id = PilotSeed.TableGroupId,
                    Name = "میز / بیلیارد",
                    Kind = StationKind.TimedTable,
                });
            }

            CatalogSeed.Ensure(db);
            await db.SaveChangesAsync(ct);
        }
        catch (PostgresException ex) when (ex.SqlState is "42P01" or "42703")
        {
        }

        try
        {
            if (!await db.BranchMemberSettings.AnyAsync(ct))
            {
                db.BranchMemberSettings.Add(new BranchMemberSettingsEntity
                {
                    LevelLadderJson = MemberSettingsMapper.SerializeLadder(LevelLadder.Default),
                    BirthdayPercent = 10,
                    BirthdayWindowKind = "birth_month",
                });
                await db.SaveChangesAsync(ct);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
        }

        try
        {
            if (!await db.BranchCafeSettings.AnyAsync(ct))
            {
                db.BranchCafeSettings.Add(new BranchCafeSettingsEntity());
                await db.SaveChangesAsync(ct);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
        }

        try
        {
            if (!await db.PanelLoginIpLockSettings.AnyAsync(ct))
            {
                db.PanelLoginIpLockSettings.Add(new PanelLoginIpLockSettingsEntity());
                await db.SaveChangesAsync(ct);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
        }

        try
        {
            if (!await db.OperatorUsers.AnyAsync(ct))
            {
                var initialUsers = configuration?.GetSection("InitialUsers").Get<List<Setup.InitialUserEntry>>();
                if (initialUsers is { Count: > 0 })
                {
                    var seeded = new List<OperatorUserEntity>(initialUsers.Count);
                    foreach (var entry in initialUsers)
                    {
                        if (string.IsNullOrWhiteSpace(entry.Username))
                        {
                            throw new InvalidOperationException(
                                "InitialUsers seeding refused: blank username.");
                        }

                        if (string.IsNullOrWhiteSpace(entry.PinHash))
                        {
                            throw new InvalidOperationException(
                                "InitialUsers seeding refused: blank pin hash.");
                        }

                        if (!TryParseRoleName(entry.Role, out var role))
                        {
                            throw new InvalidOperationException(
                                $"InitialUsers seeding refused: unknown role '{entry.Role}' (role names only: {string.Join(", ", Enum.GetNames<UserRole>())}).");
                        }

                        seeded.Add(new OperatorUserEntity
                        {
                            Id = Guid.NewGuid(),
                            Username = entry.Username.Trim(),
                            Role = role,
                            PinHash = entry.PinHash,
                        });
                    }

                    if (!seeded.Any(u => u.Role == UserRole.Manager))
                    {
                        throw new InvalidOperationException(
                            "InitialUsers seeding refused: at least one Manager is required.");
                    }

                    db.OperatorUsers.AddRange(seeded);
                    await db.SaveChangesAsync(ct);
                }
                else if (!allowDefaultDevelopmentUsers)
                {
                    // 057: installed 0-user setup mode. Empty InitialUsers leaves operator_users empty.
                }
                else
                {
                    var manager = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "manager", Role = UserRole.Manager };
                    manager.PinHash = OperatorAuthService.HashPin(manager, "1234");
                    var op = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "operator", Role = UserRole.Operator };
                    op.PinHash = OperatorAuthService.HashPin(op, "1111");
                    db.OperatorUsers.AddRange(manager, op);
                    await db.SaveChangesAsync(ct);
                }
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
        }

        try
        {
            if (!await db.GameCatalogCategories.AnyAsync(ct))
            {
                db.GameCatalogCategories.Add(new GameCatalogCategoryEntity { Id = 1, Name = "عمومی", SortOrder = 1 });
                await db.SaveChangesAsync(ct);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
        }
    }
}
