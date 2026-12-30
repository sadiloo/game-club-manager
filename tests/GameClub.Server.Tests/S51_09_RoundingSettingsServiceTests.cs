using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_09_RoundingSettingsServiceTests(GameClubWebApplicationFactory factory)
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
        // AC-4 / Lane 1: stored ApplyToWallet is always false.
        row.ApplyToWallet = false;
        row.WalletMinBillToman = 5_000;
        row.AllowWalletShortBalanceDebt = true;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private async Task<(IServiceScope Scope, RoundingSettingsService Svc, AppDbContext Db, Guid ManagerId)> ReadyAsync(
        UserRole role = UserRole.Manager)
    {
        await S3TestHelpers.ResetAsync(factory);
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await ResetRoundingRowAsync(db);
        var managerId = await db.OperatorUsers.Where(u => u.Username == "manager").Select(u => u.Id).SingleAsync();
        var op = scope.ServiceProvider.GetRequiredService<OperatorContext>();
        op.UserId = managerId;
        op.Role = role;
        if (role == UserRole.Operator)
        {
            op.UserId = await db.OperatorUsers.Where(u => u.Username == "operator").Select(u => u.Id).SingleAsync();
        }
        else if (role == UserRole.Owner)
        {
            op.UserId = await db.OperatorUsers.Where(u => u.Username == "owner").Select(u => u.Id).SingleAsync();
        }

        var svc = scope.ServiceProvider.GetRequiredService<RoundingSettingsService>();
        return (scope, svc, db, op.UserId ?? Guid.Empty);
    }

    [Fact]
    public async Task get_returns_c1_defaults()
    {
        var (scope, svc, _, _) = await ReadyAsync();
        using (scope)
        {
            var dto = await svc.GetAsync();
            Assert.True(dto.Enabled);
            Assert.Equal(5_000, dto.StepToman);
            Assert.Equal("Up", dto.Direction);
            Assert.False(dto.ApplyToWallet);
            Assert.Equal(5_000, dto.WalletMinBillToman);
            Assert.True(dto.AllowWalletShortBalanceDebt);
        }
    }

    [Fact]
    public async Task operator_get_ok_put_forbidden()
    {
        var (scope, svc, _, _) = await ReadyAsync(UserRole.Operator);
        using (scope)
        {
            var dto = await svc.GetAsync();
            Assert.Equal(5_000, dto.StepToman);
            var ex = await Assert.ThrowsAsync<ApiException>(() => svc.UpdateAsync(El(FullJson(step: 1000))));
            Assert.Equal(StatusCodes.Status403Forbidden, ex.Status);
            Assert.Equal("forbidden", ex.Code);
        }
    }

    [Fact]
    public async Task changing_put_stages_rounding_settings_audit_with_before_after()
    {
        var (scope, svc, db, managerId) = await ReadyAsync();
        using (scope)
        {
            var beforeCount = await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction);
            var dto = await svc.UpdateAsync(El(FullJson(enabled: false, step: 1000, direction: "Down", apply: false, walletMin: 0, allowDebt: false)));
            Assert.False(dto.Enabled);
            Assert.Equal(1000, dto.StepToman);
            Assert.Equal("Down", dto.Direction);
            var rows = await db.AuditLog.Where(a => a.Action == RoundingSettingsService.AuditAction).ToListAsync();
            Assert.Equal(beforeCount + 1, rows.Count);
            var row = rows.OrderByDescending(a => a.Id).First();
            Assert.Equal(managerId, row.ActorUserId);
            Assert.Contains("\"before\"", row.DetailsJson, StringComparison.Ordinal);
            Assert.Contains("\"after\"", row.DetailsJson, StringComparison.Ordinal);
            using var details = JsonDocument.Parse(row.DetailsJson);
            Assert.True(details.RootElement.GetProperty("before").GetProperty("Enabled").GetBoolean());
            Assert.False(details.RootElement.GetProperty("after").GetProperty("Enabled").GetBoolean());
            Assert.Equal(5_000, details.RootElement.GetProperty("before").GetProperty("StepToman").GetInt64());
            Assert.Equal(1000, details.RootElement.GetProperty("after").GetProperty("StepToman").GetInt64());
        }
    }

    [Fact]
    public async Task noop_put_writes_zero_audit()
    {
        var (scope, svc, db, _) = await ReadyAsync();
        using (scope)
        {
            var before = await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction);
            var dto = await svc.UpdateAsync(El(FullJson()));
            Assert.Equal(5_000, dto.StepToman);
            Assert.Equal(before, await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction));
        }
    }

    [Fact]
    public async Task normalizing_legacy_lowercase_up_persists_and_audits()
    {
        var (scope, svc, db, _) = await ReadyAsync();
        using (scope)
        {
            var row = await db.BranchRounding.SingleAsync();
            row.Direction = "up";
            await db.SaveChangesAsync();
            var before = await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction);
            var dto = await svc.UpdateAsync(El(FullJson(direction: "up")));
            Assert.Equal("Up", dto.Direction);
            Assert.Equal(before + 1, await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction));
            Assert.Equal("Up", await db.BranchRounding.AsNoTracking().Select(r => r.Direction).SingleAsync());
        }
    }

    [Fact]
    public async Task failing_put_after_enabled_false_does_not_persist_or_audit()
    {
        var (scope, svc, db, _) = await ReadyAsync();
        using (scope)
        {
            var beforeAudit = await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction);
            var bad = FullJson(enabled: false, step: 0);
            var ex = await Assert.ThrowsAsync<ApiException>(() => svc.UpdateAsync(El(bad)));
            Assert.Equal("invalid_rounding", ex.Code);
            Assert.True(await db.BranchRounding.AsNoTracking().Select(r => r.Enabled).SingleAsync());
            Assert.Equal(beforeAudit, await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction));
        }
    }

    [Fact]
    public async Task live_read_returns_updated_row_not_hardcoded_defaults()
    {
        var (scope, svc, _, _) = await ReadyAsync();
        using (scope)
        {
            await svc.UpdateAsync(El(FullJson(enabled: false, step: 2500, direction: "Down", apply: false, walletMin: 1, allowDebt: false)));
            var live = await svc.GetLiveAsync();
            Assert.False(live.Enabled);
            Assert.Equal(2500, live.StepToman);
            Assert.Equal("Down", live.Direction);
            Assert.False(live.ApplyToWallet);
            Assert.Equal(1, live.WalletMinBillToman);
            Assert.False(live.AllowWalletShortBalanceDebt);
        }
    }

    [Fact]
    public async Task get_returns_stored_direction_as_is()
    {
        var (scope, svc, db, _) = await ReadyAsync();
        using (scope)
        {
            var row = await db.BranchRounding.SingleAsync();
            row.Direction = "up";
            await db.SaveChangesAsync();
            var dto = await svc.GetAsync();
            Assert.Equal("up", dto.Direction);
        }
    }
}
