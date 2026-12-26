using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class CheckpointLayoutResolverTests
{
    [Fact]
    public void unified_marker_resolves_custom_config_and_logs()
    {
        var root = Path.Combine(Path.GetTempPath(), "gc-shell-layout-" + Guid.NewGuid().ToString("N"));
        var serverDir = Path.Combine(root, "Server");
        Directory.CreateDirectory(serverDir);
        Directory.CreateDirectory(Path.Combine(root, "config"));
        File.WriteAllText(
            Path.Combine(root, "config", "install-layout.json"),
            "{\"layout\":\"unified\",\"dataRoot\":\"" + root.Replace("\\", "\\\\") + "\"}");
        try
        {
            var layout = CheckpointLayoutResolver.Resolve(serverDir);
            Assert.Equal("unified", layout.Layout);
            Assert.Equal(Path.Combine(root, "config", "server.json"), layout.ServerJsonPath);
            Assert.Equal(Path.Combine(root, "logs"), layout.LogsDir);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void unified_marker_resolves_when_shell_exe_lives_in_app_shell()
    {
        var root = Path.Combine(Path.GetTempPath(), "gc-shell-layout-shell-" + Guid.NewGuid().ToString("N"));
        var shellDir = Path.Combine(root, "Shell");
        Directory.CreateDirectory(shellDir);
        Directory.CreateDirectory(Path.Combine(root, "config"));
        File.WriteAllText(
            Path.Combine(root, "config", "install-layout.json"),
            "{\"layout\":\"unified\",\"dataRoot\":\"" + root.Replace("\\", "\\\\") + "\"}");
        try
        {
            var parent = Directory.GetParent(shellDir);
            Assert.NotNull(parent);
            Assert.Equal(Path.GetFullPath(root), Path.GetFullPath(parent!.FullName));

            var layout = CheckpointLayoutResolver.Resolve(shellDir);
            Assert.Equal("unified", layout.Layout);
            Assert.Equal(Path.Combine(root, "config", "server.json"), layout.ServerJsonPath);
            Assert.Equal(Path.Combine(root, "logs"), layout.LogsDir);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void missing_marker_falls_back_to_program_data()
    {
        var empty = Path.Combine(Path.GetTempPath(), "gc-shell-empty-" + Guid.NewGuid().ToString("N"), "Server");
        Directory.CreateDirectory(empty);
        try
        {
            var layout = CheckpointLayoutResolver.Resolve(empty);
            Assert.Equal(CheckpointLayoutResolver.LegacyProgramDataRoot, layout.DataRoot);
        }
        finally
        {
            Directory.Delete(Directory.GetParent(empty)!.FullName, recursive: true);
        }
    }
}
