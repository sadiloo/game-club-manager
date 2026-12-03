namespace GameClub.Server.Operator;

public interface IIncomeMonthDayTableBuildCoordinator
{
    Task AfterMonthlyBeforePendingAsync(CancellationToken ct);
}

public sealed class IncomeMonthDayTableBuildCoordinator : IIncomeMonthDayTableBuildCoordinator
{
    public Func<CancellationToken, Task>? AfterMonthlyBeforePending { get; set; }

    public Task AfterMonthlyBeforePendingAsync(CancellationToken ct)
        => AfterMonthlyBeforePending?.Invoke(ct) ?? Task.CompletedTask;
}