using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Services;

public interface IBackupFilesystemProbe
{
    bool DirectoryExists(string path);
    bool CanWrite(string path);
}

public sealed class RealBackupFilesystemProbe : IBackupFilesystemProbe
{
    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool CanWrite(string path)
    {
        try
        {
            var probe = Path.Combine(path, ".checkpoint-write-probe-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public sealed record BackupSettingsDto(string SecondaryBackupDir, string? Warning, string PrimaryBackupDir);

public sealed class BackupSettingsService(
    AppDbContext db,
    OperatorContext context,
    IConfiguration config,
    IBackupFilesystemProbe fs)
{
    public const string PrimaryBackupDir = @"C:\ProgramData\Checkpoint\backups";
    public const string ProgramDataDir = @"C:\ProgramData";
    public const string EmptyFlagText = "پوشهٔ دوم پشتیبان انتخاب نشده است.";

    public async Task<BackupSettingsDto> GetAsync(CancellationToken ct)
    {
        RequireManager();
        var path = await ReadPathAsync(ct);
        return new BackupSettingsDto(path, ComputeWarning(path), ResolvePrimaryBackupDir());
    }

    public BackupSettingsDto Check(string? raw)
    {
        RequireManager();
        var normalized = ValidateOrThrow(raw, requireExists: true);
        return new BackupSettingsDto(normalized, ComputeWarning(normalized), ResolvePrimaryBackupDir());
    }

    public async Task<BackupSettingsDto> SaveAsync(string? raw, CancellationToken ct)
    {
        RequireManager();
        var normalized = ValidateOrThrow(raw, requireExists: true);
        var row = await db.BranchBackupSettings.FirstOrDefaultAsync(ct);
        if (row is null)
        {
            row = new BranchBackupSettingsEntity { Id = 1 };
            db.BranchBackupSettings.Add(row);
        }

        row.SecondaryBackupDir = normalized;
        await db.SaveChangesAsync(ct);
        WriteSidecar(normalized);
        SyncFlag(normalized);
        return new BackupSettingsDto(normalized, ComputeWarning(normalized), ResolvePrimaryBackupDir());
    }

    public void EnsureMayWrite() => RequireManager();

    public static async Task ImportSidecarIfUnsetAsync(AppDbContext db, IConfiguration config, CancellationToken ct = default)
    {
        var existing = await db.BranchBackupSettings.FirstOrDefaultAsync(ct);
        if (existing is not null) return;

        var sidecar = config["Checkpoint:BackupSettingsPath"];
        if (string.IsNullOrWhiteSpace(sidecar))
        {
            var root = config["Checkpoint:ProgramDataRoot"];
            if (string.IsNullOrWhiteSpace(root))
            {
                root = GameClub.Server.Hosting.CheckpointLayoutResolver.Resolve(config: config).DataRoot;
            }
            sidecar = Path.Combine(root, "config", "backup-settings.json");
        }

        if (!File.Exists(sidecar)) return;
        try
        {
            using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(sidecar, ct));
            var path = "";
            if (doc.RootElement.TryGetProperty("secondaryBackupDir", out var el) && el.ValueKind == JsonValueKind.String)
            {
                path = el.GetString() ?? "";
            }

            db.BranchBackupSettings.Add(new BranchBackupSettingsEntity { Id = 1, SecondaryBackupDir = path });
            await db.SaveChangesAsync(ct);
        }
        catch (JsonException)
        {
            // Leave the table empty when the sidecar cannot be read; Settings stays usable.
        }
    }

    private async Task<string> ReadPathAsync(CancellationToken ct)
    {
        var row = await db.BranchBackupSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (row is not null) return row.SecondaryBackupDir ?? string.Empty;
        await ImportSidecarIfUnsetAsync(db, config, ct);
        row = await db.BranchBackupSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        return row?.SecondaryBackupDir ?? string.Empty;
    }

    private string ValidateOrThrow(string? raw, bool requireExists)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.Length == 0) return string.Empty;

        var normalized = NormalizeWindowsPath(trimmed);
        if (!IsAbsoluteWindowsOrUnc(normalized))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "backup_path_format",
                "مسیر کامل پوشه را روی رایانهٔ سرور بنویسید، مثل ⁨D:\\CheckpointBackup⁩.");
        }

