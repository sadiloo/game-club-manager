using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class StationStartQuoteService(AppDbContext db, RateConfigService rates, IClock clock)
{
    public const string MissingTariffMessage = "برای این ترکیب نرخ پایه تعریف نشده است.";

    public async Task<object> GetStartQuoteAsync(
        string stationId,
        int? playerCount,
        string? modeText,
        bool? isOnline,
        CancellationToken ct)
    {
        var id = StationIdNormalizer.Normalize(stationId);
        var station = await db.Stations.AsNoTracking().Include(s => s.Group)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
        if (!station.IsActive)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "inactive", "Station is deactivated.");
        }

        if (station.Group is null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "no_group", "Station has no group.");
        }

        var mode = ResolveMode(station, modeText, isOnline);
        var players = station.Group.Kind == StationKind.Pc ? 1 : playerCount ?? station.DefaultPlayerCount;
        if (players is < 1 or > 4)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_players", "Player count must be 1–4.");
        }

        var snapshot = await rates.LoadAsync(ct);
        var at = TimeMapping.ToTehran(clock.UtcNow.UtcDateTime);
        try
        {
            var quote = RateResolver.Resolve(snapshot.Card, SpecialDayCalendar.Empty, at, station.GroupId, mode, players);
            return new
            {
                groupId = station.GroupId,
                groupDisplayName = station.Group.Name,
                mode = mode.ToString(),
                playerCount = players,
                hourlyToman = quote.HourlyRateToman,
                label = BuildLabel(station.Group, players, mode, quote.Source == RateSource.TimeBand ? "شب" : "روز"),
            };
        }
        catch (BillingException ex) when (ex.Code == BillingErrors.TariffNotFound)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "tariff_not_found", MissingTariffMessage);
        }
    }

    private static PlayMode ResolveMode(StationEntity station, string? modeText, bool? isOnline)
    {
        if (station.Group!.Kind == StationKind.Pc)
        {
            return PlayMode.Online;
        }

        if (isOnline is bool online)
        {
            return online ? PlayMode.Online : PlayMode.Offline;
        }

        if (!string.IsNullOrWhiteSpace(modeText) && Enum.TryParse<PlayMode>(modeText, true, out var parsed))
        {
            return parsed;
        }

        return station.DefaultPlayMode;
    }

    private static string BuildLabel(StationGroupEntity group, int players, PlayMode mode, string bandWord)
    {
        var groupLabel = group.Name;
        var modeLabel = mode == PlayMode.Online ? "آنلاین" : "آفلاین";
        return $"نرخ ساعتی ({groupLabel} · {players} دسته · {modeLabel} · {bandWord})";
    }
}
