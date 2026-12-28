using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class ConsoleTableRateAdminService(
    AppDbContext db,
    AuditService audit,
    OperatorContext context)
{
    public const string InvalidRateMessage = "نرخ باید عددی بزرگ‌تر از صفر باشد.";

    private static readonly HashSet<string> AllowedGroupIds = new(StringComparer.Ordinal)
    {
        GameTimerReference.Ps5GroupId,
        PilotSeed.ConsoleGroupId,
        PilotSeed.TableGroupId,
    };

    public void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }

    public async Task<IReadOnlyList<object>> ListAsync(CancellationToken ct)
    {
        RequireManager();
        var result = new List<object>();
        foreach (var groupId in AllowedGroupIds.OrderBy(x => x, StringComparer.Ordinal))
        {
            result.Add(await LoadGroupAsync(groupId, ct));
        }

        return result;
    }

    public async Task<object> GetGroupAsync(string groupId, CancellationToken ct)
    {
        RequireManager();
        EnsureAllowedGroup(groupId);
        return await LoadGroupAsync(groupId, ct);
    }

    public async Task<object> PutAsync(string groupId, IReadOnlyList<ConsoleTableRateCellInput> cells, CancellationToken ct)
    {
        RequireManager();
        EnsureAllowedGroup(groupId);
        ValidateCells(groupId, cells);

        var before = await LoadGroupAsync(groupId, ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            foreach (var cell in cells)
            {
                await UpsertCellAsync(groupId, cell, ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        var after = await LoadGroupAsync(groupId, ct);
        await audit.AppendAsync("rate.change", new { groupId, before, after, actor = context.UserId }, ct);
        await db.SaveChangesAsync(ct);
        return after;
    }

    private static void EnsureAllowedGroup(string groupId)
    {
        if (!AllowedGroupIds.Contains(groupId))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "unknown_group", "Unknown group.");
        }

        if (PcRateCardSupport.IsPcGroup(groupId) || string.Equals(groupId, BuffetSaleConstants.VirtualGroupId, StringComparison.Ordinal))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "unknown_group", "Unknown group.");
        }
    }

    private static void ValidateCells(string groupId, IReadOnlyList<ConsoleTableRateCellInput> cells)
    {
        var isConsoleTable = PilotSeed.IsConsoleOrTableGroup(groupId);
        var effectiveKeys = new HashSet<(int? Players, PlayMode Mode, bool Special)>();
        foreach (var cell in cells)
        {
            if (cell.HourlyToman <= 0)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "invalid_rate", InvalidRateMessage);
            }

            if (cell.Mode == PlayMode.Offline || isConsoleTable)
            {
                if (cell.PlayerCount is < 1 or > 4)
                {
                    throw new ApiException(StatusCodes.Status400BadRequest, "invalid_rate", InvalidRateMessage);
                }
            }

            var players = EffectivePlayerCount(groupId, cell);
            var key = (players, cell.Mode, cell.IsSpecialBand);
            if (!effectiveKeys.Add(key))
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "invalid_rate", InvalidRateMessage);
            }
        }
    }

    private static int? EffectivePlayerCount(string groupId, ConsoleTableRateCellInput cell)
    {
        if (cell.Mode == PlayMode.Online && !PilotSeed.IsConsoleOrTableGroup(groupId))
        {
            return null;
        }

        return cell.PlayerCount;
    }

    private async Task UpsertCellAsync(string groupId, ConsoleTableRateCellInput cell, CancellationToken ct)
    {
        int? players = cell.Mode == PlayMode.Online && !PilotSeed.IsConsoleOrTableGroup(groupId)
            ? null
            : cell.PlayerCount;
        if (cell.Mode == PlayMode.Online && PilotSeed.IsConsoleOrTableGroup(groupId))
        {
            players = cell.PlayerCount;
        }
        else if (cell.Mode == PlayMode.Online)
        {
            players = null;
        }

        var modeStr = cell.Mode.ToString();
        var row = await db.RateLines.FirstOrDefaultAsync(
            l => l.GroupId == groupId
                && l.PlayMode == modeStr
                && l.PlayerCount == players
                && l.IsSpecialBand == cell.IsSpecialBand,
            ct);
        if (row is null)
        {
            db.RateLines.Add(new RateLineEntity
            {
                GroupId = groupId,
                PlayMode = modeStr,
                PlayerCount = players,
                IsSpecialBand = cell.IsSpecialBand,
                HourlyToman = cell.HourlyToman,
            });
        }
        else
        {
            row.HourlyToman = cell.HourlyToman;
        }
    }

    private async Task<object> LoadGroupAsync(string groupId, CancellationToken ct)
    {
        var lines = await db.RateLines.AsNoTracking().Where(l => l.GroupId == groupId).ToListAsync(ct);
        var group = await db.StationGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId, ct);
        long? SharedOnline(PlayMode mode, bool special) => PilotSeed.IsConsoleOrTableGroup(groupId)
            ? null
            : Find(lines, mode, null, special);
        var sharedOnlineDay = SharedOnline(PlayMode.Online, false);
        var sharedOnlineNight = SharedOnline(PlayMode.Online, true);
        var rows = new List<object>();
        for (var players = 1; players <= 4; players++)
        {
            var onlineDay = PilotSeed.IsConsoleOrTableGroup(groupId)
                ? Find(lines, PlayMode.Online, players, false)
                : sharedOnlineDay;
            var onlineNight = PilotSeed.IsConsoleOrTableGroup(groupId)
                ? Find(lines, PlayMode.Online, players, true)
                : sharedOnlineNight;
            rows.Add(new
            {
                playerCount = players,
                onlineDay,
                onlineNight,
                offlineDay = Find(lines, PlayMode.Offline, players, false),
                offlineNight = Find(lines, PlayMode.Offline, players, true),
            });
        }

        return new
        {
            groupId,
            displayName = group?.Name ?? groupId,
            rows,
        };
    }

    private static long? Find(IReadOnlyList<RateLineEntity> lines, PlayMode mode, int? players, bool special)
    {
        if (mode == PlayMode.Online && players is null)
        {
            return lines.FirstOrDefault(l =>
                l.PlayMode == mode.ToString() && l.PlayerCount == null && l.IsSpecialBand == special)?.HourlyToman;
        }

        return lines.FirstOrDefault(l =>
            l.PlayMode == mode.ToString() && l.PlayerCount == players && l.IsSpecialBand == special)?.HourlyToman;
    }
}

public sealed record ConsoleTableRateCellInput(
    int PlayerCount,
    PlayMode Mode,
    bool IsSpecialBand,
    long HourlyToman);
