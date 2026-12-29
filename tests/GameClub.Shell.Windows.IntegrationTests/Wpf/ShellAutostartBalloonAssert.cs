#if NET48
using System.Linq;
using System.Windows.Forms;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

internal static class ShellAutostartBalloonAssert
{
    internal static void EqualQ3(string title, string text, ToolTipIcon icon)
    {
        Assert.Equal(ToolTipIcon.Warning, icon);
        Assert.Equal("\u200f" + ShellAutostartCopy.BalloonTitle, title);
        var expectedText = "\u200f"
                           + ShellAutostartCopy.BalloonLine1
                           + ShellAutostartCopy.BalloonLineSeparator
                           + ShellAutostartCopy.BalloonLine2;
        Assert.Equal(expectedText, text);
        AssertLine2Hamza(text);
    }

    private static void AssertLine2Hamza(string prefixedText)
    {
        var hamzaPhrase = "اجازهٔ";
        var idx = prefixedText.IndexOf(hamzaPhrase, System.StringComparison.Ordinal);
        Assert.True(idx >= 0, "balloon text missing hamza phrase");
        var segment = prefixedText.Substring(idx, hamzaPhrase.Length);
        Assert.Equal(
            new[] { (int)'ا', (int)'ج', (int)'ا', (int)'ز', (int)'ه', (int)'\u0654' },
            segment.Select(c => (int)c));
    }
}
#endif
