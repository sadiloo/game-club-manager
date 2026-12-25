using System.Text.Json;

namespace GameClub.Server.Hosting;

public sealed record CheckpointLayout(
    string Layout,
    string InstallRoot,
    string ServerDir,
    string PgRoot,
    string DataRoot)
{
    public string ConfigDir => Path.Combine(DataRoot, "config");
    public string ServerJsonPath => Path.Combine(ConfigDir, "server.json");
    public string LogsDir => Path.Combine(DataRoot, "logs");
    public string BackupsDir => Path.Combine(DataRoot, "backups");
    public string PgDataDir => Path.Combine(DataRoot, "pgdata");
    public string MarkerPath => Path.Combine(ConfigDir, "install-layout.json");
}

public static class CheckpointLayoutResolver
{
    public const string LegacyProgramDataRoot = @"C:\ProgramData\Checkpoint";
    public const string LegacyServerDir = @"C:\Program Files\Checkpoint\Server";
    public const string LegacyPgRoot = @"C:\Program Files\Checkpoint\PostgreSQL";
    public const string MarkerFileName = "install-layout.json";

    public static CheckpointLayout Resolve(
        string? baseDirectory = null,
        IConfiguration? config = null,
        string? programDataRoot = null)
    {
        var overrideRoot = FirstNonEmpty(
            programDataRoot,
            config?["Checkpoint:ProgramDataRoot"]);
        if (!string.IsNullOrWhiteSpace(overrideRoot))
        {
            return FromDataRoot("override", overrideRoot!, overrideRoot!, overrideRoot!);
        }

        var baseDir = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory;
        baseDir = Path.GetFullPath(baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        var parent = Directory.GetParent(baseDir)?.FullName;
        if (!string.IsNullOrEmpty(parent))
        {
            var unifiedMarker = Path.Combine(parent, "config", MarkerFileName);
            if (TryReadMarker(unifiedMarker, out var unified) &&
                string.Equals(unified.Layout, "unified", StringComparison.OrdinalIgnoreCase))
            {
                return unified;
            }
        }

        var programData = programDataRoot ?? LegacyProgramDataRoot;
        var legacyMarker = Path.Combine(programData, "config", MarkerFileName);
        if (TryReadMarker(legacyMarker, out var legacyMarked) &&
            string.Equals(legacyMarked.Layout, "legacy", StringComparison.OrdinalIgnoreCase))
        {
            return legacyMarked;
        }

        var legacyJson = Path.Combine(programData, "config", "server.json");
        if (File.Exists(legacyJson))
        {
            return LegacyLayout(programData);
        }

        return LegacyLayout(programData);
    }

    public static CheckpointLayout LegacyLayout(string? programDataRoot = null)
    {
        var data = string.IsNullOrWhiteSpace(programDataRoot) ? LegacyProgramDataRoot : programDataRoot;
        return new CheckpointLayout("legacy", LegacyServerDir, LegacyServerDir, LegacyPgRoot, data);
    }

    private static CheckpointLayout FromDataRoot(string layout, string installRoot, string serverDir, string dataRoot) =>
        new(layout, installRoot, serverDir, Path.Combine(installRoot, "PostgreSQL"), dataRoot);

    private static bool TryReadMarker(string path, out CheckpointLayout layout)
    {
        layout = LegacyLayout();
        if (!File.Exists(path)) return false;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var kind = root.TryGetProperty("layout", out var layoutEl) ? layoutEl.GetString() ?? "" : "";
            var installRoot = Read(root, "installRoot");
            var serverDir = Read(root, "serverDir");
            var pgRoot = Read(root, "pgRoot");
            var dataRoot = Read(root, "dataRoot");
            if (string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(dataRoot)) return false;
            if (string.IsNullOrWhiteSpace(installRoot)) installRoot = dataRoot;
            if (string.IsNullOrWhiteSpace(serverDir))
            {
                serverDir = string.Equals(kind, "unified", StringComparison.OrdinalIgnoreCase)
                    ? Path.Combine(installRoot, "Server")
                    : installRoot;
            }
            if (string.IsNullOrWhiteSpace(pgRoot))
            {
                pgRoot = string.Equals(kind, "unified", StringComparison.OrdinalIgnoreCase)
                    ? Path.Combine(installRoot, "PostgreSQL")
                    : LegacyPgRoot;
            }
            layout = new CheckpointLayout(kind, installRoot, serverDir, pgRoot, dataRoot);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static string Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString() ?? ""
            : "";

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }
        return null;
    }
}
