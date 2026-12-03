namespace GameClub.Server.Tests;

/// <summary>Test harness hook for <see cref="IncomeMonthDayBuildBarrierCoordinator"/> (income-11a t11).</summary>
internal sealed class IncomeMonthDayBuildBarrierGate
{
    public Func<CancellationToken, Task>? AfterMonthlyBeforePending { get; set; }
}