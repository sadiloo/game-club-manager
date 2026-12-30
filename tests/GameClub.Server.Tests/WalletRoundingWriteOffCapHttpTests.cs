using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// R1-B5 / Tier-2 HTTP killers for M-12..M-14 (live Postgres).
/// </summary>
[Collection("server")]
public sealed class WalletRoundingWriteOffCapHttpTests(GameClubWebApplicationFactory factory)
{
    private const string WriteOffCapPath = "/api/operator/members/settings/pc-writeoff-cap";
    private const string AuditAction = "settings.pc_writeoff_cap";

    private async Task PutWriteOffCapAsync(HttpClient mgr, bool enabled, long? capToman = null)
    {
        object body = enabled
            ? new { enabled = true, capToman = capToman ?? 0L }
            : new { enabled = false };
        var put = await mgr.PutAsJsonAsync(WriteOffCapPath, body);
        put.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// 50 min @ 120k/h = 100k gross, wallet 50k, Silver 10%, grace off after login.
    /// </summary>
    private async Task<(Guid SessionId, Guid CustomerId, HttpClient Op)> CreateBa2OvershootSessionAsync(
        string stationId,
        string mobile,
        string loginName,
        bool writeOffEnabled,
        long writeOffCapToman)
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(factory.CreateClientWithKey(), stationId, PilotSeed.PcNormalGroupId);
        Guid customerId;
        await using (var setup = factory.Services.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE rate_lines SET "HourlyToman" = 120000 WHERE "GroupId" = {PilotSeed.PcNormalGroupId}""");
            var settings = await db.BranchMemberSettings.SingleAsync();
            settings.ApplyDiscountsToPc = true;
            settings.GraceMinuteEnabled = true;
            settings.PcOvershootWriteOffEnabled = writeOffEnabled;
            settings.PcOvershootWriteOffCapToman = writeOffCapToman;
            settings.LevelLadderJson = MemberSettingsMapper.SerializeLadder(LevelLadder.Default);
            await db.SaveChangesAsync();

            var customer = new CustomerEntity
            {
                Id = Guid.NewGuid(),
                Name = "BA2",
                Mobile = mobile,
                CreatedAtUtc = DateTime.UtcNow,
            };
            db.Customers.Add(customer);
            db.CustomerMembers.Add(new CustomerMemberEntity
            {
                CustomerId = customer.Id,
                RealToman = 50_000,
                BasisRealToman = 50_000,
                LifetimePlayMinutes = 6_000,
            });
            await db.SaveChangesAsync();
            customerId = customer.Id;
            await setup.ServiceProvider.GetRequiredService<KioskCustomerAuthService>()
                .SetCredentialAsync(customer.Id, loginName, "pass", default);
        }

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var opPair = await factory.CreateOperatorClientAsync();
        var codeBody = await opPair.PostAsync($"/api/operator/stations/{stationId}/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pair = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var pairDoc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        var deviceId = pairDoc.RootElement.GetProperty("deviceId").GetGuid();
        var deviceKey = pairDoc.RootElement.GetProperty("deviceKey").GetString()!;
        var kiosk = factory.CreateClient();
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        (await kiosk.PostAsJsonAsync(
            "/api/kiosk/auth/login",
            new { loginName, password = "pass", stationId }))
            .EnsureSuccessStatusCode();

        await using (var graceScope = factory.Services.CreateAsyncScope())
        {
            var dbGrace = graceScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await dbGrace.BranchMemberSettings.SingleAsync();
            settings.GraceMinuteEnabled = false;
            settings.PcOvershootWriteOffEnabled = writeOffEnabled;
            settings.PcOvershootWriteOffCapToman = writeOffCapToman;
            await dbGrace.SaveChangesAsync();
        }

        Guid sessionId;
        await using (var lookup = factory.Services.CreateAsyncScope())
        {
            sessionId = await lookup.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.Select(s => s.Id).SingleAsync();
            var coordinator = lookup.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
            for (var minute = 1; minute <= 50; minute++)
            {
                factory.Clock.SetTehran(2026, 6, 3, 14, minute);
                await coordinator.OnHeartbeatAsync(deviceId, sessionId, minute * 60_000L, default);
            }
        }

        var op = await factory.CreateOperatorClientAsync();
        await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null);
        return (sessionId, customerId, op);
    }

    private static void AssertBillParity(
        JsonElement bill,
        long writeOff,
        long discount,
        long unrounded,
        long collectible)
    {
        Assert.Equal(writeOff, bill.GetProperty("writeOffToman").GetInt64());
        Assert.Equal(discount, bill.GetProperty("levelDiscountToman").GetInt64());
        Assert.Equal(unrounded, bill.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(collectible, bill.GetProperty("collectibleToman").GetInt64());
    }

    /// <summary>M-12: BA-2 Option A + cap variants surface billed excess on bill/preview/confirm/invoice/report.</summary>
    [Fact]
    public async Task m12_ba2_overshoot_excess_parity_across_cap_variants()
    {
        // Cap 5_000 → writeOff 5k, discount 9.5k, collectible 85.5k = 50k wallet + 35.5k counter.
        {
            var (sessionId, customerId, op) = await CreateBa2OvershootSessionAsync(
                "PC-M12A", "09125121201", "m12a", writeOffEnabled: true, writeOffCapToman: 5_000);
            var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
            AssertBillParity(bill, writeOff: 5_000, discount: 9_500, unrounded: 85_500, collectible: 85_500);

            var payments = new object[]
            {
                new { method = "Wallet", amountToman = 50_000L },
                new { method = "Cash", amountToman = 35_500L },
            };
            var preview = await op.PostAsJsonAsync(
                $"/api/operator/sessions/{sessionId}/bill/preview",
                new { payments });
            preview.EnsureSuccessStatusCode();
            AssertBillParity(
                await preview.Content.ReadFromJsonAsync<JsonElement>(),
                writeOff: 5_000,
                discount: 9_500,
                unrounded: 85_500,
                collectible: 85_500);

            var confirm = await op.PostAsJsonAsync(
                $"/api/operator/sessions/{sessionId}/bill/confirm",
                new { payments });
            confirm.EnsureSuccessStatusCode();
            var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(85_500, confirmBody.GetProperty("collectibleToman").GetInt64());
            var number = confirmBody.GetProperty("number").GetInt64();

            var inv = await op.GetFromJsonAsync<JsonElement>($"/api/operator/invoices/{number}");
            Assert.Equal(85_500, inv.GetProperty("collectibleToman").GetInt64());
            Assert.Equal(85_500, inv.GetProperty("unroundedPayableToman").GetInt64());
            Assert.Equal(5_000, inv.GetProperty("writeOffToman").GetInt64());
            Assert.Equal(9_500, inv.GetProperty("levelDiscountToman").GetInt64());

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
            Assert.Equal(0, member.RealToman + member.GiftToman);

            (await op.PostAsJsonAsync("/api/operator/shift/close", new
            {
                workingDay = new { year = 2026, month = 6, day = 3 },
                actualCashToman = 35_500L,
                actualCardReaderToman = 0L,
            })).EnsureSuccessStatusCode();
            var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
            var daily = await mgr.GetFromJsonAsync<JsonElement>(
                "/api/operator/reports/income/daily?year=2026&month=6&day=3");
            Assert.Equal(5_000, daily.GetProperty("writeOffTotalToman").GetInt64());
            Assert.Equal(5_000, daily.GetProperty("writeOffs")[0].GetProperty("writeOffToman").GetInt64());
            Assert.Equal(number, daily.GetProperty("writeOffs")[0].GetProperty("invoiceNumber").GetInt64());
        }

        // Default Cap=0 → writeOff 0, discount 10k, collectible 90k (excess 40k billed at counter).
        {
            var (sessionId, customerId, op) = await CreateBa2OvershootSessionAsync(
                "PC-M12B", "09125121202", "m12b", writeOffEnabled: true, writeOffCapToman: 0);
            var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
            AssertBillParity(bill, writeOff: 0, discount: 10_000, unrounded: 90_000, collectible: 90_000);

            var payments = new object[]
            {
                new { method = "Wallet", amountToman = 50_000L },
                new { method = "Cash", amountToman = 40_000L },
            };
            var preview = await op.PostAsJsonAsync(
                $"/api/operator/sessions/{sessionId}/bill/preview",
                new { payments });
            preview.EnsureSuccessStatusCode();
            AssertBillParity(
                await preview.Content.ReadFromJsonAsync<JsonElement>(),
                writeOff: 0,
                discount: 10_000,
                unrounded: 90_000,
                collectible: 90_000);

            var confirm = await op.PostAsJsonAsync(
                $"/api/operator/sessions/{sessionId}/bill/confirm",
                new { payments });
            confirm.EnsureSuccessStatusCode();
            var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(90_000, confirmBody.GetProperty("collectibleToman").GetInt64());
            var number = confirmBody.GetProperty("number").GetInt64();
            var inv = await op.GetFromJsonAsync<JsonElement>($"/api/operator/invoices/{number}");
            Assert.Equal(90_000, inv.GetProperty("unroundedPayableToman").GetInt64());
            Assert.Equal(0, inv.GetProperty("writeOffToman").GetInt64());

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
            Assert.Equal(0, member.RealToman + member.GiftToman);
        }

        // enabled=false → same money as Cap=0 (no write-off; excess billed).
        {
            var (sessionId, _, op) = await CreateBa2OvershootSessionAsync(
                "PC-M12C", "09125121203", "m12c", writeOffEnabled: false, writeOffCapToman: 5_000);
            var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
            AssertBillParity(bill, writeOff: 0, discount: 10_000, unrounded: 90_000, collectible: 90_000);
        }
    }

    /// <summary>M-13: Manager/Owner-only pc-writeoff-cap; preserve cap when disabled; audit; invalid cap 400.</summary>
    [Fact]
    public async Task m13_pc_writeoff_cap_roles_preserve_audit_and_validation()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");

        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(WriteOffCapPath)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await op.PutAsJsonAsync(WriteOffCapPath, new { enabled = true, capToman = 5_000L })).StatusCode);

        var getDefault = await mgr.GetAsync(WriteOffCapPath);
        getDefault.EnsureSuccessStatusCode();
        var defaults = await getDefault.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(defaults.GetProperty("enabled").GetBoolean());
        Assert.Equal(0, defaults.GetProperty("capToman").GetInt64());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.AuditLog.Where(a => a.Action == AuditAction).ExecuteDeleteAsync();
        }

        (await mgr.PutAsJsonAsync(WriteOffCapPath, new { enabled = true, capToman = 5_000L }))
            .EnsureSuccessStatusCode();
        (await mgr.PutAsJsonAsync(WriteOffCapPath, new { enabled = false }))
            .EnsureSuccessStatusCode();

        var afterDisable = await mgr.GetFromJsonAsync<JsonElement>(WriteOffCapPath);
        Assert.False(afterDisable.GetProperty("enabled").GetBoolean());
        Assert.Equal(5_000, afterDisable.GetProperty("capToman").GetInt64());

        var ownerGet = await owner.GetAsync(WriteOffCapPath);
        ownerGet.EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(WriteOffCapPath, new { enabled = true, capToman = 7_000L }))
            .EnsureSuccessStatusCode();

        var bad = await mgr.PutAsJsonAsync(WriteOffCapPath, new { enabled = true, capToman = -1L });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audits = await db.AuditLog.Where(a => a.Action == AuditAction).OrderBy(a => a.Id).ToListAsync();
            Assert.True(audits.Count >= 2);
            using var details = JsonDocument.Parse(audits[0].DetailsJson);
            Assert.True(details.RootElement.TryGetProperty("before", out _));
            Assert.True(details.RootElement.TryGetProperty("after", out _));
        }
    }

    /// <summary>M-14: cap change between preview and confirm → 409 stale_preview, 0 invoices.</summary>
    [Fact]
    public async Task m14_writeoff_cap_change_stale_preview_409_zero_db()
    {
        var (sessionId, _, op) = await CreateBa2OvershootSessionAsync(
            "PC-M14", "09125121414", "m14", writeOffEnabled: true, writeOffCapToman: 5_000);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");

        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 50_000L },
            new { method = "Cash", amountToman = 35_500L },
        };
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(85_500, body.GetProperty("collectibleToman").GetInt64());
        var t1 = body.GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(t1));

        await PutWriteOffCapAsync(mgr, enabled: true, capToman: 0);
        var afterPut = await mgr.GetFromJsonAsync<JsonElement>(WriteOffCapPath);
        Assert.Equal(0, afterPut.GetProperty("capToman").GetInt64());

        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments, previewToken = t1 });
        Assert.Equal(HttpStatusCode.Conflict, confirm.StatusCode);
        var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("stale_preview", err.GetProperty("code").GetString());
        Assert.Equal(90_000, err.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(90_000, err.GetProperty("unroundedPayableToman").GetInt64());
        Assert.True(err.TryGetProperty("previewToken", out var t2));
        Assert.NotEqual(t1, t2.GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync());
    }
}
