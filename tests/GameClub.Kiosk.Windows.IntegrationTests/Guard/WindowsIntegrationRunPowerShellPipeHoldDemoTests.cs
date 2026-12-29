#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// RED demo for CI item 2: enabled only when
/// <see cref="WindowsIntegrationRunPowerShell.PipeHoldDemoEnv"/>=1.
/// </summary>
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsIntegrationRunPowerShellPipeHoldDemoTests
{
    [Fact]
    public async Task pipe_hold_demo_fails_fast_with_drain_timeout_marker()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        if (!string.Equals(
                Environment.GetEnvironmentVariable(WindowsIntegrationRunPowerShell.PipeHoldDemoEnv),
                "1",
                StringComparison.Ordinal))
        {
            return;
        }

        var sw = Stopwatch.StartNew();
        var ex = await Assert.ThrowsAsync<TimeoutException>(async () =>
        {
            await Task.Run(() => WindowsIntegrationRunPowerShell.Run("exit 0"));
        });
        sw.Stop();
        Assert.Contains(
            WindowsIntegrationRunPowerShell.DrainTimeoutMarker,
            ex.Message,
            StringComparison.Ordinal);
        Assert.True(sw.ElapsedMilliseconds < 25_000, $"elapsed={sw.ElapsedMilliseconds}");
    }
}
#endif