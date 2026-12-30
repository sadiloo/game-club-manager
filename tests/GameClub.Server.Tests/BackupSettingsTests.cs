using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameClub.Server.Tests;

public sealed class BackupSettingsTests
{
    [Fact]
    public async Task manager_can_get_and_put_secondary_backup_dir()
    {
        await using var host = await BackupHost.StartAsync();
        var manager = await host.LoginAsync("manager", "1234");
        var put = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"D:\CheckpointBackup"));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var get = await manager.GetFromJsonAsync<JsonElement>("/api/operator/settings/backup");
        Assert.Equal(@"D:\CheckpointBackup", get.GetProperty("secondaryBackupDir").GetString());
        Assert.False(string.IsNullOrWhiteSpace(get.GetProperty("primaryBackupDir").GetString()));
        Assert.True(File.Exists(host.SidecarPath));
        var sidecar = await File.ReadAllTextAsync(host.SidecarPath);
        Assert.Contains(@"D:\\CheckpointBackup", sidecar);
    }

    [Fact]
    public async Task operator_put_returns_403_and_leaves_db_and_sidecar_unchanged()
    {
        await using var host = await BackupHost.StartAsync();
        var manager = await host.LoginAsync("manager", "1234");
        var seed = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"D:\CheckpointBackup"));
        Assert.Equal(HttpStatusCode.OK, seed.StatusCode);
        var beforeSidecar = await File.ReadAllTextAsync(host.SidecarPath);

        var oper = await host.LoginAsync("operator", "1111");
        var put = await oper.PutAsync("/api/operator/settings/backup", JsonBody(@"E:\OtherBackup"));
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        var get = await oper.GetAsync("/api/operator/settings/backup");
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);

        await using var db = host.OpenDb();
        var row = await db.BranchBackupSettings.SingleAsync();
        Assert.Equal(@"D:\CheckpointBackup", row.SecondaryBackupDir);
        Assert.Equal(beforeSidecar, await File.ReadAllTextAsync(host.SidecarPath));
    }

    [Fact]
    public async Task empty_save_is_allowed_and_relative_path_is_400()
    {
        await using var host = await BackupHost.StartAsync();
        var manager = await host.LoginAsync("manager", "1234");
        var empty = await manager.PutAsync("/api/operator/settings/backup", JsonBody(""));
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        var relative = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"backups\secondary"));
        Assert.Equal(HttpStatusCode.BadRequest, relative.StatusCode);
    }

    [Fact]
    public async Task same_drive_path_saves_with_warning()
    {
        await using var host = await BackupHost.StartAsync();
        var manager = await host.LoginAsync("manager", "1234");
        var put = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"C:\OtherBackup"));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        using var doc = JsonDocument.Parse(await put.Content.ReadAsStringAsync());
        Assert.Equal("same_drive", doc.RootElement.GetProperty("warning").GetString());
    }

    [Fact]
    public async Task get_returns_primary_backup_dir_from_program_data_root()
    {
        await using var host = await BackupHost.StartAsync(programDataRoot: @"D:\Checkpoint");
        var manager = await host.LoginAsync("manager", "1234");
        var get = await manager.GetFromJsonAsync<JsonElement>("/api/operator/settings/backup");
        Assert.Equal(@"D:\Checkpoint\backups", get.GetProperty("primaryBackupDir").GetString());
    }

    [Fact]
    public async Task same_drive_compares_against_resolved_primary_drive_not_letter_c()
    {
        await using var host = await BackupHost.StartAsync(programDataRoot: @"D:\Checkpoint");
        var manager = await host.LoginAsync("manager", "1234");
        var otherDrive = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"C:\OtherBackup"));
        Assert.Equal(HttpStatusCode.OK, otherDrive.StatusCode);
        using (var doc = JsonDocument.Parse(await otherDrive.Content.ReadAsStringAsync()))
        {
            Assert.NotEqual("same_drive", doc.RootElement.GetProperty("warning").GetString());
        }

        var sameDrive = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"D:\OtherBackup"));
        Assert.Equal(HttpStatusCode.OK, sameDrive.StatusCode);
        using (var doc = JsonDocument.Parse(await sameDrive.Content.ReadAsStringAsync()))
        {
            Assert.Equal("same_drive", doc.RootElement.GetProperty("warning").GetString());
        }
    }

    [Fact]
    public async Task get_returns_runtime_unavailable_when_flag_exists()
    {
        await using var host = await BackupHost.StartAsync();
        var manager = await host.LoginAsync("manager", "1234");
        var put = await manager.PutAsync("/api/operator/settings/backup", JsonBody(@"D:\CheckpointBackup"));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Directory.CreateDirectory(host.LogsDir);
        await File.WriteAllTextAsync(Path.Combine(host.LogsDir, "backup-secondary-missing.flag"), "flag");
        var get = await manager.GetFromJsonAsync<JsonElement>("/api/operator/settings/backup");
        Assert.Equal("runtime_unavailable", get.GetProperty("warning").GetString());
    }

    [Fact]
    public async Task startup_imports_sidecar_path_when_database_row_is_missing()
    {
        await using var host = await BackupHost.StartAsync(@"E:\LegacyBackup");
        var manager = await host.LoginAsync("manager", "1234");
        var get = await manager.GetFromJsonAsync<JsonElement>("/api/operator/settings/backup");
        Assert.Equal(@"E:\LegacyBackup", get.GetProperty("secondaryBackupDir").GetString());
        await using var db = host.OpenDb();
        var row = await db.BranchBackupSettings.SingleAsync();
        Assert.Equal(@"E:\LegacyBackup", row.SecondaryBackupDir);
    }

    [Fact]
    public async Task check_does_not_persist_path()
    {
        await using var host = await BackupHost.StartAsync();
        var manager = await host.LoginAsync("manager", "1234");
        var check = await manager.PostAsync("/api/operator/settings/backup/check", JsonBody(@"D:\CheckpointBackup"));
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        var get = await manager.GetFromJsonAsync<JsonElement>("/api/operator/settings/backup");
        Assert.Equal("", get.GetProperty("secondaryBackupDir").GetString());
    }

    private static StringContent JsonBody(string path) =>
        new(JsonSerializer.Serialize(new { secondaryBackupDir = path }), Encoding.UTF8, "application/json");

    private sealed class AllowAllProbe : IBackupFilesystemProbe
    {
        public bool DirectoryExists(string path) => true;
        public bool CanWrite(string path) => true;
    }

    private sealed class BackupHost : IAsyncDisposable
    {
        private readonly GameClubWebApplicationFactory _factory;
        private readonly WebApplicationFactory<Program> _app;
        public string SidecarPath { get; }
        public string LogsDir { get; }

        private BackupHost(GameClubWebApplicationFactory factory, WebApplicationFactory<Program> app, string sidecar, string logs)
        {
            _factory = factory;
            _app = app;
            SidecarPath = sidecar;
            LogsDir = logs;
        }

        public static async Task<BackupHost> StartAsync(string? seedSidecarPath = null, string? programDataRoot = null)
        {
            var root = Path.Combine(Path.GetTempPath(), "gc-backup-" + Guid.NewGuid().ToString("N"));
            var sidecar = Path.Combine(root, "backup-settings.json");
            var logs = Path.Combine(root, "logs");
            Directory.CreateDirectory(root);
            if (seedSidecarPath is not null)
            {
                await File.WriteAllTextAsync(sidecar, JsonSerializer.Serialize(new { secondaryBackupDir = seedSidecarPath }));
            }
            var factory = new GameClubWebApplicationFactory();
            var app = factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Checkpoint:BackupSettingsPath", sidecar);
                builder.UseSetting("Checkpoint:LogsDir", logs);
                if (!string.IsNullOrWhiteSpace(programDataRoot))
                {
                    builder.UseSetting("Checkpoint:ProgramDataRoot", programDataRoot);
                }
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IBackupFilesystemProbe>();
                    services.AddSingleton<IBackupFilesystemProbe, AllowAllProbe>();
                });
            });
            _ = app.CreateClient();
            await Task.CompletedTask;
            return new BackupHost(factory, app, sidecar, logs);
        }

        public async Task<HttpClient> LoginAsync(string username, string pin)
        {
            var client = _app.CreateClient();
            var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin });
            login.EnsureSuccessStatusCode();
            return client;
        }

        public AppDbContext OpenDb()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_factory.ConnectionString).Options;
            return new AppDbContext(options);
        }

        public async ValueTask DisposeAsync()
        {
            await _app.DisposeAsync();
            await _factory.DisposeAsync();
        }
    }
}
