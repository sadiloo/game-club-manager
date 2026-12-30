using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>Issue #24 / 052 — GET /api/operator/grid awaitingBills (Q1–Q6).</summary>
[Collection("server")]
public sealed class StationTileAwaitingBillGridTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    [Fact]
    public async Task playing_plus_resolved_manual_settle_exposes_one_awaiting_bill()
    {
        var (tile, waitingId, collectible) = await SeedPlayingPlusResolvedManualSettleAsync("PC-AB1");
        Assert.Equal("Playing", tile.GetProperty("status").GetString());
        Assert.True(tile.TryGetProperty("awaitingBills", out var bills), "awaitingBills missing");
        Assert.Equal(JsonValueKind.Array, bills.ValueKind);
        Assert.Equal(1, bills.GetArrayLength());
        Assert.Equal(waitingId, bills[0].GetProperty("sessionId").GetGuid());
        Assert.Equal(collectible, bills[0].GetProperty("collectibleToman").GetInt64());
        Assert.True(bills[0].TryGetProperty("startedAtUtc", out _));
        Assert.True(bills[0].TryGetProperty("frozenAtUtc", out _));
    }

    [Fact]
    public async Task playing_plus_waiting_bill_keeps_primary_session_and_live_amount()
    {
        var (tile, waitingId, _) = await SeedPlayingPlusResolvedManualSettleAsync("PC-AB2");
        Assert.Equal("Playing", tile.GetProperty("status").GetString());
        Assert.NotEqual(waitingId, tile.GetProperty("sessionId").GetGuid());
        Assert.True(tile.GetProperty("amountToman").GetInt64() > 0);
        Assert.NotEqual(
            tile.GetProperty("awaitingBills")[0].GetProperty("collectibleToman").GetInt64(),
            tile.GetProperty("amountToman").GetInt64());
    }

    [Fact]
    public async Task unresolved_manual_settle_plus_open_leaves_awaiting_bills_empty()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(_api, "PC-AB3", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var a = await S3TestHelpers.StartSession(_api, "PC-AB3");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, a, TestTimes.T(2026, 6, 3, 15, 0));
        factory.Clock.SetTehran(2026, 6, 3, 15, 1);
        await S3TestHelpers.CheckpointAsync(_api, a, TestTimes.T(2026, 6, 3, 14, 30));
        (await op.PostAsync("/api/operator/stations/PC-AB3/start", null)).EnsureSuccessStatusCode();
        var manualWithBill = await InsertWaitingSessionAsync(
            "PC-AB3",
            SessionStatus.ManualSettle,
            S3TestHelpers.T(2026, 6, 3, 13, 0).UtcDateTime,
            collectible: 50_000,
            unrounded: 50_000,
            timeGross: 50_000);

        var tile = await GetTileAsync(op, "PC-AB3");
        Assert.Equal("Playing", tile.GetProperty("status").GetString());
        Assert.True(tile.TryGetProperty("awaitingBills", out var bills), "awaitingBills missing");
        Assert.Equal(0, bills.GetArrayLength());
        Assert.DoesNotContain(
            manualWithBill,
            bills.EnumerateArray().Select(b => b.GetProperty("sessionId").GetGuid()));
    }

    [Fact]
    public async Task bill_open_sibling_is_listed_on_paused_primary()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-AB4", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var openId = await S3TestHelpers.StartSession(_api, "PS5-AB4", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        (await op.PostAsync($"/api/operator/sessions/{openId}/pause", null)).EnsureSuccessStatusCode();
        var billOpenId = await InsertWaitingSessionAsync(
            "PS5-AB4",
            SessionStatus.BillOpen,
            S3TestHelpers.T(2026, 6, 3, 13, 0).UtcDateTime,
            collectible: 110_000,
            unrounded: 110_000,
            timeGross: 110_000);

        var tile = await GetTileAsync(op, "PS5-AB4");
        Assert.Equal("Paused", tile.GetProperty("status").GetString());
        Assert.True(tile.TryGetProperty("awaitingBills", out var bills), "awaitingBills missing");
        Assert.Equal(1, bills.GetArrayLength());
        Assert.Equal(billOpenId, bills[0].GetProperty("sessionId").GetGuid());
    }

    [Fact]
    public async Task two_waiting_bills_exclude_primary_and_keep_one_remaining()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(_api, "PC-AB5", PilotSeed.PcNormalGroupId);
        var older = await InsertWaitingSessionAsync(
            "PC-AB5", SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 14, 0).UtcDateTime, 80_000, 80_000, 80_000);
        var newer = await InsertWaitingSessionAsync(
            "PC-AB5", SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 16, 0).UtcDateTime, 90_000, 90_000, 90_000);

        var tile = await GetTileAsync(op, "PC-AB5");
        Assert.Equal("Waiting for payment", tile.GetProperty("status").GetString());
        Assert.Equal(newer, tile.GetProperty("sessionId").GetGuid());
        Assert.True(tile.TryGetProperty("awaitingBills", out var bills), "awaitingBills missing");
        Assert.Equal(1, bills.GetArrayLength());
        Assert.Equal(older, bills[0].GetProperty("sessionId").GetGuid());
        Assert.DoesNotContain(newer, bills.EnumerateArray().Select(b => b.GetProperty("sessionId").GetGuid()));
    }

    [Fact]
    public async Task three_waiting_bills_remaining_are_oldest_first()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(_api, "PC-AB6", PilotSeed.PcNormalGroupId);
        var oldest = await InsertWaitingSessionAsync(
            "PC-AB6", SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 12, 0).UtcDateTime, 10_000, 10_000, 10_000);
        var mid = await InsertWaitingSessionAsync(
            "PC-AB6", SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 13, 0).UtcDateTime, 20_000, 20_000, 20_000);
        var newest = await InsertWaitingSessionAsync(
            "PC-AB6", SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 14, 0).UtcDateTime, 30_000, 30_000, 30_000);

        var tile = await GetTileAsync(op, "PC-AB6");
        Assert.Equal(newest, tile.GetProperty("sessionId").GetGuid());
        var bills = tile.GetProperty("awaitingBills");
        Assert.Equal(2, bills.GetArrayLength());
        Assert.Equal(oldest, bills[0].GetProperty("sessionId").GetGuid());
        Assert.Equal(mid, bills[1].GetProperty("sessionId").GetGuid());
        Assert.True(
            bills[0].GetProperty("startedAtUtc").GetDateTime() < bills[1].GetProperty("startedAtUtc").GetDateTime());
    }

    [Fact]
    public async Task equal_started_at_orders_by_session_id_ascending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(_api, "PC-AB7", PilotSeed.PcNormalGroupId);
        var started = S3TestHelpers.T(2026, 6, 3, 14, 0).UtcDateTime;
        var idA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var idB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        await InsertWaitingSessionAsync(
            "PC-AB7", SessionStatus.AwaitingPayment, started, 20_000, 20_000, 20_000, idB);
        await InsertWaitingSessionAsync(
            "PC-AB7", SessionStatus.AwaitingPayment, started, 10_000, 10_000, 10_000, idA);
        var primary = await InsertWaitingSessionAsync(
            "PC-AB7", SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 18, 0).UtcDateTime, 30_000, 30_000, 30_000);

        var tile = await GetTileAsync(op, "PC-AB7");
        Assert.Equal(primary, tile.GetProperty("sessionId").GetGuid());
        var bills = tile.GetProperty("awaitingBills");
        Assert.Equal(2, bills.GetArrayLength());
        Assert.Equal(idA, bills[0].GetProperty("sessionId").GetGuid());
        Assert.Equal(idB, bills[1].GetProperty("sessionId").GetGuid());
    }

    [Fact]
    public async Task awaiting_bill_collectible_is_stored_collectible_not_unrounded_or_gross_sum()
    {
        var (tile, waitingId, _) = await SeedPlayingPlusResolvedManualSettleAsync("PC-AB8");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bill = await db.PendingBills.SingleAsync(b => b.SessionId == waitingId);
            bill.TimeGrossToman = 91_667;
            bill.BuffetGrossToman = 0;
            bill.ServicesGrossToman = 0;
            bill.UnroundedPayableToman = 91_667;
            bill.RoundingToman = 3_333;
            bill.CollectibleToman = 95_000;
            await db.SaveChangesAsync();
        }

        var op = await factory.CreateOperatorClientAsync();
        tile = await GetTileAsync(op, "PC-AB8");
        var row = tile.GetProperty("awaitingBills")[0];
        Assert.Equal(95_000, row.GetProperty("collectibleToman").GetInt64());
        Assert.NotEqual(91_667, row.GetProperty("collectibleToman").GetInt64());
    }

    [Fact]
    public async Task idle_and_buffet_only_tiles_have_empty_awaiting_bills_array()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(_api, "PC-FREE-AB", PilotSeed.PcNormalGroupId);
        var grid = await op.GetFromJsonAsync<JsonElement>("/api/operator/grid");
        var free = grid.EnumerateArray().First(e => e.GetProperty("id").GetString() == "PC-FREE-AB");
        Assert.Equal("Free", free.GetProperty("status").GetString());
        Assert.True(free.TryGetProperty("awaitingBills", out var freeBills), "idle awaitingBills missing");
        Assert.Equal(JsonValueKind.Array, freeBills.ValueKind);
        Assert.Equal(0, freeBills.GetArrayLength());

        var buffet = grid.EnumerateArray().First(e => e.GetProperty("id").GetString() == "buffet-only");
        Assert.True(buffet.TryGetProperty("awaitingBills", out var buffetBills), "buffet awaitingBills missing");
        Assert.Equal(JsonValueKind.Array, buffetBills.ValueKind);
        Assert.Equal(0, buffetBills.GetArrayLength());
    }

    [Fact]
    public async Task awaiting_payment_without_pending_bill_is_omitted()
    {
        var (tile, _, _) = await SeedPlayingPlusResolvedManualSettleAsync("PC-AB9");
        var orphan = await InsertWaitingSessionAsync(
            "PC-AB9",
            SessionStatus.AwaitingPayment,
            S3TestHelpers.T(2026, 6, 3, 13, 0).UtcDateTime,
            collectible: 1,
            unrounded: 1,
            timeGross: 1,
            pendingBill: false);
        var op = await factory.CreateOperatorClientAsync();
        tile = await GetTileAsync(op, "PC-AB9");
        var ids = tile.GetProperty("awaitingBills").EnumerateArray()
            .Select(b => b.GetProperty("sessionId").GetGuid())
            .ToList();
        Assert.DoesNotContain(orphan, ids);
        Assert.Single(ids);
    }

    [Fact]
    public async Task waiting_bill_does_not_leak_across_stations()
    {
        var (_, waitingId, _) = await SeedPlayingPlusResolvedManualSettleAsync("PC-ABA");
        await S3TestHelpers.RegisterPc(_api, "PC-ABB", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 16, 0);
        await S3TestHelpers.StartSession(_api, "PC-ABB");
        var op = await factory.CreateOperatorClientAsync();
        var other = await GetTileAsync(op, "PC-ABB");
        Assert.True(other.TryGetProperty("awaitingBills", out var bills), "awaitingBills missing");
        Assert.Equal(0, bills.GetArrayLength());
        Assert.DoesNotContain(
            waitingId,
            bills.EnumerateArray().Select(b => b.GetProperty("sessionId").GetGuid()));
    }

    private async Task<(JsonElement Tile, Guid WaitingId, long Collectible)> SeedPlayingPlusResolvedManualSettleAsync(
        string stationId)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(_api, stationId, PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var waitingId = await S3TestHelpers.StartSession(_api, stationId);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, waitingId, TestTimes.T(2026, 6, 3, 15, 0));
        factory.Clock.SetTehran(2026, 6, 3, 15, 1);
        await S3TestHelpers.CheckpointAsync(_api, waitingId, TestTimes.T(2026, 6, 3, 14, 30));
        factory.Clock.SetTehran(2026, 6, 3, 15, 2);
        (await op.PostAsync($"/api/operator/stations/{stationId}/start", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/sessions/{waitingId}/manual-settle", new { })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 15, 32);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pending = await db.PendingBills.SingleAsync(b => b.SessionId == waitingId);
        var tile = await GetTileAsync(op, stationId);
        return (tile, waitingId, pending.CollectibleToman);
    }

    private async Task<Guid> InsertWaitingSessionAsync(
        string stationId,
        SessionStatus status,
        DateTime startedAtUtc,
        long collectible,
        long unrounded,
        long timeGross,
        Guid? sessionId = null,
        bool pendingBill = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var snapshotId = await db.Sessions
            .Where(s => s.StationId == stationId)
            .Select(s => s.RateCardSnapshotId)
            .FirstOrDefaultAsync();
        if (snapshotId == 0)
        {
            snapshotId = await db.RateCardSnapshots.Select(s => s.Id).FirstOrDefaultAsync();
        }

        if (snapshotId == 0)
        {
            var rates = scope.ServiceProvider.GetRequiredService<GameClub.Server.Services.RateConfigService>();
            var snap = await rates.CreateSnapshotEntityAsync();
            db.RateCardSnapshots.Add(snap);
            await db.SaveChangesAsync();
            snapshotId = snap.Id;
        }

        var id = sessionId ?? Guid.NewGuid();
        db.Sessions.Add(new PlaySessionEntity
        {
            Id = id,
            StationId = stationId,
            Status = status,
            StartedAtUtc = startedAtUtc,
            EndedAtUtc = startedAtUtc.AddHours(1),
            Mode = PlayMode.Online,
            PlayerCount = 1,
            RateCardSnapshotId = snapshotId,
        });
        if (pendingBill)
        {
            db.PendingBills.Add(new PendingBillEntity
            {
                Id = Guid.NewGuid(),
                SessionId = id,
                FrozenAtUtc = startedAtUtc.AddHours(1),
                OpenedAtUtc = startedAtUtc.AddHours(1),
                TimeGrossToman = timeGross,
                UnroundedPayableToman = unrounded,
                CollectibleToman = collectible,
                RoundingToman = collectible - unrounded,
                Source = status == SessionStatus.BillOpen ? "console_bill" : "pc_stop",
            });
        }

        await db.SaveChangesAsync();
        return id;
    }

    private static async Task<JsonElement> GetTileAsync(HttpClient op, string stationId)
    {
        var grid = await op.GetFromJsonAsync<JsonElement>("/api/operator/grid");
        return grid.EnumerateArray().First(e => e.GetProperty("id").GetString() == stationId);
    }
}
