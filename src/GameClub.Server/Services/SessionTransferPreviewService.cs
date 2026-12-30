using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Services;

public sealed record TransferPreviewLeg(
    string GroupId,
    string GroupDisplayName,
    long HourlyToman,
    string Mode,
    int PlayerCount);

public sealed record SessionTransferPreviewResult(
    TransferPreviewLeg SourceLeg,
    TransferPreviewLeg TargetLeg,
    string ExplanationText);

public sealed class SessionTransferPreviewService(AppDbContext db, RateConfigService rates, IClock clock)
{
    private const string ExplanationText =
        "زمان پیش از انتقال با نرخ ایستگاه قبلی و زمان پس از آن با نرخ ایستگاه مقصد حساب می‌شود.";

    public async Task<SessionTransferPreviewResult> TransferPreviewAsync(
        Guid sessionId,
        string? rawTargetStationId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawTargetStationId))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "target_required", "Target station is required.");
        }

        var targetId = StationIdNormalizer.Normalize(rawTargetStationId);
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .Include(s => s.Segments)
            .Include(s => s.Pauses)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Session not found.");

        var source = session.Station
            ?? throw new ApiException(StatusCodes.Status409Conflict, "invalid_session", "Session station is missing.");

        if (string.Equals(targetId, session.StationId, StringComparison.Ordinal))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "same_station", "Cannot transfer to the same station.");
        }

        EnsureTransferEligible(session);

        var target = await db.Stations.AsNoTracking().Include(s => s.Group)
            .FirstOrDefaultAsync(s => s.Id == targetId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Target station not found.");

        if (source.Group?.Kind != target.Group?.Kind)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "transfer_type", "Console and PC sessions cannot be transferred to each other.");
        }

        EnsureTargetStation(target);
        await EnsureTargetUnoccupiedAsync(target.Id, ct);

        var now = clock.UtcNow.UtcDateTime;
        var snapshot = await LoadSnapshotAsync(session, ct);
        await EnsureTargetTariffAsync(snapshot, session, target, now);

        var resolvedAt = TimeMapping.ToTehran(now);
        var openSegment = session.Segments.SingleOrDefault(s => s.EndUtc is null)
            ?? throw new ApiException(StatusCodes.Status409Conflict, "invalid_session", "Session has no open segment.");

        var sourceLeg = BuildSourceLeg(session, openSegment, snapshot, resolvedAt, source);
        var targetMode = target.Group!.Kind == StationKind.Pc ? PlayMode.Online : session.Mode;
        var targetPlayers = target.Group.Kind == StationKind.Pc ? 1 : session.PlayerCount;
        var targetHourly = ResolveHourly(snapshot, target.GroupId, targetMode, targetPlayers, resolvedAt, gameHourly: null, gameNightHourly: null);
        var targetLeg = new TransferPreviewLeg(
            target.GroupId,
            target.Group?.Name ?? target.GroupId,
            targetHourly,
            targetMode.ToString(),
            targetPlayers);

        return new SessionTransferPreviewResult(sourceLeg, targetLeg, ExplanationText);
    }

    private TransferPreviewLeg BuildSourceLeg(
        PlaySessionEntity session,
        PlaySegmentEntity openSegment,
        BranchRatesSnapshot snapshot,
        DateTimeOffset resolvedAt,
        StationEntity source)
    {
        long? gameHourly = null;
        long? gameNight = null;
        if (session.CurrentGameTitleId is not null)
        {
            gameHourly = openSegment.GameHourlyRateToman;
            gameNight = openSegment.GameNightHourlyRateToman;
        }

        var hourly = ResolveHourly(
            snapshot,
            source.GroupId,
            session.Mode,
            session.PlayerCount,
            resolvedAt,
            gameHourly,
            gameNight);
        return new TransferPreviewLeg(
            source.GroupId,
            source.Group?.Name ?? source.GroupId,
            hourly,
            session.Mode.ToString(),
            session.PlayerCount);
    }

    private static long ResolveHourly(
        BranchRatesSnapshot snapshot,
        string groupId,
        PlayMode mode,
        int playerCount,
        DateTimeOffset at,
        long? gameHourly,
        long? gameNightHourly)
    {
        if (gameHourly is long gh and > 0)
        {
            var quote = RateResolver.Resolve(snapshot.Card, SpecialDayCalendar.Empty, at, groupId, mode, playerCount);
            if (quote.Source == RateSource.TimeBand && gameNightHourly is long gn and > 0)
            {
                return gn;
            }

            return gh;
        }

        return RateResolver.Resolve(snapshot.Card, SpecialDayCalendar.Empty, at, groupId, mode, playerCount).HourlyRateToman;
    }

    private static void EnsureTransferEligible(PlaySessionEntity session)
    {
        if (session.Status is not SessionStatus.Open and not SessionStatus.Paused)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "not_transferable", "Session cannot be transferred in its current state.");
        }

        if (session.PendingBill is not null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "awaiting_payment", "Session already has an open bill.");
        }
    }

    private static void EnsureTargetStation(StationEntity target)
    {
        if (!target.IsActive)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "inactive", "Target station is deactivated.");
        }

        if (target.OperationalState != StationOperationalState.Available)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "target_unavailable", "Target station cannot accept a session.");
        }

        if (target.Group is null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "no_group", "Target station has no group.");
        }
    }

    private async Task EnsureTargetUnoccupiedAsync(string stationId, CancellationToken ct)
    {
        if (await db.Sessions.AnyAsync(
                s => s.StationId == stationId
                    && (s.Status == SessionStatus.Open
                        || s.Status == SessionStatus.Paused
                        || s.Status == SessionStatus.BillOpen
                        || s.Status == SessionStatus.AwaitingPayment),
                ct))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "station_busy", "Target station already has an open session.");
        }
    }

    private static async Task EnsureTargetTariffAsync(
        BranchRatesSnapshot snapshot,
        PlaySessionEntity session,
        StationEntity target,
        DateTime now)
    {
        var at = TimeMapping.ToTehran(now);
        try
        {
            var mode = target.Group!.Kind == StationKind.Pc ? PlayMode.Online : session.Mode;
            var players = target.Group.Kind == StationKind.Pc ? 1 : session.PlayerCount;
            _ = RateResolver.Resolve(snapshot.Card, SpecialDayCalendar.Empty, at, target.GroupId, mode, players);
        }
        catch (BillingException ex) when (ex.Code == BillingErrors.TariffNotFound)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "tariff_not_found", ex.Message);
        }
    }

    private Task<BranchRatesSnapshot> LoadSnapshotAsync(PlaySessionEntity session, CancellationToken ct)
        => session.RateCardSnapshotId != 0
            ? rates.LoadSnapshotAsync(session.RateCardSnapshotId, ct)
            : rates.LoadAsync(ct);
}
