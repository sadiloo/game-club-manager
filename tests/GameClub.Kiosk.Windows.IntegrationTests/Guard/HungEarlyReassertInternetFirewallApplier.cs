#if NET48
using System.Threading;
using GameClub.Kiosk.Guard.Internet;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>Blocks <see cref="Apply"/> until released (simulates hung early reassert OFF apply).</summary>
internal sealed class HungEarlyReassertInternetFirewallApplier : IInternetFirewallApplier
{
    private readonly InternetFirewallApplier _inner = new();
    private readonly ManualResetEventSlim _release = new(false);

    internal void Release() => _release.Set();

    public string Apply(InternetGuardConfig config, bool on)
    {
        _release.Wait();
        return _inner.Apply(config, on);
    }

    public string RunResetScript() => _inner.RunResetScript();
}
#endif