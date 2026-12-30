using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GameClub.Server.Tests;

public sealed class FirstRunSetupTests
{
    [Fact]
    public async Task anonymous_status_returns_only_needsSetup_and_canSetupHere()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.GetAsync("/api/operator/setup/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "canSetupHere", "needsSetup" }, names);
        Assert.True(doc.RootElement.GetProperty("needsSetup").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("canSetupHere").GetBoolean());
    }

    [Fact]
    public async Task alphanumeric_manager_pin_setup_and_login_succeed()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[]
            {
                User("mgrone", "aBc9", "Manager"),
                User("oper1", "4321", "Operator"),
            },
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var login = await host.Client.PostAsJsonAsync("/api/operator/auth/login", new { username = "mgrone", pin = "aBc9" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task loopback_setup_creates_hashed_manager_and_operator_who_can_login()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", ValidBody());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));

        await using var db = host.OpenDb();
        var users = await db.OperatorUsers.OrderBy(u => u.Username).ToListAsync();
        Assert.Equal(2, users.Count);
        Assert.All(users, u => Assert.NotEqual("5678", u.PinHash));
        Assert.All(users, u => Assert.False(string.IsNullOrWhiteSpace(u.PinHash)));

        var login = await host.Client.PostAsJsonAsync("/api/operator/auth/login", new { username = "mgrone", pin = "5678" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var status = await host.Client.GetFromJsonAsync<JsonElement>("/api/operator/setup/status");
        Assert.False(status.GetProperty("needsSetup").GetBoolean());
    }

    [Fact]
    public async Task manager_only_payload_is_rejected_and_writes_zero_users()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[] { User("mgrone", "5678", "Manager") },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task operator_only_payload_is_rejected_and_writes_zero_users()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[] { User("oper1", "4321", "Operator") },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task weak_pin_1234_is_rejected_and_writes_zero_users()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[]
            {
                User("mgrone", "1234", "Manager"),
                User("oper1", "4321", "Operator"),
            },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task mismatched_pin_confirm_is_rejected_and_writes_zero_users()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[]
            {
                new { username = "mgrone", pin = "5678", pinConfirm = "5679", role = "Manager" },
                User("oper1", "4321", "Operator"),
            },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task case_insensitive_duplicate_usernames_are_rejected_and_writes_zero_users()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[]
            {
                User("Boss", "5678", "Manager"),
                User("boss", "4321", "Operator"),
            },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task invalid_second_account_writes_zero_users()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", new
        {
            users = new[]
            {
                User("mgrone", "5678", "Manager"),
                User("x", "4321", "Operator"),
            },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task setup_after_users_exist_returns_409_and_count_unchanged()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var first = await host.Client.PostAsJsonAsync("/api/operator/setup", ValidBody());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await host.Client.PostAsJsonAsync("/api/operator/setup", ValidBody("mgrtwo", "oper2"));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(2, await host.UserCountAsync());
    }

    [Fact]
    public async Task concurrent_setup_posts_create_exactly_one_winner()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Loopback);
        var tasks = Enumerable.Range(0, 4).Select(i =>
            host.Client.PostAsJsonAsync("/api/operator/setup", ValidBody("mgr" + i + "a", "op" + i + "a"))).ToArray();
        var responses = await Task.WhenAll(tasks);
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(2, await host.UserCountAsync());
    }

    [Fact]
    public async Task null_remote_ip_setup_returns_403()
    {
        await using var host = await ZeroUserHost.StartAsync(remoteIp: null, leaveNull: true);
        var status = await host.Client.GetFromJsonAsync<JsonElement>("/api/operator/setup/status");
        Assert.True(status.GetProperty("needsSetup").GetBoolean());
        Assert.False(status.GetProperty("canSetupHere").GetBoolean());
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", ValidBody());
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task ipv4_mapped_loopback_setup_returns_200()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Parse("::ffff:127.0.0.1"));
        var response = await host.Client.PostAsJsonAsync("/api/operator/setup", ValidBody());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, await host.UserCountAsync());
    }

    [Fact]
    public async Task non_loopback_with_spoofed_host_localhost_returns_403()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Parse("203.0.113.10"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/operator/setup")
        {
            Content = JsonContent.Create(ValidBody()),
        };
        request.Headers.Host = "localhost";
        var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    [Fact]
    public async Task non_loopback_with_spoofed_forwarded_for_returns_403()
    {
        await using var host = await ZeroUserHost.StartAsync(IPAddress.Parse("203.0.113.11"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/operator/setup")
        {
            Content = JsonContent.Create(ValidBody()),
        };
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "127.0.0.1");
        var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await host.UserCountAsync());
    }

    private static object ValidBody(string manager = "mgrone", string oper = "oper1") => new
    {
        users = new[]
        {
            User(manager, "5678", "Manager"),
            User(oper, "4321", "Operator"),
        },
    };

    private static object User(string username, string pin, string role) =>
        new { username, pin, pinConfirm = pin, role };

    private sealed class ZeroUserHost : IAsyncDisposable
    {
        private readonly GameClubWebApplicationFactory _factory;
        public HttpClient Client { get; }

        private ZeroUserHost(GameClubWebApplicationFactory factory, HttpClient client)
        {
            _factory = factory;
            Client = client;
        }

        public static async Task<ZeroUserHost> StartAsync(IPAddress? remoteIp, bool leaveNull = false)
        {
            var factory = new GameClubWebApplicationFactory();
            if (!leaveNull)
            {
                factory.SimulatedRemoteIpAddress = remoteIp ?? IPAddress.Loopback;
            }
            else
            {
                factory.SimulatedRemoteIpAddress = null;
            }

            var client = factory.CreateClient();
            await using (var conn = new NpgsqlConnection(factory.ConnectionString))
            {
                await conn.OpenAsync();
                await using var cmd = new NpgsqlCommand("TRUNCATE operator_users RESTART IDENTITY CASCADE", conn);
                await cmd.ExecuteNonQueryAsync();
            }

            return new ZeroUserHost(factory, client);
        }

        public AppDbContext OpenDb()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_factory.ConnectionString).Options;
            return new AppDbContext(options);
        }

        public async Task<int> UserCountAsync()
        {
            await using var db = OpenDb();
            return await db.OperatorUsers.CountAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _factory.DisposeAsync();
        }
    }
}
