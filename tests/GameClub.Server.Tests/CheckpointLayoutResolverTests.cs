using GameClub.Server.Hosting;

namespace GameClub.Server.Tests;

public sealed class CheckpointLayoutResolverTests
{
    [Fact]
    public void unified_marker_beside_server_dir_resolves_custom_root()
    {
        var root = Path.Combine(Path.GetTempPath(), "gc-layout-" + Guid.NewGuid().ToString("N"));
        var serverDir = Path.Combine(root, "Server");
        var configDir = Path.Combine(root, "config");
        Directory.CreateDirectory(serverDir);
        Directory.CreateDirectory(configDir);
        File.WriteAllText(Path.Combine(configDir, "install-layout.json"),
            $$"""
            {"layout":"unified","installRoot":{{Json(root)}},"serverDir":{{Json(serverDir)}},"pgRoot":{{Json(Path.Combine(root, "PostgreSQL"))}},"dataRoot":{{Json(root)}}}
            """);
        try
        {
            var layout = CheckpointLayoutResolver.Resolve(baseDirectory: serverDir);
            Assert.Equal("unified", layout.Layout);
            Assert.Equal(root, layout.InstallRoot);
            Assert.Equal(Path.Combine(root, "config", "server.json"), layout.ServerJsonPath);
            Assert.Equal(Path.Combine(root, "logs"), layout.LogsDir);
            Assert.Equal(Path.Combine(root, "backups"), layout.BackupsDir);
            Assert.Equal(Path.Combine(root, "pgdata"), layout.PgDataDir);
            Assert.Equal(Path.Combine(root, "PostgreSQL"), layout.PgRoot);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void program_data_root_override_wins_over_marker()
    {
        var layout = CheckpointLayoutResolver.Resolve(
            baseDirectory: Path.Combine(Path.GetTempPath(), "Server"),
            programDataRoot: @"D:\Checkpoint");
        Assert.Equal("override", layout.Layout);
        Assert.Equal(@"D:\Checkpoint", layout.DataRoot);
        Assert.Equal(Path.Combine(@"D:\Checkpoint", "backups"), layout.BackupsDir);
    }

    [Fact]
    public void missing_marker_falls_back_to_program_data()
    {
        var empty = Path.Combine(Path.GetTempPath(), "gc-empty-" + Guid.NewGuid().ToString("N"), "Server");
        Directory.CreateDirectory(empty);
        try
        {
            var layout = CheckpointLayoutResolver.Resolve(baseDirectory: empty);
            Assert.Equal("legacy", layout.Layout);
            Assert.Equal(CheckpointLayoutResolver.LegacyProgramDataRoot, layout.DataRoot);
        }
        finally
        {
            Directory.Delete(Directory.GetParent(empty)!.FullName, recursive: true);
        }
    }

    private static string Json(string value) =>
        "\"" + value.Replace("\\", "\\\\") + "\"";
}
