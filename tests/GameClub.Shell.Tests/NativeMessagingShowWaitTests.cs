using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class NativeMessagingShowWaitTests
{
    [Fact]
    public void signaling_named_event_invokes_show_callback()
    {
        var eventName = @"Local\CheckpointShell.Show.Test." + Guid.NewGuid().ToString("N");
        using var signaled = new ManualResetEventSlim(false);
        using var wait = NativeMessaging.StartShowWait(eventName, () => signaled.Set());

        NativeMessaging.SignalExistingInstance(eventName);

        Assert.True(signaled.Wait(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void dispose_stops_show_callback_after_signal()
    {
        var eventName = @"Local\CheckpointShell.Show.Test." + Guid.NewGuid().ToString("N");
        var calls = 0;
        var wait = NativeMessaging.StartShowWait(eventName, () => Interlocked.Increment(ref calls));
        wait.Dispose();

        NativeMessaging.SignalExistingInstance(eventName);
        Thread.Sleep(300);

        Assert.Equal(0, calls);
    }
}
