using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class OperatorStationAdminService(
    AppDbContext db,
    AuditService audit,
    StationService stations,
    OperatorContext context)
{
    public void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }

    public async Task<IReadOnlyList<object>> ListAdminAsync(CancellationToken ct)
    {
        RequireManager();
        var rows = await db.Stations.AsNoTracking().Include(s => s.Group).OrderBy(s => s.Name).ToListAsync(ct);
        var openByStation = await db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Closed)
            .GroupBy(s => s.StationId)
            .Select(g => new { StationId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StationId, x => x.Count, ct);
        return rows.Select(s => MapAdminRow(s, openByStation.GetValueOrDefault(s.Id))).Cast<object>().ToList();
    }

    public async Task<object> GetAdminAsync(string stationId, CancellationToken ct)
    {
        RequireManager();
        var id = StationIdNormalizer.Normalize(stationId);
        var station = await db.Stations.AsNoTracking().Include(s => s.Group)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
        var openSessions = await db.Sessions.AsNoTracking()
            .CountAsync(s => s.StationId == id && s.Status != SessionStatus.Closed, ct);
        return MapAdminRow(station, openSessions);
    }

    public async Task<StationEntity> CreateAsync(string rawId, string? name, string? groupId, CancellationToken ct)
    {
        RequireManager();
        var trimmedName = name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmedName))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "station_name_required", "Station name is required.");
        }

        if (trimmedName.Length is < 1 or > 40)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "station_name_required", "Station name is required.");
        }

        if (string.IsNullOrWhiteSpace(groupId))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "unknown_group", "Unknown group.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", StationNameSupport.AdvisoryLockKey);
            await EnsureUniqueNameAsync(null, trimmedName, ct);
            var station = await stations.RegisterAsync(rawId, trimmedName, groupId, ct);
            await tx.CommitAsync(ct);
            return station;
        });
    }

    public async Task<StationEntity> UpdateAsync(
        string stationId,
        string? name,
        string? groupId,
        CancellationToken ct)
    {
        RequireManager();
        if (name is null && groupId is null)
        {
            return await stations.GetAsync(stationId, ct);
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", StationNameSupport.AdvisoryLockKey);
            var id = StationIdNormalizer.Normalize(stationId);
            await db.Database.ExecuteSqlRawAsync("""SELECT 1 FROM stations WHERE "Id" = {0} FOR UPDATE""", id);
            var station = await db.Stations.FirstOrDefaultAsync(s => s.Id == id, ct)
                ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
            if (!station.IsActive)
            {
                throw new ApiException(StatusCodes.Status409Conflict, "inactive", "Station is deactivated.");
            }

            if (groupId is not null)
            {
                RejectBuffetOnlyRegroup(station.GroupId, groupId);
                _ = await db.StationGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId, ct)
                    ?? throw new ApiException(StatusCodes.Status400BadRequest, "unknown_group", "Unknown group.");
                if (!string.Equals(groupId, station.GroupId, StringComparison.Ordinal)
                    && await db.Sessions.AnyAsync(s => s.StationId == id && s.Status != SessionStatus.Closed, ct))
                {
                    throw new ApiException(StatusCodes.Status409Conflict, "station_busy", "Station has an active session; group cannot change.");
                }
            }

            if (name is not null)
            {
                var trimmed = name.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 40)
                {
                    throw new ApiException(StatusCodes.Status400BadRequest, "station_name_required", "Station name is required.");
                }

                await EnsureUniqueNameAsync(station.Id, trimmed, ct);
                station.Name = trimmed;
            }

            if (groupId is not null && !string.Equals(groupId, station.GroupId, StringComparison.Ordinal))
            {
                station.GroupId = groupId;
            }

            await audit.AppendAsync(
                "station.update",
                new { stationId = id, name = station.Name, groupId = station.GroupId },
                ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return station;
        });
    }

    private static void RejectBuffetOnlyRegroup(string currentGroupId, string targetGroupId)
    {
        if (string.Equals(currentGroupId, BuffetSaleConstants.VirtualGroupId, StringComparison.Ordinal)
            || string.Equals(targetGroupId, BuffetSaleConstants.VirtualGroupId, StringComparison.Ordinal))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "not_eligible", "Buffet-only station cannot change group.");
        }
    }

    public Task<StationEntity> ActivateAsync(string stationId, CancellationToken ct)
        => ActivateCoreAsync(stationId, ct);

    public Task<StationEntity> DeactivateAsync(string stationId, CancellationToken ct)
    {
        RequireManager();
        return stations.DeactivateAsync(stationId, ct);
    }

    private async Task<StationEntity> ActivateCoreAsync(string stationId, CancellationToken ct)
    {
        RequireManager();
        var id = StationIdNormalizer.Normalize(stationId);
        var station = await db.Stations.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "Station not found.");
        if (station.IsActive)
        {
            return station;
        }

        station.IsActive = true;
        await audit.AppendAsync("station.activate", new { stationId = id }, ct);
        await db.SaveChangesAsync(ct);
        return station;
    }

    private async Task EnsureUniqueNameAsync(string? exceptStationId, string name, CancellationToken ct)
    {
        var norm = StationNameSupport.NormalizeForUniqueness(name);
        var candidates = await db.Stations.AsNoTracking()
            .Where(s => exceptStationId == null || s.Id != exceptStationId)
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(ct);
        if (candidates.Any(s => StationNameSupport.NormalizeForUniqueness(s.Name) == norm))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "duplicate_station_name", "Duplicate station name.");
        }
    }

    private static object MapAdminRow(StationEntity s, int openSessions)
    {
        string sessionState = openSessions > 0 ? "busy" : "free";
        return new
        {
            s.Id,
            s.Name,
            s.GroupId,
            groupKind = s.Group?.Kind.ToString(),
            groupDisplayName = s.Group?.Name,
            s.IsActive,
            sessionState,
            s.DefaultPlayerCount,
            mode = s.DefaultPlayMode.ToString(),
        };
    }
}
