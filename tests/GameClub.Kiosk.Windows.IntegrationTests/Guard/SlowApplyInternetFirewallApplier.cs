#if NET48
using System.Threading;
using GameClub.Kiosk.Guard.Internet;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>Harness — delays apply on ON commands so status can be checked concurrently.</summary>
internal sealed class SlowApplyInternetFirewallApplier : IInternetFirewallApplier
{
    private readonly InternetFirewallApplier _inner = new();
    private readonly int _applyOnDelayMs;
    private readonly ManualResetEventSlim _releaseDelay = new(false);

    internal SlowApplyInternetFirewallApplier(int applyOnDelayMs) => _applyOnDelayMs = applyOnDelayMs;

    internal void ReleaseApplyDelay() => _releaseDelay.Set();

    public string Apply(InternetGuardConfig config, bool on)
    {
        if (on && _applyOnDelayMs > 0)
        {
            _releaseDelay.Wait(_applyOnDelayMs);
        }

        return _inner.Apply(config, on);
    }

    public string RunResetScript() => _inner.RunResetScript();
}

/// <summary>Blocks ON apply until <see cref="ReleaseOnApply"/> so drift can queue on the firewall gate.</summary>
internal sealed class BlockingOnApplyInternetFirewallApplier : IInternetFirewallApplier
{
    private readonly InternetFirewallApplier _inner = new();
    private readonly ManualResetEventSlim _releaseOnApply = new(false);
    private readonly ManualResetEventSlim _onApplyHoldEntered = new(false);

    internal ManualResetEventSlim OnApplyHoldEntered => _onApplyHoldEntered;

    internal void ReleaseOnApply() => _releaseOnApply.Set();

    public string Apply(InternetGuardConfig config, bool on)
    {
        if (on)
        {
            _onApplyHoldEntered.Set();
            _releaseOnApply.Wait();
        }

        return _inner.Apply(config, on);
    }

    public string RunResetScript() => _inner.RunResetScript();
}
#endif