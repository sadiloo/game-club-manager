using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class VariantCWave2Tests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task W2_database_seed_includes_console_and_table_groups_on_existing_db()
    {
        await S3TestHelpers.ResetAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await db.StationGroups.AnyAsync(g => g.Id == PilotSeed.ConsoleGroupId));
            Assert.True(await db.StationGroups.AnyAsync(g => g.Id == PilotSeed.TableGroupId));
            Assert.True(await db.StationGroups.AnyAsync(g => g.Id == BuffetSaleConstants.VirtualGroupId));
            Assert.True(await db.Stations.AnyAsync(s => s.Id == BuffetSaleConstants.VirtualStationId));
        }
    }

    [Fact]
    public async Task W2_M33_buffet_only_station_deactivate_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var stations = scope.ServiceProvider.GetRequiredService<StationService>();
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            stations.DeactivateAsync(BuffetSaleConstants.VirtualStationId, default));
        Assert.Equal(StatusCodes.Status409Conflict, ex.Status);
        Assert.Equal("not_eligible", ex.Code);
    }

    [Fact]
    public async Task W2_T03_console_table_rates_reject_non_positive_and_unknown_group()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var badGroup = await mgr.PutAsJsonAsync(
            "/api/operator/console-table-rates/pc-normal",
            new { cells = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, badGroup.StatusCode);

        var before = await dbRateCount(factory, PilotSeed.ConsoleGroupId);
        var badRate = await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 0 },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, badRate.StatusCode);
        Assert.Equal(before, await dbRateCount(factory, PilotSeed.ConsoleGroupId));
    }

    [Fact]
    public async Task W2_T12_ps5_at_0200_tehran_night_hourly_unchanged_after_console_band_exists()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 50_000 },
                    new { playerCount = 1, mode = "Offline", isSpecialBand = true, hourlyToman = 70_000 },
                },
            });

        factory.Clock.SetTehran(2026, 6, 3, 2, 0);
        using var scope = factory.Services.CreateScope();
        var rates = scope.ServiceProvider.GetRequiredService<Services.RateConfigService>();
        var snapshot = await rates.LoadAsync(default);
        var quote = RateResolver.Resolve(
            snapshot.Card,
            SpecialDayCalendar.Empty,
            GameClub.Billing.TehranTime.At(2026, 6, 3, 2, 0),
            GameTimerReference.Ps5GroupId,
            PlayMode.Online,
            1);
        Assert.Equal(GameTimerReference.Ps5OnlineSpecialHourly, quote.HourlyRateToman);
    }

    [Fact]
    public async Task W2_T04_console_night_and_day_rates_after_manager_put()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 2, mode = "Offline", isSpecialBand = false, hourlyToman = 90_000 },
                    new { playerCount = 2, mode = "Offline", isSpecialBand = true, hourlyToman = 110_000 },
                },
            });

        using var scope = factory.Services.CreateScope();
        var rates = scope.ServiceProvider.GetRequiredService<Services.RateConfigService>();
        var snapshot = await rates.LoadAsync(default);
        factory.Clock.SetTehran(2026, 6, 3, 2, 0);
        var night = RateResolver.Resolve(
            snapshot.Card,
            SpecialDayCalendar.Empty,
            GameClub.Billing.TehranTime.At(2026, 6, 3, 2, 0),
            PilotSeed.ConsoleGroupId,
            PlayMode.Offline,
            2);
        Assert.Equal(110_000, night.HourlyRateToman);

        factory.Clock.SetTehran(2026, 6, 3, 9, 0);
        var day = RateResolver.Resolve(
            snapshot.Card,
            SpecialDayCalendar.Empty,
            GameClub.Billing.TehranTime.At(2026, 6, 3, 9, 0),
            PilotSeed.ConsoleGroupId,
            PlayMode.Offline,
            2);
        Assert.Equal(90_000, day.HourlyRateToman);
    }

    [Fact]
    public async Task W2_T01_last_active_manager_blocks_deactivate()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sole = await db.OperatorUsers.SingleAsync(u => u.Role == UserRole.Manager && u.IsActive);
        var res = await mgr.PostAsync($"/api/operator/users/{sole.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(OperatorUserAdminService.LastActiveManagerMessage, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task W2_T02_station_deactivate_blocked_when_open_session()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(factory.CreateClientWithKey(), op, "PS5-W2", 1);
        _ = await S3TestHelpers.StartSession(factory.CreateClientWithKey(), "PS5-W2", 1);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var res = await mgr.PostAsync("/api/operator/stations/admin/PS5-W2/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task W2_T07_transfer_preview_requires_auth()
    {
        await S3TestHelpers.ResetAsync(factory);
        var anon = factory.CreateClient();
        var res = await anon.GetAsync("/api/operator/sessions/00000000-0000-0000-0000-000000000001/transfer-preview?targetStationId=x");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task W2_T08_operator_forbidden_on_manager_console_table_rates()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var res = await op.GetAsync("/api/operator/console-table-rates");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

  [Fact]
    public async Task W2_M61_rejects_pc_vip_group_on_console_table_rates_put()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var res = await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.PcVipGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    private static async Task<int> dbRateCount(GameClubWebApplicationFactory factory, string groupId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.RateLines.CountAsync(l => l.GroupId == groupId);
    }
}