        if (IsPrimaryOrUnder(normalized, ResolvePrimaryBackupDir()))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "backup_path_primary",
                "این پوشه همان پوشهٔ پشتیبان اصلی است. پوشهٔ دیگری انتخاب کنید.");
        }

        if (requireExists && !fs.DirectoryExists(normalized))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "backup_path_not_found",
                "این پوشه روی رایانهٔ سرور پیدا نشد. اول آن را در ویندوز سرور بسازید.");
        }

        if (requireExists && !fs.CanWrite(normalized))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "backup_path_not_writable",
                "سرور نمی‌تواند در این پوشه بنویسد. پوشهٔ دیگری انتخاب کنید.");
        }

        return normalized;
    }

    private string? ComputeWarning(string path)
    {
        if (!string.IsNullOrEmpty(path) && File.Exists(MissingFlagPath()))
        {
            return "runtime_unavailable";
        }

        if (!string.IsNullOrEmpty(path) && IsSameDriveAsPrimary(path, ResolvePrimaryBackupDir()))
        {
            return "same_drive";
        }

        if (string.IsNullOrEmpty(path))
        {
            return "empty";
        }

        return null;
    }

    private void WriteSidecar(string path)
    {
        var sidecar = SidecarPath();
        var dir = Path.GetDirectoryName(sidecar);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(new { secondaryBackupDir = path });
        File.WriteAllText(sidecar, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private void SyncFlag(string path)
    {
        var flag = MissingFlagPath();
        var logs = Path.GetDirectoryName(flag);
        if (!string.IsNullOrEmpty(logs)) Directory.CreateDirectory(logs);
        if (string.IsNullOrEmpty(path))
        {
            File.WriteAllText(flag, EmptyFlagText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        else if (File.Exists(flag))
        {
            File.Delete(flag);
        }
    }

    private string SidecarPath()
    {
        var configured = config["Checkpoint:BackupSettingsPath"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        return Path.Combine(ProgramDataRoot(), "config", "backup-settings.json");
    }

    private string MissingFlagPath()
    {
        var logs = config["Checkpoint:LogsDir"];
        if (string.IsNullOrWhiteSpace(logs)) logs = Path.Combine(ProgramDataRoot(), "logs");
        return Path.Combine(logs, "backup-secondary-missing.flag");
    }

    private string ProgramDataRoot()
    {
        var configured = config["Checkpoint:ProgramDataRoot"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        return GameClub.Server.Hosting.CheckpointLayoutResolver.Resolve(config: config).DataRoot;
    }

    private string ResolvePrimaryBackupDir()
    {
        var root = ProgramDataRoot().TrimEnd('\\', '/');
        return root + "\\backups";
    }

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "backup_forbidden",
                "فقط مدیر یا مالک می‌تواند این کار را انجام دهد.");
        }
    }

    internal static string NormalizeWindowsPath(string path)
    {
        var s = path.Trim().Replace('/', '\\');
        if (s.Length > 3 && s.EndsWith('\\') && !(s.Length == 3 && s[1] == ':'))
        {
            s = s.TrimEnd('\\');
        }

        return s;
    }

    internal static bool IsAbsoluteWindowsOrUnc(string path)
    {
        if (path.Length >= 3 && IsDriveLetter(path[0]) && path[1] == ':' && path[2] == '\\')
        {
            return path.IndexOfAny(['*', '?', '"', '<', '>', '|']) < 0;
        }

        if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            var rest = path[2..];
            var slash = rest.IndexOf('\\');
            return slash > 0 && slash < rest.Length - 1 && path.IndexOfAny(['*', '?', '"', '<', '>', '|']) < 0;
        }

        return false;
    }

    internal static bool IsPrimaryOrUnder(string path) => IsPrimaryOrUnder(path, PrimaryBackupDir);

    internal static bool IsPrimaryOrUnder(string path, string primary)
    {
        if (path.Equals(primary, StringComparison.OrdinalIgnoreCase)) return true;
        var prefix = primary.TrimEnd('\\') + "\\";
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsSameDriveAsProgramData(string path) => IsSameDriveAsPrimary(path, PrimaryBackupDir);

    internal static bool IsSameDriveAsPrimary(string path, string primaryBackupDir)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) return false;
        if (path.Length < 2 || path[1] != ':' || !IsDriveLetter(path[0])) return false;
        if (primaryBackupDir.Length < 2 || primaryBackupDir[1] != ':' || !IsDriveLetter(primaryBackupDir[0])) return false;
        return char.ToUpperInvariant(path[0]) == char.ToUpperInvariant(primaryBackupDir[0]);
    }

    private static bool IsDriveLetter(char c) =>
        (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
}
