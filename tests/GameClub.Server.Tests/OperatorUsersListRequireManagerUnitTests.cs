using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Tests;

/// <summary>
/// ADJ-1 / AC-6 / M-01 / M-05 — DB-free unit tests for OperatorUserService.ListAsync.
/// AppDbContext uses Host=invalid.invalid so a post-guard query cannot succeed silently.
/// </summary>
public sealed class OperatorUsersListRequireManagerUnitTests
{
    [Fact]
    public async Task ac6_operator_list_async_throws_forbidden_before_db_query()
    {
        var service = CreateService(UserRole.Operator);

        var ex = await Assert.ThrowsAsync<ApiException>(() => service.ListAsync(CancellationToken.None));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.Status);
        Assert.Equal("forbidden", ex.Code);
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Owner)]
    public async Task ac6_manager_or_owner_list_async_passes_guard_and_hits_connection_failure(UserRole role)
    {
        var service = CreateService(role);

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => service.ListAsync(CancellationToken.None));

        Assert.False(ex is ApiException api && api.Status == StatusCodes.Status403Forbidden && api.Code == "forbidden");
    }

    private static OperatorUserService CreateService(UserRole role)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=invalid.invalid;Database=gameclub_test_list_guard_unused;Username=x;Password=x")
            .Options;
        var db = new AppDbContext(options);
        var context = new OperatorContext { UserId = Guid.NewGuid(), Role = role };
        var clock = new TestMutableClock(DateTimeOffset.UtcNow);
        var audit = new AuditService(db, clock, context);
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        return new OperatorUserService(db, audit, context, tracker, clock);
    }
}
