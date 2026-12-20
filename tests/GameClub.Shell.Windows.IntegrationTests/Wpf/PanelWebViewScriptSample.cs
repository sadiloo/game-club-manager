#if NET48
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

/// <summary>
/// Test-only WebView2 script sample seam. <see cref="ForceEmptyResults"/> makes the next
/// N script evaluations return an empty payload so CI keeps killing an unguarded
/// <c>JsonDocument.Parse</c> in PlanA offline waits (Issue #81 / AC-2 / M-01).
/// </summary>
internal static class PanelWebViewScriptSample
{
    private static int _forceEmptyRemaining;

    public static void ForceEmptyResults(int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        Volatile.Write(ref _forceEmptyRemaining, count);
    }

    public static void Reset() => Volatile.Write(ref _forceEmptyRemaining, 0);

    /// <summary>
    /// When a forced-empty slot is consumed, <paramref name="emptyPayload"/> is set to
    /// <c>""</c> and the method returns true. Used by unit tests and <see cref="ExecuteScriptAsync"/>.
    /// </summary>
    public static bool TryConsumeForcedEmpty(out string emptyPayload)
    {
        while (true)
        {
            var left = Volatile.Read(ref _forceEmptyRemaining);
            if (left <= 0)
            {
                emptyPayload = "";
                return false;
            }

            if (Interlocked.CompareExchange(ref _forceEmptyRemaining, left - 1, left) == left)
            {
                emptyPayload = "";
                return true;
            }
        }
    }

    public static async Task<string> ExecuteScriptAsync(CoreWebView2 core, string script)
    {
        if (core is null)
        {
            throw new ArgumentNullException(nameof(core));
        }

        if (TryConsumeForcedEmpty(out var empty))
        {
            return empty;
        }

        return await core.ExecuteScriptAsync(script).ConfigureAwait(false);
    }
}
#endif
