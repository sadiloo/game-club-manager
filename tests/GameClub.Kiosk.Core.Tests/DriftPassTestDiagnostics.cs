using System.Collections.Generic;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

internal sealed class DriftPassTestDiagnostics : IInternetFirewallDriftPassDiagnostics
{
    internal IList<string> InvokedScripts { get; } = new List<string>();

    internal IList<string> MutatingMarkers { get; } = new List<string>();

    public void RecordInvokedScript(string script) => InvokedScripts.Add(script);

    public void RecordMutatingMarker(string marker) => MutatingMarkers.Add(marker);
}
