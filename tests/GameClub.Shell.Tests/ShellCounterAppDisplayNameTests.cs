using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellCounterAppDisplayNameTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("repository root not found");
    }

    [Fact]
    public void counter_app_display_name_constant_is_strictly_checkpoint()
    {
        Assert.Equal("Checkpoint", ShellBranding.CounterAppDisplayName);
        Assert.DoesNotContain("Server", ShellBranding.CounterAppDisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public void main_window_title_is_checkpoint_and_window_chrome_does_not_force_rtl()
    {
        var xamlPath = Path.Combine(RepoRoot(), "src", "GameClub.Shell", "MainWindow.xaml");
        var xaml = File.ReadAllText(xamlPath);
        Assert.Contains("Title=\"Checkpoint\"", xaml, StringComparison.Ordinal);
        var firstClose = xaml.IndexOf('>');
        Assert.True(firstClose > 0, "MainWindow.xaml missing Window open tag");
        var windowOpenTag = xaml[..firstClose];
        Assert.DoesNotContain("FlowDirection", windowOpenTag, StringComparison.Ordinal);
    }

    [Fact]
    public void shell_tray_host_uses_checkpoint_for_default_tooltip_and_first_close_balloon_title()
    {
        var path = Path.Combine(RepoRoot(), "src", "GameClub.Shell", "Shell", "ShellTrayHost.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("ShellBranding.CounterAppDisplayName", src, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u200fچک‌پوینت", src, StringComparison.Ordinal);
        Assert.DoesNotContain("Checkpoint Server", src, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void offline_html_document_title_is_checkpoint()
    {
        var path = Path.Combine(RepoRoot(), "src", "GameClub.Shell", "Assets", "offline.html");
        var html = File.ReadAllText(path);
        Assert.Contains("<title>Checkpoint</title>", html, StringComparison.OrdinalIgnoreCase);
    }
}
