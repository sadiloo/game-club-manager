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
}
