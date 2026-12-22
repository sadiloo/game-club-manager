using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>
/// DB-free unit tests for CreateUser role parse / auth-before-validation / PostgresErrors helper.
/// </summary>
public sealed class CreateUserValidationUnitTests
{
    [Fact]
    public async Task ac11_operator_create_async_invalid_role_throws_forbidden_before_parse_result()
    {
        var service = CreateService(UserRole.Operator);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => service.CreateAsync("anyone", "2468", "bogus", CancellationToken.None));

        Assert.Equal(StatusCodes.Status403Forbidden, ex.Status);
        Assert.Equal("forbidden", ex.Code);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("owner")]
    [InlineData(" Manager ")]
    [InlineData("OPERATOR")]
    public async Task unit_manager_valid_role_passes_guard_and_hits_connection_failure(string role)
    {
        var service = CreateService(UserRole.Manager);

        var ex = await Assert.ThrowsAnyAsync<Exception>(
            () => service.CreateAsync("u1", "2468", role, CancellationToken.None));

        Assert.False(ex is ApiException api && api.Code is "forbidden" or "invalid_role");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bogus")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("999")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("02")]
    [InlineData("Owner,Manager")]
    public async Task unit_manager_invalid_role_throws_invalid_role(string? role)
    {
        var service = CreateService(UserRole.Manager);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => service.CreateAsync("u1", "2468", role, CancellationToken.None));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
        Assert.Equal("invalid_role", ex.Code);
    }

    [Fact]
    public void m14_helper_true_only_for_operator_username_unique_violation()
    {
        Assert.True(PostgresErrors.IsOperatorUsernameUniqueViolation(
            WrapUnique("IX_operator_users_Username")));
        Assert.False(PostgresErrors.IsOperatorUsernameUniqueViolation(
            WrapUnique("IX_customers_Mobile")));
        Assert.False(PostgresErrors.IsOperatorUsernameUniqueViolation(
            WrapUnique(null)));
        Assert.False(PostgresErrors.IsOperatorUsernameUniqueViolation(
            WrapState("IX_operator_users_Username", PostgresErrorCodes.DeadlockDetected)));
        Assert.True(PostgresErrors.IsOperatorUsernameUniqueViolation(
            new DbUpdateException("outer", WrapUnique("IX_operator_users_Username"))));
    }

    private static OperatorUserService CreateService(UserRole role)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=invalid.invalid;Database=gameclub_test_create_user_unused;Username=x;Password=x")
            .Options;
        var db = new AppDbContext(options);
        var context = new OperatorContext { UserId = Guid.NewGuid(), Role = role };
        var clock = new TestMutableClock(DateTimeOffset.UtcNow);
        var audit = new AuditService(db, clock, context);
        var tracker = new LoginAttemptTracker(new PanelLoginClientIpPolicyState());
        return new OperatorUserService(db, audit, context, tracker, clock);
    }

    private static DbUpdateException WrapUnique(string? constraintName)
        => WrapState(constraintName, PostgresErrorCodes.UniqueViolation);

    private static DbUpdateException WrapState(string? constraintName, string sqlState)
    {
        var pg = new PostgresException(
            messageText: "test fault",
            severity: "ERROR",
            invariantSeverity: "ERROR",
            sqlState: sqlState,
            constraintName: constraintName);
        return new DbUpdateException("injected postgres fault", pg);
    }
}
