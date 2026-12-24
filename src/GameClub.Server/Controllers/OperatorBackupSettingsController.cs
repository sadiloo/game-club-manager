using System.Text;
using System.Text.Json;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Mvc;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/settings/backup")]
public sealed class OperatorBackupSettingsController(BackupSettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var dto = await settings.GetAsync(ct);
        return Ok(new { secondaryBackupDir = dto.SecondaryBackupDir, warning = dto.Warning, primaryBackupDir = dto.PrimaryBackupDir });
    }

    [HttpPost("check")]
    public async Task<IActionResult> Check(CancellationToken ct)
    {
        settings.EnsureMayWrite();
        var path = await ReadPathAsync(ct);
        var dto = settings.Check(path);
        return Ok(new { secondaryBackupDir = dto.SecondaryBackupDir, warning = dto.Warning, primaryBackupDir = dto.PrimaryBackupDir });
    }

    [HttpPut]
    public async Task<IActionResult> Put(CancellationToken ct)
    {
        settings.EnsureMayWrite();
        var path = await ReadPathAsync(ct);
        var dto = await settings.SaveAsync(path, ct);
        return Ok(new { secondaryBackupDir = dto.SecondaryBackupDir, warning = dto.Warning, primaryBackupDir = dto.PrimaryBackupDir });
    }

    private async Task<string?> ReadPathAsync(CancellationToken ct)
    {
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var raw = await reader.ReadToEndAsync(ct);
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        using var doc = JsonDocument.Parse(raw);
        if (doc.RootElement.TryGetProperty("secondaryBackupDir", out var el))
        {
            return el.ValueKind == JsonValueKind.Null ? string.Empty : el.GetString();
        }

        return string.Empty;
    }
}
