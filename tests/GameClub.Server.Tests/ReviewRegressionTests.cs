using System.Net;
using System.Net.Http.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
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
        return (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetGuid();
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
            new { method = "Cash", amountToman = 300_000L, commandId = Guid.NewGuid()});
        var station = $"PS5-R5-{attempt:D4}";
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId });
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var bill = await op.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        Assert.Equal(55_000, collect);
        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = collect } } });
        confirm.EnsureSuccessStatusCode();
        var body = await confirm.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        return body.GetProperty("number").GetInt64();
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
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""SELECT "CustomerId" FROM customer_members WHERE "CustomerId" = {0} FOR UPDATE""", customer);
        var both = RaceAsync(
             ()=>mgr.PostAsJsonAsync($"/api/operator/invoices/{num}/void", new {reason="first"}),
             ()=>mgr2.PostAsJsonAsync($"/api/operator/invoices/{num}/void", new {reason="second"}));
        await Task.Delay(750);
        await tx.CommitAsync();
        var results = await both;
        Assert.All(results, result => Assert.Equal(HttpStatusCode.NoContent, result.StatusCode));
        var state = await WalletStateAsync(factory, customer);
        var member = await db.CustomerMembers.AsNoTracking().SingleAsync(m=>m.CustomerId==customer);
        Assert.True(state.Ledger == 300000 && state.Spendable == 300000 && member.LifetimePlayMinutes==0, $"statuses={string.Join(",",results.Select(r=>(int)r.StatusCode))}, spendable={state.Spendable}, ledger={state.Ledger}, loyalty={member.LifetimePlayMinutes}");
    }

    [Fact]
    public async Task ChangedCustomer()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op=await OpAsync();
        var a=await CreateCustomerAsync(op,"09125151111");
        var b=await CreateCustomerAsync(op,"09125151112");
        foreach(var c in new[]{a,b}) (await op.PostAsJsonAsync($"/api/operator/members/customers/{c}/wallet/top-up",
            new { method = "Cash", amountToman = 300_000L, commandId = Guid.NewGuid()})).EnsureSuccessStatusCode();
        await S3TestHelpers.RegisterConsole(_api,op,"PS5-TEST",1);
        factory.Clock.SetTehran(2026,6,3,14,0);
        var sid=await S3TestHelpers.StartSession(_api,"PS5-TEST");
        var path=$"/api/operator/sessions/{sid}";
        (await op.PutAsJsonAsync(path+"/customer",new {customerId=a})).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026,6,3,14,30);
        (await op.PostAsync(path+"/bill/open",null)).EnsureSuccessStatusCode();
        var payments=new[]{new {method="Wallet",amountToman=55000L}};
        var preview=(await op.PostAsJsonAsync(path+"/bill/preview",new {payments})).EnsureSuccessStatusCode();
        var token=(await preview.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrEmpty(token));
        (await op.PutAsJsonAsync(path+"/customer",new {customerId=b})).EnsureSuccessStatusCode();
        var reply=await op.PostAsJsonAsync(path+"/bill/confirm",new {payments,previewToken=token});
        var first=await WalletStateAsync(factory,a);
        var second=await WalletStateAsync(factory,b);
        Assert.True(reply.StatusCode == HttpStatusCode.Conflict && first.Spendable == 300000 && second.Spendable == 300000,$"status={(int)reply.StatusCode} A={first.Spendable} B={second.Spendable}");
    }

    [Fact]
    public async Task VoidPending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await MgrAsync();
        var op = await OpAsync();
        (await manager.PutAsJsonAsync("/api/operator/destination-cards/card-a",new {label="A"})).EnsureSuccessStatusCode();
        var start=await op.PostAsync("/api/operator/buffet-only/start",null);
        var id=(await start.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/lines",new {catalogItemId=CatalogSeed.DamageFineId})).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{id}/checkout",null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/confirm",new {payments=new[]{new {method="CardToCard",amountToman=50000,destinationCardId="card-a"}}})).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inv=await db.Invoices.SingleAsync();
        var p=await db.PaymentLines.SingleAsync();
        (await manager.PostAsJsonAsync($"/api/operator/invoices/{inv.Number}/void",new {reason="test"})).EnsureSuccessStatusCode();
        var list=await op.GetStringAsync("/api/operator/payments/pending-card-to-card");
        Assert.Equal("[]", list);
        foreach (var action in new[] { "confirm", "reject" })
        {
            using var reply = await op.PostAsync($"/api/operator/payments/{p.Id}/{action}", null);
            Assert.Equal(HttpStatusCode.Conflict, reply.StatusCode);
            var error = await reply.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.Equal("invoice_voided", error.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task PriceChange()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await MgrAsync();
        var op = await OpAsync();
        var start=await op.PostAsync("/api/operator/buffet-only/start",null);
        var id=(await start.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("openSaleId").GetGuid();
        async Task Add() => (await op.PostAsJsonAsync($"/api/operator/buffet-only/{id}/lines",new {catalogItemId=CatalogSeed.DamageFineId})).EnsureSuccessStatusCode();
        await Add();
        (await manager.PutAsJsonAsync($"/api/operator/catalog/items/{CatalogSeed.DamageFineId}", new {categoryId=CatalogSeed.ServicesCategoryId,name="Updated",kind="ServiceFixed",unitPriceToman=70000})).EnsureSuccessStatusCode();
        await Add();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(120000L, await db.OpenSaleLines.Where(x=>x.OpenSaleId==id).SumAsync(x=>x.LineTotalToman));
    }

    [Fact]
    public async Task ZeroDuration()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op=await OpAsync();
        await S3TestHelpers.RegisterConsole(_api,op,"PS5-ZERO",1);
        var sid=await S3TestHelpers.StartSession(_api,"PS5-ZERO");
        var path=$"/api/operator/sessions/{sid}/prepaid/duration";
        var first=await op.PostAsJsonAsync(path,new {minutes=0});
        var second=await op.PostAsJsonAsync(path,new {minutes=30});
        Assert.True(!first.IsSuccessStatusCode && second.IsSuccessStatusCode,$"first={(int)first.StatusCode} second={(int)second.StatusCode} {await second.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task GuestMissingAmount()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op=await OpAsync();
        await S3TestHelpers.RegisterPc(_api,"PC-GUEST",GameClub.Billing.PilotSeed.PcNormalGroupId);
        var start=await op.PostAsJsonAsync("/api/operator/stations/PC-GUEST/start-guest",new {prepaidKind=2,openPayAtEnd=false});
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var s=await db.Sessions.SingleOrDefaultAsync();
        Assert.True(!start.IsSuccessStatusCode && s==null,$"status={(int)start.StatusCode} state={s?.Status} prepaid={s?.PrepaidKind}");
    }

    [Fact]
    public async Task TableBill()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr=await MgrAsync();
        var op=await OpAsync();
        (await mgr.PutAsJsonAsync("/api/operator/console-table-rates/table",
            new {cells=new[]{new {playerCount=1, mode="Offline",isSpecialBand=false,hourlyToman=60000L}}})).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync("/api/operator/stations/admin",new {id="TBL-1",name="Table",groupId="table"})).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026,6,3,14,0);
        var start=(await op.PostAsJsonAsync("/api/operator/stations/TBL-1/start",new {playerCount=1,mode="Offline"})).EnsureSuccessStatusCode();
        var sid=(await start.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetGuid();
        factory.Clock.SetTehran(2026,6,3,14,30);
        var bill=await op.PostAsync($"/api/operator/sessions/{sid}/bill/open",null);
        Assert.True(bill.IsSuccessStatusCode,$"start={(int)start.StatusCode} bill={(int)bill.StatusCode} {await bill.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task MissingTariff()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr=await MgrAsync();
        var op=await OpAsync();
        (await mgr.PostAsJsonAsync("/api/operator/stations/admin",new {id="TBL-2",name="Table",groupId="table"})).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026,6,3,14,0);
        var quote=await op.GetAsync("/api/operator/stations/TBL-2/start-quote?playerCount=2&mode=Offline");
        Assert.Equal(HttpStatusCode.Conflict,quote.StatusCode);
        var start=await op.PostAsJsonAsync("/api/operator/stations/TBL-2/start",new {playerCount=2,mode="Offline"});
        factory.Clock.SetTehran(2026,6,3,14,5);
        var grid=await op.GetAsync("/api/operator/grid");
        Assert.True(!start.IsSuccessStatusCode && grid.IsSuccessStatusCode,$"quote={(int)quote.StatusCode} start={(int)start.StatusCode} grid={(int)grid.StatusCode} {(grid.IsSuccessStatusCode?"":await grid.Content.ReadAsStringAsync())}");
    }

    [Fact]
    public async Task FreeBand()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op=await OpAsync();
        var c=await CreateCustomerAsync(op,"09125151113");
        (await op.PostAsJsonAsync($"/api/operator/members/customers/{c}/wallet/top-up",
            new { method = "Cash", amountToman = 50000L, commandId = Guid.NewGuid()})).EnsureSuccessStatusCode();
        var group=GameClub.Billing.PilotSeed.PcNormalGroupId;
        await S3TestHelpers.RegisterPc(_api,"PC-TEST",group);
        factory.Clock.SetTehran(2026,6,3,4,0);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rate = await db.RateLines.SingleAsync(r=>r.GroupId==group&&r.PlayMode=="Online"&&r.IsSpecialBand);
        rate.HourlyToman=0;
        await db.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<GameClub.Server.Kiosk.KioskFundingGuard>().EnsureMemberMayPlayAsync(c,"PC-TEST",default);
        var sid=await S3TestHelpers.StartSession(_api,"PC-TEST");
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sid}/customer",new {customerId=c})).EnsureSuccessStatusCode();
        var session=await db.Sessions.Include(s=>s.Station)!.ThenInclude(st=>st!.Group).Include(s=>s.Segments).SingleAsync(s=>s.Id==sid);
        var lease=await scope.ServiceProvider.GetRequiredService<GameClub.Server.Kiosk.KioskLeaseService>().BuildLeaseAsync(session,default);
        Assert.NotNull(lease);
        var p=lease.Payload;
        Assert.True(p.AuthorizedUntilUtc>p.IssuedAtUtc,$"until={p.AuthorizedUntilUtc:O} issued={p.IssuedAtUtc:O}");
    }
}
