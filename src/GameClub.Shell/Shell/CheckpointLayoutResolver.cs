using System;
using System.IO;
using System.Text.Json;

namespace GameClub.Shell.Shell;

internal sealed class CheckpointLayout
{
    public CheckpointLayout(string layout, string dataRoot)
    {
        Layout = layout;
        DataRoot = dataRoot;
    }

    public string Layout { get; }
    public string DataRoot { get; }
    public string ServerJsonPath => Path.Combine(DataRoot, "config", "server.json");
    public string LogsDir => Path.Combine(DataRoot, "logs");
}

internal static class CheckpointLayoutResolver
{
    public const string LegacyProgramDataRoot = @"C:\ProgramData\Checkpoint";
    public const string MarkerFileName = "install-layout.json";

    public static CheckpointLayout Resolve(string? baseDirectory = null, string? programDataRoot = null)
    {
        if (!string.IsNullOrWhiteSpace(programDataRoot))
        {
            return new CheckpointLayout("override", programDataRoot!);
        }

        string baseDir = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory!;
        baseDir = Path.GetFullPath(baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var parent = Directory.GetParent(baseDir);
        if (parent != null)
        {
            var unifiedMarker = Path.Combine(parent.FullName, "config", MarkerFileName);
            if (TryRead(unifiedMarker, "unified", out var unified))
            {
                return unified;
            }
        }

        var data = LegacyProgramDataRoot;
        var legacyMarker = Path.Combine(data, "config", MarkerFileName);
        if (TryRead(legacyMarker, "legacy", out var legacy))
        {
            return legacy;
        }

        return new CheckpointLayout("legacy", data);
    }

    private static bool TryRead(string path, string expectedLayout, out CheckpointLayout layout)
    {
        layout = new CheckpointLayout("legacy", LegacyProgramDataRoot);
        if (!File.Exists(path)) return false;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var kind = root.TryGetProperty("layout", out var layoutEl) ? layoutEl.GetString() : null;
            var dataRoot = root.TryGetProperty("dataRoot", out var dataEl) ? dataEl.GetString() : null;
            if (!string.Equals(kind, expectedLayout, StringComparison.OrdinalIgnoreCase)) return false;
            if (string.IsNullOrWhiteSpace(dataRoot)) return false;
            layout = new CheckpointLayout(kind!, dataRoot!);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
