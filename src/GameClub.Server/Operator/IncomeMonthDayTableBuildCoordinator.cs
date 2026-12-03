namespace GameClub.Server.Operator;

public interface IIncomeMonthDayTableBuildCoordinator
{
    Task AfterMonthlyBeforePendingAsync(CancellationToken ct);
}

public sealed class IncomeMonthDayTableBuildCoordinator : IIncomeMonthDayTableBuildCoordinator
{
    public Task AfterMonthlyBeforePendingAsync(CancellationToken ct) => Task.CompletedTask;
}