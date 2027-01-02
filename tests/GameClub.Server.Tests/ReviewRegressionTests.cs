using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Server.Kiosk;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using GameClub.Server.Tests.Ux019aVoidAsyncSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class ReviewRegressionTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private async Task<HttpClient> MgrAsync() => await factory.CreateOperatorClientAsync("manager", "1234");

    private async Task<HttpClient> OpAsync() => await factory.CreateOperatorClientAsync();

    private static async Task<Guid> CreateCustomerAsync(HttpClient op, string mobile)
    {
        var response = await op.PostAsJsonAsync("/api/operator/customers", new { name = "عضو", mobile });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<(long Real, long Gift, long Spendable, long Ledger)> WalletStateAsync(
        GameClubWebApplicationFactory factory,
        Guid customerId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.AsNoTracking().FirstAsync(m => m.CustomerId == customerId);
        var ledger = await db.WalletLedger.AsNoTracking().Where(e => e.CustomerId == customerId)
            .SumAsync(e => e.RealDeltaToman + e.GiftDeltaToman);
        return (member.RealToman, member.GiftToman, member.RealToman + member.GiftToman, ledger);
    }

    private async Task<long> SeedWalletPlayInvoiceAsync(HttpClient op, Guid customerId, int attempt)
    {
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 300_000L, commandId = Guid.NewGuid() });
        var station = $"PS5-R5-{attempt:D4}";
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        Assert.Equal(55_000, collect);
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        var body = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("number").GetInt64();
    }

    private async Task<SessionLeasePayload> BuildMemberPcLeaseAtTehranAsync(
        HttpClient op,
        int year, int month, int day, int hour, int minute,
        Guid customerId,
        bool allowPcWhileInDebt = false,
        long? seedWalletToman = 50_000L)
    {
        factory.Clock.SetTehran(year, month, day, hour, minute);
        await S3TestHelpers.RegisterPc(_api, "PC-TEST", PilotSeed.PcNormalGroupId);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (allowPcWhileInDebt)
        {
            var branch = await db.BranchMemberSettings.SingleAsync();
            branch.AllowPcWhileInDebt = true;
            await db.SaveChangesAsync();
        }

        if (seedWalletToman is { } topUp)
        {
            (await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
                new { method = "Cash", amountToman = topUp, commandId = Guid.NewGuid() })).EnsureSuccessStatusCode();
        }

        var group = PilotSeed.PcNormalGroupId;
        var rate = await db.RateLines.SingleAsync(r => r.GroupId == group && r.PlayMode == "Online" && r.IsSpecialBand);
        rate.HourlyToman = 0;
        await db.SaveChangesAsync();

        var sid = await S3TestHelpers.StartSession(_api, "PC-TEST");
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sid}/customer", new { customerId })).EnsureSuccessStatusCode();

        var session = await db.Sessions.Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .Include(s => s.Segments).SingleAsync(s => s.Id == sid);
        var lease = await scope.ServiceProvider.GetRequiredService<KioskLeaseService>().BuildLeaseAsync(session, default);
        Assert.NotNull(lease);
        return lease.Payload;
    }

    [Fact]
    public async Task DuplicateVoid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var mgr2 = await MgrAsync();
        var op = await OpAsync();
        var customer = await CreateCustomerAsync(op, "09125150000");
        var num = await SeedWalletPlayInvoiceAsync(op, customer, 1);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, num);
        var t1 = mgr.PostAsJsonAsync($"/api/operator/invoices/{num}/void", new { reason = "first" });
        var t2 = mgr2.PostAsJsonAsync($"/api/operator/invoices/{num}/void", new { reason = "second" });
        var both = Task.WhenAll(t1, t2);
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(both, factory.ConnectionString);
        await barrier.ReleaseAsync();
        var results = await both;
        Assert.All(results, result => Assert.Equal(HttpStatusCode.NoContent, result.StatusCode));
        var state = await WalletStateAsync(factory, customer);
        var member = await db.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customer);
        Assert.True(state.Ledger == 300000 && state.Spendable == 300000 && member.LifetimePlayMinutes == 0,
            $"spendable={state.Spendable}, ledger={state.Ledger}, loyalty={member.LifetimePlayMinutes}");
    }

    [Fact]
    public async Task ChangedCustomer()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var a = await CreateCustomerAsync(op, "09125151111");
        var b = await CreateCustomerAsync(op, "09125151112");
        foreach (var c in new[] { a, b })
        {
            (await op.PostAsJsonAsync($"/api/operator/members/customers/{c}/wallet/top-up",
                new { method = "Cash", amountToman = 300_000L, commandId = Guid.NewGuid() })).EnsureSuccessStatusCode();
        }

        await S3TestHelpers.RegisterConsole(_api, op, "PS5-TEST", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sid = await S3TestHelpers.StartSession(_api, "PS5-TEST");
        var path = $"/api/operator/sessions/{sid}";
        (await op.PutAsJsonAsync(path + "/customer", new { customerId = a })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        (await op.PostAsync(path + "/bill/open", null)).EnsureSuccessStatusCode();
        var payments = new[] { new { method = "Wallet", amountToman = 55000L } };
        var preview = (await op.PostAsJsonAsync(path + "/bill/preview", new { payments })).EnsureSuccessStatusCode();
        var token = (await preview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrEmpty(token));
        (await op.PutAsJsonAsync(path + "/customer", new { customerId = b })).EnsureSuccessStatusCode();
        var reply = await op.PostAsJsonAsync(path + "/bill/confirm", new { payments, previewToken = token });
        var error = await reply.Content.ReadFromJsonAsync<JsonElement>();
        var first = await WalletStateAsync(factory, a);
        var second = await WalletStateAsync(factory, b);
        Assert.Equal(HttpStatusCode.Conflict, reply.StatusCode);
        Assert.Equal("stale_preview", error.GetProperty("code").GetString());
        Assert.Equal(300_000, first.Spendable);
        Assert.Equal(300_000, second.Spendable);
    }

    [Fact]
    public async Task ChangedCustomerBuffetOnly()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var a = await CreateCustomerAsync(op, "09125151121");
        var b = await CreateCustomerAsync(op, "09125151122");
        foreach (var c in new[] { a, b })
        {
            (await op.PostAsJsonAsync($"/api/operator/members/customers/{c}/wallet/top-up",
                new { method = "Cash", amountToman = 300_000L, commandId = Guid.NewGuid() })).EnsureSuccessStatusCode();
        }

        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        var id = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PutAsJsonAsync($"/api/operator/buffet-only/{id}/customer", new { customerId = a })).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/lines", new { catalogItemId = CatalogSeed.DamageFineId }))
            .EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{id}/checkout", null)).EnsureSuccessStatusCode();
        var payments = new[] { new { method = "Wallet", amountToman = 50_000L } };
        var preview = await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/bill/preview", new { payments });
        preview.EnsureSuccessStatusCode();
        var token = (await preview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bill").GetProperty("previewToken").GetString();
        (await op.PutAsJsonAsync($"/api/operator/buffet-only/{id}/customer", new { customerId = b })).EnsureSuccessStatusCode();
        var reply = await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/confirm", new { payments, previewToken = token });
        var error = await reply.Content.ReadFromJsonAsync<JsonElement>();
        var walletA = await WalletStateAsync(factory, a);
        var walletB = await WalletStateAsync(factory, b);
        Assert.Equal(HttpStatusCode.Conflict, reply.StatusCode);
        Assert.Equal("stale_preview", error.GetProperty("code").GetString());
        Assert.Equal(300_000, walletA.Spendable);
        Assert.Equal(300_000, walletB.Spendable);
    }

    [Fact]
    public async Task VoidPending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await MgrAsync();
        var op = await OpAsync();
        (await manager.PutAsJsonAsync("/api/operator/destination-cards/card-a", new { label = "A" })).EnsureSuccessStatusCode();
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        var id = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/lines", new { catalogItemId = CatalogSeed.DamageFineId })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{id}/checkout", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/confirm",
            new { payments = new[] { new { method = "CardToCard", amountToman = 50000, destinationCardId = "card-a" } } }))
            .EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inv = await db.Invoices.SingleAsync();
        var p = await db.PaymentLines.SingleAsync();
        (await manager.PostAsJsonAsync($"/api/operator/invoices/{inv.Number}/void", new { reason = "test" })).EnsureSuccessStatusCode();
        var list = await op.GetStringAsync("/api/operator/payments/pending-card-to-card");
        Assert.Equal("[]", list);
        foreach (var action in new[] { "confirm", "reject" })
        {
            using var reply = await op.PostAsync($"/api/operator/payments/{p.Id}/{action}", null);
            Assert.Equal(HttpStatusCode.Conflict, reply.StatusCode);
            var error = await reply.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("invoice_voided", error.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task VoidPending_confirm_waits_on_invoice_for_update()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await MgrAsync();
        var op = await OpAsync();
        (await manager.PutAsJsonAsync("/api/operator/destination-cards/card-c2c-lock", new { label = "L" })).EnsureSuccessStatusCode();
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        var id = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/lines", new { catalogItemId = CatalogSeed.DamageFineId })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{id}/checkout", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/confirm",
            new { payments = new[] { new { method = "CardToCard", amountToman = 50000, destinationCardId = "card-c2c-lock" } } }))
            .EnsureSuccessStatusCode();
        long number;
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            number = await db.Invoices.Select(i => i.Number).SingleAsync();
            lineId = await db.PaymentLines.Select(p => p.Id).SingleAsync();
        }

        await using var barrier = await InvoiceRowLockBarrier.HoldByNumberAsync(factory.ConnectionString, number);
        var voidTask = manager.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "test" });
        var confirmTask = op.PostAsync($"/api/operator/payments/{lineId}/confirm", null);
        var both = Task.WhenAll(voidTask, confirmTask);
        await Ux019aPgLockWait.WaitUntilLockWaiterOrCompletedAsync(both, factory.ConnectionString);
        Assert.False(confirmTask.IsCompleted, "C2C confirm must block on invoice FOR UPDATE while an external invoice lock is held");
        await barrier.ReleaseAsync();
        var voidRes = await voidTask;
        var confirmRes = await confirmTask;
        if (voidRes.IsSuccessStatusCode && confirmRes.StatusCode == HttpStatusCode.Conflict)
        {
            Assert.Equal("invoice_voided", (await confirmRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        else
        {
            voidRes.EnsureSuccessStatusCode();
            confirmRes.EnsureSuccessStatusCode();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var invoiceStatus = await db.Invoices.Where(i => i.Number == number).Select(i => i.Status).SingleAsync();
            var paymentStatus = await db.PaymentLines.Where(p => p.Id == lineId).Select(p => p.ConfirmationStatus).SingleAsync();
            if (invoiceStatus == "void")
            {
                Assert.Equal(PaymentConfirmationStatus.Pending, paymentStatus);
            }
        }
    }

    [Fact]
    public async Task PriceChange()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await MgrAsync();
        var op = await OpAsync();
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        var id = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        async Task Add() => (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/lines", new { catalogItemId = CatalogSeed.DamageFineId })).EnsureSuccessStatusCode();
        await Add();
        (await manager.PutAsJsonAsync($"/api/operator/catalog/items/{CatalogSeed.DamageFineId}",
            new { categoryId = CatalogSeed.ServicesCategoryId, name = "Updated", kind = "ServiceFixed", unitPriceToman = 70000 })).EnsureSuccessStatusCode();
        await Add();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(120000L, await db.OpenSaleLines.Where(x => x.OpenSaleId == id).SumAsync(x => x.LineTotalToman));
    }

    [Fact]
    public async Task ZeroDuration()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-ZERO", 1);
        var sid = await S3TestHelpers.StartSession(_api, "PS5-ZERO");
        var path = $"/api/operator/sessions/{sid}/prepaid/duration";
        foreach (var minutes in new[] { 0, -1 })
        {
            var bad = await op.PostAsJsonAsync(path, new { minutes });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            Assert.Equal("invalid_minutes", (await bad.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }

        using var emptyBody = new StringContent("{}", Encoding.UTF8, "application/json");
        var empty = await op.PostAsync(path, emptyBody);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("invalid_minutes", (await empty.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var ok = await op.PostAsJsonAsync(path, new { minutes = 30 });
        ok.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task GuestMissingAmount()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        await S3TestHelpers.RegisterPc(_api, "PC-GUEST", PilotSeed.PcNormalGroupId);
        async Task AssertInvalidMinutes(object body)
        {
            var start = await op.PostAsJsonAsync("/api/operator/stations/PC-GUEST/start-guest", body);
            Assert.Equal(HttpStatusCode.BadRequest, start.StatusCode);
            Assert.Equal("invalid_minutes", (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Sessions.AnyAsync());
        }

        var amountOnly = await op.PostAsJsonAsync("/api/operator/stations/PC-GUEST/start-guest", new { prepaidKind = 2, openPayAtEnd = false });
        Assert.Equal(HttpStatusCode.BadRequest, amountOnly.StatusCode);
        Assert.Equal("invalid_amount", (await amountOnly.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        await AssertInvalidMinutes(new { prepaidKind = 1, openPayAtEnd = false });
        await AssertInvalidMinutes(new { prepaidKind = 1, minutes = 0, openPayAtEnd = false });
    }

    [Fact]
    public async Task TableBill()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        (await mgr.PutAsJsonAsync("/api/operator/console-table-rates/table",
            new { cells = new[] { new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 60000L } } }))
            .EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync("/api/operator/stations/admin", new { id = "TBL-1", name = "Table", groupId = "table" })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var start = (await op.PostAsJsonAsync("/api/operator/stations/TBL-1/start", new { playerCount = 1, mode = "Offline" })).EnsureSuccessStatusCode();
        var sid = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        var bill = await op.PostAsync($"/api/operator/sessions/{sid}/bill/open", null);
        Assert.True(bill.IsSuccessStatusCode, $"start={(int)start.StatusCode} bill={(int)bill.StatusCode} {await bill.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task TableBillCloseSettle()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        (await mgr.PutAsJsonAsync("/api/operator/console-table-rates/table",
            new { cells = new[] { new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 60000L } } }))
            .EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync("/api/operator/stations/admin", new { id = "TBL-CS", name = "Table", groupId = "table" })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var open = await op.PostAsJsonAsync("/api/operator/stations/TBL-CS/start", new { playerCount = 1, mode = "Offline" });
        open.EnsureSuccessStatusCode();
        var sessionId = (await open.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        var preview = await op.GetAsync($"/api/operator/sessions/{sessionId}/close-settle-preview");
        preview.EnsureSuccessStatusCode();
        var collect = (await preview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("collectibleToman").GetInt64();
        Assert.True(collect > 0);
        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = collect,
            actualCardReaderToman = 0L,
            sessionActions = new[] { new { sessionId, action = "settle" } },
        })).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Sessions.CountAsync());
            Assert.Equal(1, await db.Invoices.CountAsync());
            Assert.False(await db.PendingBills.AnyAsync());
            var invoice = await db.Invoices
                .AsNoTracking()
                .Include(i => i.Session)!.ThenInclude(s => s!.Station)!.ThenInclude(st => st!.Group)
                .Include(i => i.TimeLines)
                .SingleAsync(i => i.SessionId == sessionId);
            Assert.Equal("TBL-CS", invoice.Session!.StationId);
            Assert.Equal(StationKind.TimedTable, invoice.Session.Station!.Group!.Kind);
            Assert.Equal(SessionStatus.Closed, invoice.Session!.Status);
            Assert.Equal(collect, invoice.CollectibleToman);
            Assert.True(invoice.TimeGrossToman > 0);
            Assert.NotEmpty(invoice.TimeLines);
            Assert.False(
                await db.AuditLog.AnyAsync(a => a.Action == "internet.auto_on"),
                "TimedTable close-settle must use the console path; PC pending-bill close-settle writes internet.auto_on.");
        }
    }

    [Fact]
    public async Task MissingTariff()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        (await mgr.PostAsJsonAsync("/api/operator/stations/admin", new { id = "TBL-2", name = "Table", groupId = "table" })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var quote = await op.GetAsync("/api/operator/stations/TBL-2/start-quote?playerCount=2&mode=Offline");
        Assert.Equal(HttpStatusCode.Conflict, quote.StatusCode);
        var start = await op.PostAsJsonAsync("/api/operator/stations/TBL-2/start", new { playerCount = 2, mode = "Offline" });
        Assert.Equal(HttpStatusCode.Conflict, start.StatusCode);
        Assert.Equal("tariff_not_found", (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        factory.Clock.SetTehran(2026, 6, 3, 14, 5);
        var grid = await op.GetAsync("/api/operator/grid");
        Assert.True(grid.IsSuccessStatusCode, await grid.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FreeBand()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var customer = await CreateCustomerAsync(op, "09125151113");
        (await op.PostAsJsonAsync($"/api/operator/members/customers/{customer}/wallet/top-up",
            new { method = "Cash", amountToman = 50_000L, commandId = Guid.NewGuid() })).EnsureSuccessStatusCode();

        var at0400 = await BuildMemberPcLeaseAtTehranAsync(op, 2026, 6, 3, 4, 0, customer);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.Sessions.Include(s => s.Segments).SingleAsync();
            var checkpoint = session.LastCheckpointUtc ?? factory.Clock.UtcNow.UtcDateTime;
            Assert.Equal(checkpoint.Add(DeadPcMonitor.Timeout), at0400.AuthorizedUntilUtc);
        }

        await S3TestHelpers.ResetAsync(factory);
        var op0825 = await OpAsync();
        customer = await CreateCustomerAsync(op0825, "09125151114");
        (await op0825.PostAsJsonAsync($"/api/operator/members/customers/{customer}/wallet/top-up",
            new { method = "Cash", amountToman = 50_000L, commandId = Guid.NewGuid() })).EnsureSuccessStatusCode();
        var at0825 = await BuildMemberPcLeaseAtTehranAsync(op0825, 2026, 6, 3, 8, 25, customer);
        var paidBandStart = TehranTime.At(2026, 6, 3, 8, 30, 0).ToUniversalTime().UtcDateTime;
        Assert.Equal(paidBandStart, at0825.AuthorizedUntilUtc);

        await S3TestHelpers.ResetAsync(factory);
        var opDebt = await OpAsync();
        var mgr = await MgrAsync();
        customer = await CreateCustomerAsync(opDebt, "09125151115");
        (await mgr.PostAsJsonAsync($"/api/operator/members/customers/{customer}/opening-balance",
            new { debtToman = 10_000L, giftToman = 0L, lifetimeHours = 0L })).EnsureSuccessStatusCode();
        var debtLease = await BuildMemberPcLeaseAtTehranAsync(opDebt, 2026, 6, 3, 4, 0, customer, allowPcWhileInDebt: true, seedWalletToman: null);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.Sessions.Include(s => s.Segments).SingleAsync();
            var checkpoint = session.LastCheckpointUtc ?? factory.Clock.UtcNow.UtcDateTime;
            Assert.Equal(checkpoint, debtLease.AuthorizedUntilUtc);
        }
    }
}
