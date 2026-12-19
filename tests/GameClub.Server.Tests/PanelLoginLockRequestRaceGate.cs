using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>
/// Test-owned gate for the panel-login-lock E2E request-listener race (#76).
/// Holds client-ips GETs until <see cref="ReleaseHeldClientIpsGetsAsync"/> so the test
/// can arm its <c>page.Request</c> observer either before (fixed) or after (forced red) that GET.
/// <see cref="WaitUntilFirstGetHeldAsync"/> barriers until at least one GET is actually held
/// (deterministic RED: no release-before-request race).
/// Uses <c>FallbackAsync</c> so <see cref="PanelLoginLockUiE2eTests"/>'s HttpClient proxy route still runs.
/// </summary>
internal static class PanelLoginLockRequestRaceGate
{
    private static readonly object Gate = new();
    private static readonly List<IRoute> Held = new();
    private static int _armed;
    private static TaskCompletionSource<bool>? _firstHeld;

    internal static async Task InstallHoldAsync(IPage page)
    {
        Volatile.Write(ref _armed, 0);
        lock (Gate)
        {
            Held.Clear();
            _firstHeld = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        await page.RouteAsync("**/api/operator/panel-login-lock/client-ips**", async route =>
        {
            if (route.Request.Method.Equals("GET", StringComparison.OrdinalIgnoreCase)
                && Volatile.Read(ref _armed) == 0
                && !route.Request.Url.Contains("/unlock", StringComparison.OrdinalIgnoreCase))
            {
                TaskCompletionSource<bool>? signal;
                lock (Gate)
                {
                    Held.Add(route);
                    signal = _firstHeld;
                }

                signal?.TrySetResult(true);
                return;
            }

            await route.FallbackAsync();
        });
    }

    internal static void MarkListenerArmed() => Volatile.Write(ref _armed, 1);

    internal static async Task WaitUntilFirstGetHeldAsync(TimeSpan timeout)
    {
        TaskCompletionSource<bool>? tcs;
        lock (Gate)
        {
            tcs = _firstHeld;
        }

        if (tcs is null)
        {
            throw new InvalidOperationException("InstallHoldAsync must run before WaitUntilFirstGetHeldAsync");
        }

        using var cts = new CancellationTokenSource(timeout);
        try
        {
            await tcs.Task.WaitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException(
                $"client-ips GET was not held within {timeout.TotalSeconds:0}s (page.Request vs GET barrier)");
        }
    }

    internal static async Task ReleaseHeldClientIpsGetsAsync()
    {
        List<IRoute> snapshot;
        lock (Gate)
        {
            snapshot = Held.ToList();
            Held.Clear();
        }

        foreach (var route in snapshot)
        {
            await route.FallbackAsync();
        }
    }
}
