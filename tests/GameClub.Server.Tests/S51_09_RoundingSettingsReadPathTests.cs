using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// S51-09 follow-ups (Issue #94): AC-1 untracked reads, AC-2 staleness, AC-3 seed, AC-4 same-scope update.
/// ADJ-1: AC-2 must not Clear/Reload/detach after out-of-band update.
/// </summary>
[Collection("server")]
public sealed class S51_09_RoundingSettingsReadPathTests(GameClubWebApplicationFactory factory)
{
    private static JsonElement El(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string FullJson(
        bool enabled = true,
        long step = 5000,
        string direction = "Up",
        bool apply = true,
        long walletMin = 5000,
        bool allowDebt = true)
        => $$"""
            {"enabled":{{(enabled ? "true" : "false")}},"stepToman":{{step}},"direction":"{{direction}}","applyToWallet":{{(apply ? "true" : "false")}},"walletMinBillToman":{{walletMin}},"allowWalletShortBalanceDebt":{{(allowDebt ? "true" : "false")}}}
            """;

    private static async Task ResetRoundingRowAsync(AppDbContext db)
    {
        var row = await db.BranchRounding.SingleAsync();
        row.Enabled = true;
        row.StepToman = 5_000;
        row.Direction = "Up";
        row.ApplyToWallet = false;
        row.WalletMinBillToman = 5_000;
        row.AllowWalletShortBalanceDebt = true;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private async Task<(IServiceScope Scope, RoundingSettingsService Svc, AppDbContext Db)> ReadyAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await ResetRoundingRowAsync(db);
        var managerId = await db.OperatorUsers.Where(u => u.Username == "manager").Select(u => u.Id).SingleAsync();
        var op = scope.ServiceProvider.GetRequiredService<OperatorContext>();
        op.UserId = managerId;
        op.Role = UserRole.Manager;
        var svc = scope.ServiceProvider.GetRequiredService<RoundingSettingsService>();
        return (scope, svc, db);
    }

    [Fact]
    public async Task get_async_with_row_present_leaves_branch_rounding_untracked()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            _ = await svc.GetAsync();
            Assert.Empty(db.ChangeTracker.Entries<BranchRoundingEntity>());
        }
    }

    [Fact]
    public async Task get_live_async_with_row_present_leaves_branch_rounding_untracked()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            _ = await svc.GetLiveAsync();
            Assert.Empty(db.ChangeTracker.Entries<BranchRoundingEntity>());
        }
    }

    [Fact]
    public async Task get_live_async_sees_out_of_band_step_and_direction_change_same_scope()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            var first = await svc.GetLiveAsync();
            Assert.Equal(5_000, first.StepToman);
            Assert.Equal("Up", first.Direction);

            // ADJ-1: ExecuteUpdateAsync only — no ChangeTracker.Clear / Reload / detach.
            await db.BranchRounding.ExecuteUpdateAsync(s => s
                .SetProperty(r => r.StepToman, 3_000)
                .SetProperty(r => r.Direction, "Down"));

            var second = await svc.GetLiveAsync();
            Assert.Equal(3_000, second.StepToman);
            Assert.Equal("Down", second.Direction);
        }
    }

    [Fact]
    public async Task get_async_sees_out_of_band_step_and_direction_change_same_scope()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            var first = await svc.GetAsync();
            Assert.Equal(5_000, first.StepToman);
            Assert.Equal("Up", first.Direction);

            await db.BranchRounding.ExecuteUpdateAsync(s => s
                .SetProperty(r => r.StepToman, 3_000)
                .SetProperty(r => r.Direction, "Down"));

            var second = await svc.GetAsync();
            Assert.Equal(3_000, second.StepToman);
            Assert.Equal("Down", second.Direction);
        }
    }

    [Fact]
    public async Task missing_row_get_async_seeds_exact_defaults_once()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            await db.BranchRounding.ExecuteDeleteAsync();
            db.ChangeTracker.Clear();

            var dto = await svc.GetAsync();
            Assert.True(dto.Enabled);
            Assert.Equal(5_000, dto.StepToman);
            Assert.Equal("Up", dto.Direction);
            Assert.True(dto.ApplyToWallet);
            Assert.Equal(5_000, dto.WalletMinBillToman);
            Assert.True(dto.AllowWalletShortBalanceDebt);

            Assert.Equal(1, await db.BranchRounding.CountAsync());
            Assert.Equal(1, await db.BranchRounding.Select(r => r.Id).SingleAsync());

            _ = await svc.GetAsync();
            Assert.Equal(1, await db.BranchRounding.CountAsync());
        }
    }

    [Fact]
    public async Task update_async_after_get_async_same_scope_persists_without_tracker_conflict()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            _ = await svc.GetAsync();
            var updated = await svc.UpdateAsync(El(FullJson(step: 2500, direction: "Down", apply: false)));
            Assert.Equal(2500, updated.StepToman);
            Assert.Equal("Down", updated.Direction);

            db.ChangeTracker.Clear();
            var stored = await db.BranchRounding.AsNoTracking().SingleAsync();
            Assert.Equal(2500, stored.StepToman);
            Assert.Equal("Down", stored.Direction);
        }
    }

    [Fact]
    public async Task update_async_when_row_missing_seeds_and_persists()
    {
        var (scope, svc, db) = await ReadyAsync();
        using (scope)
        {
            await db.BranchRounding.ExecuteDeleteAsync();
            db.ChangeTracker.Clear();

            var updated = await svc.UpdateAsync(El(FullJson(step: 2500, direction: "Down", apply: false)));
            Assert.Equal(2500, updated.StepToman);
            Assert.Equal("Down", updated.Direction);
            Assert.Equal(1, await db.BranchRounding.CountAsync());

            db.ChangeTracker.Clear();
            var stored = await db.BranchRounding.AsNoTracking().SingleAsync();
            Assert.Equal(2500, stored.StepToman);
            Assert.Equal("Down", stored.Direction);
            Assert.False(stored.ApplyToWallet);
        }
    }
}
