using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_ShowErrorCodeSettingsTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public void show_error_code_entity_defaults_off()
    {
        var row = new BranchCafeSettingsEntity();
        Assert.False(row.ShowErrorCode);
    }

    [Fact]
    public async Task shift_state_includes_show_error_code_false()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = await factory.CreateOperatorClientAsync("manager", "1234");
        var state = await client.GetFromJsonAsync<JsonElement>("/api/operator/shift/state");
        Assert.True(state.TryGetProperty("showErrorCode", out var flag), "state must include showErrorCode");
        Assert.False(flag.GetBoolean());
    }

    [Fact]
    public async Task manager_put_show_error_code_persists()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var put = await manager.PutAsJsonAsync(
            "/api/operator/shift/settings",
            new { showErrorCode = true });
        put.EnsureSuccessStatusCode();
        var body = await put.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("showErrorCode").GetBoolean());

        await using var scope = factory.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .BranchCafeSettings.AsNoTracking()
            .Select(s => s.ShowErrorCode)
            .SingleAsync();
        Assert.True(stored);

        var state = await manager.GetFromJsonAsync<JsonElement>("/api/operator/shift/state");
        Assert.True(state.GetProperty("showErrorCode").GetBoolean());
    }

    [Fact]
    public async Task operator_cannot_put_show_error_code()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var response = await op.PutAsJsonAsync(
            "/api/operator/shift/settings",
            new { showErrorCode = true });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task bt_c4_api_error_json_unchanged_when_show_error_code_on()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");

        async Task<string> CaptureForbiddenBodyAsync()
        {
            var op = await factory.CreateOperatorClientAsync();
            var response = await op.PutAsJsonAsync(
                "/api/operator/shift/settings",
                new { shiftsEnabled = true });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }

        var offBody = await CaptureForbiddenBodyAsync();

        var enable = await manager.PutAsJsonAsync(
            "/api/operator/shift/settings",
            new { showErrorCode = true });
        enable.EnsureSuccessStatusCode();

        var onBody = await CaptureForbiddenBodyAsync();
        Assert.Equal(offBody, onBody);

        using var doc = JsonDocument.Parse(onBody);
        var root = doc.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        var names = root.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "code", "error", "message" }, names);
        Assert.DoesNotContain("showErrorCodeLeak", names);
        Assert.Equal("forbidden", root.GetProperty("code").GetString());
        Assert.Equal("forbidden", root.GetProperty("error").GetString());
    }
}
