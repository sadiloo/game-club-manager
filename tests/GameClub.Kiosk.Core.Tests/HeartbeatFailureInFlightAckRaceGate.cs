namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// Test-owned gate for <c>two_heartbeat_failures_without_stale_ack_show_no_server_response</c>.
/// Holds the failing heartbeat handler so consecutive failures cannot accumulate until
/// <see cref="ReleaseFailures"/> — forcing the unfixed wall-clock poll to miss the bar.
/// The fixed test releases this gate, then awaits <c>ConsecutiveHeartbeatFailures &gt;= 2</c>.
/// </summary>
internal sealed class HeartbeatFailureInFlightAckRaceGate
{
    private readonly TaskCompletionSource<bool> _releaseFailures =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Task WaitUntilFailuresReleasedAsync(CancellationToken ct) =>
        _releaseFailures.Task.WaitAsync(ct);

    internal void ReleaseFailures() => _releaseFailures.TrySetResult(true);
}
