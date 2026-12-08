using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

internal sealed class IncomeMonthDayBuildBarrierCoordinator(IncomeMonthDayBuildBarrierGate gate)
    : IIncomeMonthDayTableBuildCoordinator
{
    public Task AfterMonthlyBeforePendingAsync(CancellationToken ct)
        => gate.AfterMonthlyBeforePending?.Invoke(ct) ?? Task.CompletedTask;
}