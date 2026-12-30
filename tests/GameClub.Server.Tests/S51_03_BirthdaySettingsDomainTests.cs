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
public sealed class S51_03_BirthdaySettingsDomainTests(GameClubWebApplicationFactory factory)
{
    private static JsonElement El(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private async Task<IServiceScope> ReadyScopeAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        _ = await factory.CreateOperatorClientAsync("owner", "5678");
        var scope = factory.Services.CreateScope();
        var op = scope.ServiceProvider.GetRequiredService<OperatorContext>();
        op.UserId = Guid.NewGuid();
        op.Role = UserRole.Owner;
        return scope;
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Birthday_percent_outside_0_100_throws_invalid_cap(int percent)
    {
        using var scope = await ReadyScopeAsync();
        var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            wallet.UpdateBirthdaySettingsAsync(El(percent.ToString()), "birth_month", El("1"), "on_and_after", CancellationToken.None));
        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal("invalid_cap", ex.Code);
        Assert.Equal("سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.", ex.Message);
        var after = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        Assert.Equal(before.BirthdayPercent, after.BirthdayPercent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task Birthday_percent_0_and_100_accepted(int percent)
    {
        using var scope = await ReadyScopeAsync();
        var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
        await wallet.UpdateBirthdaySettingsAsync(El(percent.ToString()), "birth_month", El("1"), "on_and_after", CancellationToken.None);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nope")]
    public async Task Birthday_bad_windowKind_throws_invalid_policy(string kind)
    {
        using var scope = await ReadyScopeAsync();
        var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            wallet.UpdateBirthdaySettingsAsync(El("10"), kind, El("1"), "on_and_after", CancellationToken.None));
        Assert.Equal("invalid_policy", ex.Code);
        Assert.Equal("تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.", ex.Message);
        var after = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        Assert.Equal(before.BirthdayWindowKind, after.BirthdayWindowKind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Birthday_windowDays_below_1_throws_invalid_window_days(int days)
    {
        using var scope = await ReadyScopeAsync();
        var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            wallet.UpdateBirthdaySettingsAsync(El("10"), "exact_day", El(days.ToString()), "on_and_after", CancellationToken.None));
        Assert.Equal("invalid_window_days", ex.Code);
        Assert.Equal("تعداد روزهای بازه باید دست‌کم ۱ باشد.", ex.Message);
        var after = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        Assert.Equal(before.BirthdayWindowDays, after.BirthdayWindowDays);
    }

    [Fact]
    public async Task Birthday_windowDays_1_accepted()
    {
        using var scope = await ReadyScopeAsync();
        var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
        await wallet.UpdateBirthdaySettingsAsync(El("10"), "day_window", El("1"), "on_and_after", CancellationToken.None);
    }
}
