using GameClub.Server.Data;
using GameClub.Server.Operator;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class IncomeMonthDayTableQueryShapeTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public void im11a_t18_pending_query_sql_contains_working_day_bounds()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sql = IncomeMonthDayPending.ExplainBoundedMonthQuerySql(db, 1405, 8);
        Assert.Contains("WorkingDayYear", sql, StringComparison.Ordinal);
        Assert.Contains("WorkingDayMonth", sql, StringComparison.Ordinal);
        Assert.Contains("WorkingDayDay", sql, StringComparison.Ordinal);
        Assert.Contains("@y1", sql, StringComparison.Ordinal);
        Assert.Contains("@y2", sql, StringComparison.Ordinal);
        Assert.Contains(">", sql, StringComparison.Ordinal);
        Assert.Contains("<", sql, StringComparison.Ordinal);
    }
}