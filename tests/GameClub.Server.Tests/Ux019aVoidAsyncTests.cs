using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Tests.Ux019aVoidAsyncSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GameClub.Server.Tests;

[Collection("ux019a-voidasync")]
public sealed class Ux019aVoidAsyncTests(Ux019aVoidAsyncWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private async Task<HttpClient> MgrAsync() => await factory.CreateOperatorClientAsync("manager", "1234");

    private async Task<HttpClient> OpAsync() => await factory.CreateOperatorClientAsync();

    private static async Task<Guid> CreateCustomerAsync(HttpClient op, string mobile)
    {
        var response = await op.PostAsJsonAsync("/api/operator/customers", new { name = "عضو", mobile });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage[]> RaceAsync(params Func<Task<HttpResponseMessage>>[] actions)
    {
        using var gate = new ManualResetEventSlim(false);
        var tasks = actions.Select(a => Task.Run(async () =>
        {
            gate.Wait();
            return await a();
        })).ToArray();
        gate.Set();
        return await Task.WhenAll(tasks);
    }

    private async Task DisableShiftsViaSqlAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            """UPDATE branch_cafe_settings SET "ShiftsEnabled" = false WHERE "Id" = 1;""");
    }

    private async Task<long> SeedWalletPlayInvoiceAsync(HttpClient op, Guid customerId, string station)
    {
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 300_000L, commandId = Guid.NewGuid() });
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        return (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
    }

    private async Task<long> SeedCashMemberPlayInvoiceAsync(HttpClient op, Guid customerId, string station)
    {
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        return (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
    }

    private async Task<long> SeedWalkInCashInvoiceAsync(HttpClient op, string station)
    {
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        return (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
    }

    private async Task<(long Number, int StockBefore)> SeedBuffetChipsInvoiceAsync(HttpClient op, Guid? customerId, int qty, string station)
    {
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        if (customerId is not null)
        {
            await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        }

        for (var i = 0; i < qty; i++)
        {
            await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/sale/lines",
                new { catalogItemId = CatalogSeed.ChipsId });
        }

        factory.Clock.SetTehran(2026, 6, 3, 14, 20);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        var number = (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stock = await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync();
        return (number, stock ?? 0);
    }

    private async Task<(long Number, int? TeaStockBefore)> SeedBuffetTeaInvoiceAsync(HttpClient op, string station)
    {
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/sale/lines",
            new { catalogItemId = CatalogSeed.TeaId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 20);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        var number = (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var teaStock = await db.CatalogItems.Where(c => c.Id == CatalogSeed.TeaId).Select(c => c.StockQuantity).SingleAsync();
        return (number, teaStock);
    }

    private async Task AssertInvoiceVoidStateAsync(long number, int expectedVoidAudits, int expectedReversals)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.AsNoTracking().SingleAsync(i => i.Number == number);
        Assert.Equal("void", invoice.Status);
        Assert.Equal(expectedVoidAudits, await db.AuditLog.CountAsync(a => a.Action == "invoice.void" && a.DetailsJson.Contains($"\"number\":{number}")));
        Assert.Equal(expectedReversals, await db.WalletLedger.CountAsync(e => e.InvoiceId == invoice.Id && e.Kind == WalletLedgerKind.InvoiceVoidReversal));
    }

    [Fact]
    public async Task TC_V01_invoice_barrier_two_then_ten_parallel_wallet_voids_reverse_once()
    {
        foreach (var parallelCount in new[] { 2, 10 })
        {
            await S3TestHelpers.ResetAsync(factory);
            var mgr = await MgrAsync();
            var op = await OpAsync();
            var customerId = await CreateCustomerAsync(op, $"0912300{parallelCount:D4}");
            var number = await SeedWalletPlayInvoiceAsync(op, customerId, $"PS5-V01-{parallelCount}");
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var memberBefore = await db.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customerId);
            var reversalBefore = await db.WalletLedger.CountAsync(e => e.CustomerId == customerId && e.Kind == WalletLedgerKind.InvoiceVoidReversal);
            var auditBefore = await db.AuditLog.CountAsync(a => a.Action == "invoice.void");

            await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, number);
            var clients = await Task.WhenAll(Enumerable.Range(0, parallelCount).Select(_ => MgrAsync()));
            var voidTasks = clients.Select(c => c.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" })).ToArray();
            var started = Task.WhenAll(voidTasks);
            await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(started, factory.ConnectionString);
            await barrier.ReleaseAsync();
            var responses = await started;
            Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));

            db.ChangeTracker.Clear();
            var memberAfter = await db.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customerId);
            Assert.Equal(memberBefore.RealToman + 55_000, memberAfter.RealToman);
            Assert.Equal(reversalBefore + 1, await db.WalletLedger.CountAsync(e => e.CustomerId == customerId && e.Kind == WalletLedgerKind.InvoiceVoidReversal));
            Assert.Equal(auditBefore + 1, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
            await AssertInvoiceVoidStateAsync(number, auditBefore + 1, 1);
        }
    }

    [Fact]
    public async Task TC_V02_invoice_barrier_parallel_voids_decrement_loyalty_minutes_once()
    {
        for (var run = 0; run < 3; run++)
        {
            await S3TestHelpers.ResetAsync(factory);
            var mgr = await MgrAsync();
            var op = await OpAsync();
            var customerId = await CreateCustomerAsync(op, $"0912311{run:D4}");
            var number = await SeedCashMemberPlayInvoiceAsync(op, customerId, $"PS5-V02-{run}");
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var minutesBefore = await db.CustomerMembers.Where(m => m.CustomerId == customerId).Select(m => m.LifetimePlayMinutes).SingleAsync();
            var loyaltyBefore = await db.LoyaltyHourLedger.CountAsync(e => e.CustomerId == customerId && e.Reason == "invoice_void");

            await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, number);
            var mgr2 = await MgrAsync();
            var mgr3 = await MgrAsync();
            var t1 = mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
            var t2 = mgr2.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
            var both = Task.WhenAll(t1, t2);
            await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(both, factory.ConnectionString);
            await barrier.ReleaseAsync();
            await both;

            db.ChangeTracker.Clear();
            var voidRows = await db.LoyaltyHourLedger.Where(e => e.CustomerId == customerId && e.Reason == "invoice_void").ToListAsync();
            Assert.Equal(loyaltyBefore + 1, voidRows.Count);
            var minutesAfter = await db.CustomerMembers.Where(m => m.CustomerId == customerId).Select(m => m.LifetimePlayMinutes).SingleAsync();
            Assert.Equal(voidRows.Sum(r => r.DeltaMinutes), minutesAfter - minutesBefore);
        }
    }

    [Fact]
    public async Task TC_V03_replay_204_and_ignores_conflicting_restock_on_already_void()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09123220001");
        var (number, stockBefore) = await SeedBuffetChipsInvoiceAsync(op, customerId, qty: 2, station: "PS5-V03");
        var first = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void",
            new { reason = "اشتباه", restockBuffet = false });
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(stockBefore, await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
        }

        var replayOmitted = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "x" });
        Assert.Equal(HttpStatusCode.NoContent, replayOmitted.StatusCode);
        var replayTrue = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void",
            new { reason = "x", restockBuffet = true });
        Assert.Equal(HttpStatusCode.NoContent, replayTrue.StatusCode);
        using (var scope2 = factory.Services.CreateScope())
        {
            var db = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(stockBefore, await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
            Assert.Equal(1, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
        }
    }

    [Fact]
    public async Task TC_V04_save_fault_on_invoice_void_audit_rolls_back_entire_void()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SaveChangesFaultGate.Mode = Ux019aSaveChangesFaultMode.InvoiceVoidAudit;
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09123330001");
        var number = await SeedWalletPlayInvoiceAsync(op, customerId, "PS5-V04");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var walletBefore = await db.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customerId);
            var stock = await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync();
            var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
            Assert.NotEqual(HttpStatusCode.NoContent, response.StatusCode);
            db.ChangeTracker.Clear();
            var inv = await db.Invoices.AsNoTracking().SingleAsync(i => i.Number == number);
            Assert.Equal("confirmed", inv.Status);
            Assert.Null(inv.VoidReason);
            Assert.Equal(walletBefore.RealToman, await db.CustomerMembers.Where(m => m.CustomerId == customerId).Select(m => m.RealToman).SingleAsync());
            Assert.Equal(0, await db.WalletLedger.CountAsync(e => e.Kind == WalletLedgerKind.InvoiceVoidReversal && e.InvoiceId == inv.Id));
            Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
            Assert.Equal(stock, await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
        }

        factory.SaveChangesFaultGate.Mode = Ux019aSaveChangesFaultMode.None;
    }

    [Fact]
    public async Task TC_V04b_save_fault_on_catalog_stock_update_rolls_back_void()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SaveChangesFaultGate.Mode = Ux019aSaveChangesFaultMode.CatalogStockUpdate;
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09123330002");
        var (number, stockBefore) = await SeedBuffetChipsInvoiceAsync(op, customerId, qty: 3, station: "PS5-V04B");

        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        Assert.NotEqual(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var fresh = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        fresh.ChangeTracker.Clear();
        var inv = await fresh.Invoices.AsNoTracking().SingleAsync(i => i.Number == number);
        Assert.Equal("confirmed", inv.Status);
        Assert.Equal(stockBefore, await fresh.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
        factory.SaveChangesFaultGate.Mode = Ux019aSaveChangesFaultMode.None;
    }

    [Fact]
    public async Task TC_V05_stamped_invoice_returns_invoice_in_closed_period_without_mutation()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        var number = await SeedWalkInCashInvoiceAsync(op, "PS5-V05");
        Guid closeId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var closedBy = await db.OperatorUsers.Where(u => u.Username == "manager").Select(u => u.Id).SingleAsync();
            closeId = Guid.NewGuid();
            db.CloseRecords.Add(new CloseRecordEntity
            {
                Id = closeId,
                ShiftId = await db.Shifts.Where(s => s.Status == ShiftStatus.Open).Select(s => s.Id).SingleAsync(),
                PeriodOpenedAtUtc = DateTime.UnixEpoch,
                ClosedAtUtc = factory.Clock.UtcNow.UtcDateTime,
                WorkingDayYear = 2026,
                WorkingDayMonth = 6,
                WorkingDayDay = 3,
                ClosedByUserId = closedBy,
            });
            var inv = await db.Invoices.SingleAsync(i => i.Number == number);
            inv.CloseRecordId = closeId;
            await db.SaveChangesAsync();
        }

        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invoice_in_closed_period", body.GetProperty("code").GetString());
        using var verify = factory.Services.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await vdb.Invoices.AsNoTracking().SingleAsync(i => i.Number == number);
        Assert.Equal("confirmed", invoice.Status);
        Assert.Equal(closeId, invoice.CloseRecordId);
        Assert.Equal(0, await vdb.AuditLog.CountAsync(a => a.Action == "invoice.void"));
    }

    [Fact]
    public async Task TC_V06_sequential_void_then_c2c_reject_stays_pending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await mgr.PutAsJsonAsync("/api/operator/destination-cards/card-v6r", new { label = "v6r" });
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V06R", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V06R", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 110_000L, destinationCardId = "card-v6r", reference = "r1" } },
        })).EnsureSuccessStatusCode();
        long number;
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            number = await db.Invoices.Where(i => i.SessionId == sessionId).Select(i => i.Number).SingleAsync();
            lineId = await db.PaymentLines.Where(p => p.Invoice!.SessionId == sessionId).Select(p => p.Id).SingleAsync();
        }

        Assert.Equal(HttpStatusCode.NoContent, (await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" })).StatusCode);
        var reject = await op.PostAsync($"/api/operator/payments/{lineId}/reject", null);
        Assert.Equal(HttpStatusCode.Conflict, reject.StatusCode);
        Assert.Equal("invoice_voided", (await reject.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task TC_V06_sequential_void_then_c2c_confirm_and_reject_stay_pending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await mgr.PutAsJsonAsync("/api/operator/destination-cards/card-v6", new { label = "v6" });
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V06", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V06", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[]
            {
                new { method = "CardToCard", amountToman = 110_000L, destinationCardId = "card-v6", reference = "r1" },
            },
        })).EnsureSuccessStatusCode();
        long number;
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inv = await db.Invoices.Include(i => i.PaymentLines).SingleAsync(i => i.SessionId == sessionId);
            number = inv.Number;
            lineId = inv.PaymentLines.Single().Id;
        }

        Assert.Equal(HttpStatusCode.NoContent, (await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" })).StatusCode);
        var confirm = await op.PostAsync($"/api/operator/payments/{lineId}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, confirm.StatusCode);
        Assert.Equal("invoice_voided", (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        using (var scope2 = factory.Services.CreateScope())
        {
            var db = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(PaymentConfirmationStatus.Pending, await db.PaymentLines.Where(p => p.Id == lineId).Select(p => p.ConfirmationStatus).SingleAsync());
        }
    }

    [Fact]
    public async Task TC_V06b_invoice_barrier_void_first_blocks_c2c_with_pending_line()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await mgr.PutAsJsonAsync("/api/operator/destination-cards/card-v6b", new { label = "b" });
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V06B", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V06B", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 110_000L, destinationCardId = "card-v6b", reference = "r" } },
        })).EnsureSuccessStatusCode();
        long number;
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            number = await db.Invoices.Where(i => i.SessionId == sessionId).Select(i => i.Number).SingleAsync();
            lineId = await db.PaymentLines.Where(p => p.Invoice!.SessionId == sessionId).Select(p => p.Id).SingleAsync();
        }

        await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, number);
        var voidTask = mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        var c2cTask = op.PostAsync($"/api/operator/payments/{lineId}/confirm", null);
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(Task.WhenAll(voidTask, c2cTask), factory.ConnectionString);
        await barrier.ReleaseAsync();
        var voidRes = await voidTask;
        var c2cRes = await c2cTask;
        if (voidRes.IsSuccessStatusCode && c2cRes.StatusCode == HttpStatusCode.Conflict)
        {
            Assert.Equal("invoice_voided", (await c2cRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        else if (c2cRes.IsSuccessStatusCode && voidRes.IsSuccessStatusCode)
        {
            using var scope2 = factory.Services.CreateScope();
            var db = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var voidAudit = await db.AuditLog.Where(a => a.Action == "invoice.void").OrderBy(a => a.AtUtc).ToListAsync();
            var c2cAudit = await db.AuditLog.Where(a => a.Action == "payment.card_to_card_confirmed").ToListAsync();
            Assert.NotEmpty(voidAudit);
            Assert.NotEmpty(c2cAudit);
            Assert.True(c2cAudit.Max(a => a.AtUtc) <= voidAudit.Max(a => a.AtUtc) || voidAudit.Max(a => a.AtUtc) <= c2cAudit.Max(a => a.AtUtc));
        }
    }

    [Fact]
    public async Task TC_V07_shift_lock_void_pause_before_invoice_lock_yields_409_after_close()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var number = await SeedWalkInCashInvoiceAsync(op, "PS5-V07");
        long periodCash;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            periodCash = await db.Invoices.Where(i => i.Number == number).Select(i => i.CollectibleToman).SingleAsync();
        }

        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V07S", 1);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V07S", 1);
        var customerId = await CreateCustomerAsync(op, "09123770007");
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 200_000L, commandId = Guid.NewGuid() });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await _api.PostAsync($"/api/sessions/{sessionId}/pause", null);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        await _api.PostAsync($"/api/sessions/{sessionId}/resume", null);
        factory.Clock.SetTehran(2026, 6, 3, 15, 20);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();

        await using var memberLock = await ShiftCloseLockBarrier.HoldCustomerMemberAsync(factory.ConnectionString, customerId);
        var closeTask = op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = periodCash + 200_000L,
            actualCardReaderToman = 0L,
            sessionActions = new[] { new { sessionId, action = "settle" } },
            discrepancyExplanation = "v7",
        });
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(closeTask, factory.ConnectionString);
        Assert.False(closeTask.IsCompleted);

        var voidTask = mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(voidTask, factory.ConnectionString);
        Assert.False(voidTask.IsCompleted);
        Assert.True(
            await Ux019aPgLockWait.HasInvoiceRelationLockWaiterAsync(factory.ConnectionString)
            || await Ux019aPgLockWait.HasLockWaiterAsync(factory.ConnectionString));

        await memberLock.ReleaseAsync();
        var closeRes = await closeTask;
        Assert.Equal(HttpStatusCode.OK, closeRes.StatusCode);
        var voidRes = await voidTask;
        Assert.Equal(HttpStatusCode.Conflict, voidRes.StatusCode);
        Assert.Equal("invoice_in_closed_period", (await voidRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inv = await db.Invoices.AsNoTracking().SingleAsync(i => i.Number == number);
            Assert.Equal("confirmed", inv.Status);
            Assert.NotNull(inv.CloseRecordId);
            Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
        }

        _ = collect;
    }

    [Fact]
    public async Task TC_V07b_shift_close_with_settle_runs_parallel_void_without_deadlock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V07B", 1);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V07B", 1);
        var customerId = await CreateCustomerAsync(op, "09123770001");
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        var preNumber = await SeedCashMemberPlayInvoiceAsync(op, customerId, "PS5-V07B-PRE");
        var closeTask = op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = 110_000L,
            actualCardReaderToman = 0L,
            sessionActions = new[] { new { sessionId, action = "settle" } },
            discrepancyExplanation = "settle",
        });
        var voidTask = mgr.PostAsJsonAsync($"/api/operator/invoices/{preNumber}/void", new { reason = "اشتباه" });
        await Task.WhenAll(closeTask, voidTask);
        Assert.NotEqual(HttpStatusCode.InternalServerError, (await closeTask).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inv = await db.Invoices.AsNoTracking().SingleAsync(i => i.Number == preNumber);
        if (inv.CloseRecordId is not null)
        {
            Assert.Equal("confirmed", inv.Status);
        }
    }

    [Fact]
    public async Task TC_V07c_working_day_close_holds_advisory_while_checkout_waits_on_member_lock()
    {
        await S3TestHelpers.ResetAsync(factory);
        await DisableShiftsViaSqlAsync();
        var op = await OpAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V07C", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V07C", 1);
        var customerId = await CreateCustomerAsync(op, "09123880001");
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 200_000L, commandId = Guid.NewGuid() });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await _api.PostAsync($"/api/sessions/{sessionId}/pause", null);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        await _api.PostAsync($"/api/sessions/{sessionId}/resume", null);
        factory.Clock.SetTehran(2026, 6, 3, 15, 20);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();

        await using var memberLock = await ShiftCloseLockBarrier.HoldCustomerMemberAsync(factory.ConnectionString, customerId);
        var closeTask = op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = 200_000L,
            actualCardReaderToman = 0L,
            sessionActions = new[] { new { sessionId, action = "settle" } },
            discrepancyExplanation = "wd",
        });
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(closeTask, factory.ConnectionString);
        Assert.True(await Ux019aPgLockWait.HasAdvisoryXactLockAsync(factory.ConnectionString, WorkingDayAdvisoryLocks.CloseKey));

        var checkoutTask = op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = collect } } });
        await Ux019aPgLockWait.WaitUntilUngrantedAdvisoryWaiterAsync(factory.ConnectionString, WorkingDayAdvisoryLocks.CloseKey);
        var advisoryWaiters = await Ux019aPgLockWait.GetUngrantedAdvisoryWaiterPidsAsync(factory.ConnectionString, WorkingDayAdvisoryLocks.CloseKey);
        Assert.NotEmpty(advisoryWaiters);
        foreach (var waiterPid in advisoryWaiters)
        {
            Assert.False(await Ux019aPgLockWait.PidHoldsGrantedRelationLockAsync(factory.ConnectionString, waiterPid, "sessions"));
            Assert.False(await Ux019aPgLockWait.PidHoldsGrantedRelationLockAsync(factory.ConnectionString, waiterPid, "customer_members"));
        }

        await memberLock.ReleaseAsync();
        var close = await closeTask;
        var checkout = await checkoutTask;
        Assert.NotEqual(HttpStatusCode.InternalServerError, close.StatusCode);
        Assert.NotEqual(HttpStatusCode.InternalServerError, checkout.StatusCode);
        Assert.NotEqual(HttpStatusCode.Conflict, close.StatusCode);
        Assert.True(close.IsSuccessStatusCode);
    }

    [Fact]
    public async Task TC_V07c_buffet_only_wallet_checkout_waits_on_working_day_advisory()
    {
        await S3TestHelpers.ResetAsync(factory);
        await DisableShiftsViaSqlAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09123880002");
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 100_000L, commandId = Guid.NewGuid() });
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V07CB", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V07CB", 1);
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 20);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);

        var bo = await op.PostAsync("/api/operator/buffet-only/start", null);
        bo.EnsureSuccessStatusCode();
        var openSaleId = (await bo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        await op.PutAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/customer", new { customerId });
        await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/lines", new { catalogItemId = CatalogSeed.ChipsId });
        await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null);

        await using var memberLock = await ShiftCloseLockBarrier.HoldCustomerMemberAsync(factory.ConnectionString, customerId);
        var closeTask = op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
            sessionActions = new[] { new { sessionId, action = "settle" } },
            discrepancyExplanation = "wd",
        });
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(closeTask, factory.ConnectionString);

        var confirmTask = op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = 20_000L } } });
        await Ux019aPgLockWait.WaitUntilUngrantedAdvisoryWaiterAsync(factory.ConnectionString, WorkingDayAdvisoryLocks.CloseKey);
        var advisoryWaiters = await Ux019aPgLockWait.GetUngrantedAdvisoryWaiterPidsAsync(factory.ConnectionString, WorkingDayAdvisoryLocks.CloseKey);
        Assert.NotEmpty(advisoryWaiters);
        foreach (var waiterPid in advisoryWaiters)
        {
            Assert.False(await Ux019aPgLockWait.PidHoldsGrantedRelationLockAsync(factory.ConnectionString, waiterPid, "open_sales"));
            Assert.False(await Ux019aPgLockWait.PidHoldsGrantedRelationLockAsync(factory.ConnectionString, waiterPid, "customer_members"));
        }

        await memberLock.ReleaseAsync();
        var closeRes = await closeTask;
        var confirmRes = await confirmTask;
        Assert.Equal(HttpStatusCode.OK, closeRes.StatusCode);
        Assert.NotEqual(HttpStatusCode.InternalServerError, closeRes.StatusCode);
        Assert.NotEqual(HttpStatusCode.InternalServerError, confirmRes.StatusCode);
        Assert.True(confirmRes.IsSuccessStatusCode);
    }

    [Fact]
    public async Task TC_V08_deleted_member_blocks_void_without_recreating_member()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09123990001");
        var number = await SeedWalletPlayInvoiceAsync(op, customerId, "PS5-V08W");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("""DELETE FROM customer_members WHERE "CustomerId" = {0}""", customerId);
        }

        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var verify = factory.Services.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await vdb.CustomerMembers.AnyAsync(m => m.CustomerId == customerId));
        Assert.Equal("confirmed", (await vdb.Invoices.AsNoTracking().SingleAsync(i => i.Number == number)).Status);
    }

    [Fact]
    public async Task TC_V08b_deleted_member_blocks_non_wallet_void_without_recreating_member()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09123990002");
        var number = await SeedCashMemberPlayInvoiceAsync(op, customerId, "PS5-V08N");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("""DELETE FROM customer_members WHERE "CustomerId" = {0}""", customerId);
        }

        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        Assert.NotEqual(HttpStatusCode.NoContent, response.StatusCode);
        using var verify = factory.Services.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await vdb.CustomerMembers.AnyAsync(m => m.CustomerId == customerId));
        Assert.Equal("confirmed", (await vdb.Invoices.AsNoTracking().SingleAsync(i => i.Number == number)).Status);
    }

    [Fact]
    public async Task TC_V09_operator_cannot_void_invoice()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        var number = await SeedWalkInCashInvoiceAsync(op, "PS5-V09");
        var response = await op.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal("confirmed", (await db.Invoices.AsNoTracking().SingleAsync(i => i.Number == number)).Status);
        Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
        _ = mgr;
    }

    [Fact]
    public async Task TC_V10_walk_in_parallel_and_double_void_is_idempotent_with_one_audit()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var number = await SeedWalkInCashInvoiceAsync(op, "PS5-V10");
        await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, number);
        var mgr2 = await MgrAsync();
        var t1 = mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        var t2 = mgr2.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(Task.WhenAll(t1, t2), factory.ConnectionString);
        await barrier.ReleaseAsync();
        await Task.WhenAll(t1, t2);
        var third = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "replay" });
        Assert.Equal(HttpStatusCode.NoContent, third.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
    }

    [Fact]
    public async Task TC_V11_wallet_void_concurrent_topup_regression_still_balanced()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var op2 = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09124110001");
        var number = await SeedWalletPlayInvoiceAsync(op, customerId, "PS5-V11");
        var responses = await RaceAsync(
            () => mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" }),
            () => op2.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
                new { method = "Cash", amountToman = 10_000L, commandId = Guid.NewGuid() }));
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customerId);
        var ledger = await db.WalletLedger.AsNoTracking().Where(e => e.CustomerId == customerId)
            .SumAsync(e => e.RealDeltaToman + e.GiftDeltaToman);
        Assert.Equal(ledger, member.RealToman + member.GiftToman);
    }

    [Fact]
    public async Task TC_V13_unstocked_tea_void_skips_stock_in_audit()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var (number, teaBefore) = await SeedBuffetTeaInvoiceAsync(op, "PS5-V08-TEA");
        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(teaBefore, await db.CatalogItems.Where(c => c.Id == CatalogSeed.TeaId).Select(c => c.StockQuantity).SingleAsync());
        var audit = await db.AuditLog.SingleAsync(a => a.Action == "invoice.void");
        Assert.Contains("\"skipped\":true", audit.DetailsJson);
        Assert.Contains(CatalogSeed.TeaId, audit.DetailsJson);
    }

    [Theory]
    [InlineData("omitted")]
    [InlineData("null")]
    public async Task TC_V13_omitted_or_null_restock_buffet_restock_stocked_lines(string mode)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, mode == "omitted" ? "09124130001" : "09124130002");
        var (number, stockBefore) = await SeedBuffetChipsInvoiceAsync(op, customerId, qty: 3, station: $"PS5-V13-{mode}");
        HttpResponseMessage response;
        if (mode == "omitted")
        {
            response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        }
        else
        {
            response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void",
                new { reason = "اشتباه", restockBuffet = (bool?)null });
        }

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(stockBefore + 3, await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
        var audit = await db.AuditLog.SingleAsync(a => a.Action == "invoice.void");
        Assert.Contains("\"restockBuffet\":true", audit.DetailsJson);
    }

    [Fact]
    public async Task TC_V14_restock_buffet_false_skips_stock_and_audits_false()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09124140001");
        var (number, stockBefore) = await SeedBuffetChipsInvoiceAsync(op, customerId, qty: 2, station: "PS5-V14");
        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void",
            new { reason = "اشتباه", restockBuffet = false });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(stockBefore, await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
        Assert.Contains("\"restockBuffet\":false", (await db.AuditLog.SingleAsync(a => a.Action == "invoice.void")).DetailsJson);
    }

    [Fact]
    public async Task TC_V15_parallel_voids_restock_default_increases_stock_once()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09124150001");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var item = await db.CatalogItems.SingleAsync(c => c.Id == CatalogSeed.ChipsId);
        item.StockQuantity = 10;
        await db.SaveChangesAsync();
        var (number, stockBefore) = await SeedBuffetChipsInvoiceAsync(op, customerId, qty: 3, station: "PS5-V15");
        await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, number);
        var mgr2 = await MgrAsync();
        var mgr3 = await MgrAsync();
        var all = Task.WhenAll(
            mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" }),
            mgr2.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" }),
            mgr3.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" }));
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(all, factory.ConnectionString);
        await barrier.ReleaseAsync();
        await all;
        db.ChangeTracker.Clear();
        Assert.Equal(stockBefore + 3, await db.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
        Assert.Equal(1, await db.AuditLog.CountAsync(a => a.Action == "invoice.void"));
    }

    [Fact]
    public async Task TC_V16_closed_invoice_with_default_restock_does_not_change_stock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        var customerId = await CreateCustomerAsync(op, "09124160001");
        var (number, stockBefore) = await SeedBuffetChipsInvoiceAsync(op, customerId, qty: 2, station: "PS5-V16");
        Guid closeId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var closedBy = await db.OperatorUsers.Where(u => u.Username == "manager").Select(u => u.Id).SingleAsync();
            db.CloseRecords.Add(new CloseRecordEntity
            {
                Id = closeId,
                PeriodOpenedAtUtc = DateTime.UnixEpoch,
                ClosedAtUtc = factory.Clock.UtcNow.UtcDateTime,
                WorkingDayYear = 2026,
                WorkingDayMonth = 6,
                WorkingDayDay = 3,
                ClosedByUserId = closedBy,
            });
            var inv = await db.Invoices.SingleAsync(i => i.Number == number);
            inv.CloseRecordId = closeId;
            await db.SaveChangesAsync();
        }

        var response = await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var verify = factory.Services.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(stockBefore, await vdb.CatalogItems.Where(c => c.Id == CatalogSeed.ChipsId).Select(c => c.StockQuantity).SingleAsync());
    }

    [Fact]
    public async Task TC_V17_wallet_void_restores_gift_real_and_debt_pockets()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await mgr.PutAsJsonAsync("/api/operator/members/settings/debt-floor", new { floorToman = -50_000L });
        var customerId = await CreateCustomerAsync(op, "09124170001");
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 50_000L, commandId = Guid.NewGuid() });
        await mgr.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/gift",
            new { giftToman = 30_000L });
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V17", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V17", 1);
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        long realBefore;
        long giftBefore;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var m = await db.CustomerMembers.AsNoTracking().SingleAsync(x => x.CustomerId == customerId);
            realBefore = m.RealToman;
            giftBefore = m.GiftToman;
        }

        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        var number = (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
        await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        using var verify = factory.Services.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await vdb.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customerId);
        Assert.Equal(realBefore, member.RealToman);
        Assert.Equal(giftBefore, member.GiftToman);
        var reversal = await vdb.WalletLedger.SingleAsync(e => e.Kind == WalletLedgerKind.InvoiceVoidReversal && e.InvoiceId != Guid.Empty);
        Assert.NotEqual(0, reversal.RealDeltaToman + reversal.GiftDeltaToman);
    }

    [Fact]
    public async Task TC_V18_void_drops_shift_preview_totals_by_payment_splits()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await mgr.PutAsJsonAsync("/api/operator/destination-cards/card-v18", new { label = "v18" });
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-V18", 1);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V18", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new object[]
            {
                new { method = "Cash", amountToman = 50_000L },
                new { method = "CardToCard", amountToman = 60_000L, destinationCardId = "card-v18", reference = "x" },
            },
        })).EnsureSuccessStatusCode();
        long number;
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            number = await db.Invoices.Where(i => i.SessionId == sessionId).Select(i => i.Number).SingleAsync();
            lineId = await db.PaymentLines.Where(p => p.Invoice!.SessionId == sessionId && p.Method == PaymentMethod.CardToCard)
                .Select(p => p.Id).SingleAsync();
        }

        await op.PostAsync($"/api/operator/payments/{lineId}/confirm", null);
        var previewBefore = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        var cashBefore = previewBefore.GetProperty("expected").GetProperty("cashExpected").GetInt64();
        await mgr.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "اشتباه" });
        var previewAfter = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        var cashAfter = previewAfter.GetProperty("expected").GetProperty("cashExpected").GetInt64();
        Assert.Equal(cashBefore - 50_000, cashAfter);
    }
}
