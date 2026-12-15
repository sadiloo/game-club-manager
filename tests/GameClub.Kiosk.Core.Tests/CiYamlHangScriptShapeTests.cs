using System;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class CiYamlHangScriptShapeTests
{
    private readonly ITestOutputHelper _output;

    public CiYamlHangScriptShapeTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void windows_hang_script_emits_stderr_marker_before_powershell_launch()
    {
        Console.WriteLine("K1R13_F5_MARKER_NOT_FIRST_BODY_START");
        _output.WriteLine("K1R13_F5_MARKER_NOT_FIRST_BODY_START");
        const string marker = "guard_timeout_stderr_marker";
        const string pidFile = @"C:\temp\gcm-pids.txt";
        var script = CiYamlMutantRedGuardTests.BuildWindowsHangScriptText(marker, pidFile);
        Console.WriteLine("K1R13_F5_MARKER_NOT_FIRST_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_F5_MARKER_NOT_FIRST_BEFORE_ASSERTS");
        var markerIdx = script.IndexOf("echo " + marker + " 1>&2", StringComparison.Ordinal);
        var psIdx = script.IndexOf("powershell", StringComparison.OrdinalIgnoreCase);
        Assert.True(markerIdx >= 0, "K1R13_F5_MARKER_NOT_FIRST marker echo missing");
        Assert.True(psIdx >= 0, "K1R13_F5_MARKER_NOT_FIRST powershell launch missing");
        Assert.True(
            markerIdx < psIdx,
            "K1R13_F5_MARKER_NOT_FIRST marker must be emitted before powershell launch");
    }
}
