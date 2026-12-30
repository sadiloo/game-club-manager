using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// Issue #6 / AC-1..AC-14 — CardToCard destination validation on payment_lines
/// (bill confirm + buffet-only). ADJ-1..ADJ-7. Behavioural HTTP + Postgres only.
/// </summary>
[Collection("server")]
public sealed class CardToCardDestinationValidationTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private const string RequiredCode = "destination_card_required";
    private const string InvalidCode = "destination_card_invalid";
    private const string RequiredMessage = "کارت مقصد را انتخاب کنید.";
    private const string InvalidMessage = "کارت مقصد معتبر نیست. کارت دیگری انتخاب کنید.";
    private const long HourPc = 80_000L;

    private async Task<HttpClient> OpAsync() => await factory.CreateOperatorClientAsync();
    private async Task<HttpClient> ManagerAsync() => await factory.CreateOperatorClientAsync("manager", "1234");

    private async Task SeedActiveCardAsync(HttpClient manager, string id, string label = "A")
    {
        (await manager.PutAsJsonAsync($"/api/operator/destination-cards/{id}", new { label })).EnsureSuccessStatusCode();
    }

    private async Task SeedInactiveCardAsync(string id, string label = "inactive")
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DestinationCards.Add(new DestinationCardEntity { Id = id, Label = label, IsActive = false });
        await db.SaveChangesAsync();
    }

    private async Task<(Guid SessionId, long Collectible)> OpenPcBillAsync(string stationId)
    {
        await S3TestHelpers.RegisterPc(_api, stationId, PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, stationId);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        return (sessionId, HourPc);
    }

    private async Task<(Guid OpenSaleId, long Amount)> OpenBuffetCheckoutAsync(HttpClient op, long amountToman)
    {
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/lines", new
        {
            catalogItemId = "custom-service",
            customAmountToman = amountToman,
        })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        return (openSaleId, amountToman);
    }

    private static async Task<JsonElement> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body;
    }

    private async Task AssertZeroMoneyStateAsync(
        Guid? sessionId,
        Guid? openSaleId,
        string confirmAuditAction,
        Guid? memberId = null,
        long? expectedWalletReal = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync());
        Assert.Equal(0, await db.PaymentLines.CountAsync());
        Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action == confirmAuditAction));

        if (sessionId is Guid sid)
        {
            var session = await db.Sessions.SingleAsync(s => s.Id == sid);
            Assert.True(
                session.Status is SessionStatus.AwaitingPayment or SessionStatus.BillOpen,
                $"session status was {session.Status}");
            Assert.True(await db.PendingBills.AnyAsync(b => b.SessionId == sid));
        }

        if (openSaleId is Guid oid)
        {
            Assert.True(await db.OpenSales.AnyAsync(s => s.Id == oid));
            Assert.True(await db.PendingBills.AnyAsync(b => b.OpenSaleId == oid));
        }

        if (memberId is Guid mid && expectedWalletReal is long expected)
        {
            var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == mid);
            Assert.Equal(expected, member.RealToman);
        }
    }

    private async Task AssertRejectionAsync(
        HttpResponseMessage response,
        string code,
        string message,
        Guid? sessionId = null,
        Guid? openSaleId = null,
        string auditAction = "bill.confirm",
        Guid? memberId = null,
        long? expectedWalletReal = null)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadErrorAsync(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(message, body.GetProperty("message").GetString());
        await AssertZeroMoneyStateAsync(sessionId, openSaleId, auditAction, memberId, expectedWalletReal);
    }

    // --- US1 bill missing ---

    [Fact]
    public async Task bill_c2c_omit_destination_returns_400_required()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-OMIT");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new object[] { new { method = "CardToCard", amountToman = amount } } });
        await AssertRejectionAsync(response, RequiredCode, RequiredMessage, sessionId: sessionId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task bill_c2c_blank_whitespace_returns_400_required(string dest)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-WS");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = dest },
                },
            });
        await AssertRejectionAsync(response, RequiredCode, RequiredMessage, sessionId: sessionId);
    }

    [Fact]
    public async Task bill_c2c_method_case_insensitive_missing_returns_400_required()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-CASE");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new object[]
                {
                    new { method = "cardtocard", amountToman = amount },
                },
            });
        await AssertRejectionAsync(response, RequiredCode, RequiredMessage, sessionId: sessionId);
    }

    // --- US2 bill unknown / inactive ---

    [Fact]
    public async Task bill_c2c_unknown_returns_400_invalid_not_500()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-UNK");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = "bogus-no-row" },
                },
            });
        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        await AssertRejectionAsync(response, InvalidCode, InvalidMessage, sessionId: sessionId);
    }

    [Fact]
    public async Task bill_c2c_inactive_returns_400_invalid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        await SeedInactiveCardAsync("old-card");
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-INACT");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = "old-card" },
                },
            });
        await AssertRejectionAsync(response, InvalidCode, InvalidMessage, sessionId: sessionId);
    }

    [Fact]
    public async Task bill_c2c_padded_inactive_returns_400_invalid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        await SeedInactiveCardAsync("old-card");
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-PAD-INACT");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = " old-card " },
                },
            });
        await AssertRejectionAsync(response, InvalidCode, InvalidMessage, sessionId: sessionId);
    }

    // --- US3 happy path / non-C2C ---

    [Fact]
    public async Task bill_c2c_active_succeeds_pending_stores_id()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-OK");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = "card-a" },
                },
            });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var line = await db.PaymentLines.SingleAsync();
        Assert.Equal("card-a", line.DestinationCardId);
        Assert.Equal(PaymentConfirmationStatus.Pending, line.ConfirmationStatus);
    }

    [Fact]
    public async Task bill_c2c_padded_active_stores_trimmed_db_value()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-PAD");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = " card-a " },
                },
            });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal("card-a", (await db.PaymentLines.SingleAsync()).DestinationCardId);
    }

    [Fact]
    public async Task bill_cash_without_destination_succeeds()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-CASH");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = amount } } });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.CountAsync());
    }

    [Fact]
    public async Task bill_cash_with_bogus_destination_does_not_return_destination_card_codes()
    {
        // ADJ-7b / BC-4: non-C2C must not get destination_card_* validation.
        // Pre-existing payment_lines FK may still yield 500 when a bogus id is stored — that is unchanged.
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-CASH-BOGUS");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "Cash", amountToman = amount, destinationCardId = "bogus-no-row" },
                },
            });
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var body = await ReadErrorAsync(response);
            var code = body.GetProperty("code").GetString();
            Assert.NotEqual(RequiredCode, code);
            Assert.NotEqual(InvalidCode, code);
        }
    }

    [Fact]
    public async Task bill_card_reader_with_bogus_destination_does_not_return_destination_card_codes()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-CR-BOGUS");
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardReader", amountToman = amount, destinationCardId = "bogus-no-row" },
                },
            });
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var body = await ReadErrorAsync(response);
            var code = body.GetProperty("code").GetString();
            Assert.NotEqual(RequiredCode, code);
            Assert.NotEqual(InvalidCode, code);
        }
    }

    // --- ADJ-4 multi C2C ---

    [Fact]
    public async Task bill_two_c2c_same_active_card_succeeds()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-2SAME");
        var half = amount / 2;
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = half, destinationCardId = "card-a" },
                    new { method = "CardToCard", amountToman = amount - half, destinationCardId = "card-a" },
                },
            });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.PaymentLines.CountAsync());
        Assert.All(await db.PaymentLines.ToListAsync(), l => Assert.Equal("card-a", l.DestinationCardId));
    }

    [Fact]
    public async Task bill_two_c2c_distinct_active_cards_succeeds()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        await SeedActiveCardAsync(manager, "card-b", "B");
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-2DIST");
        var half = amount / 2;
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = half, destinationCardId = "card-a" },
                    new { method = "CardToCard", amountToman = amount - half, destinationCardId = "card-b" },
                },
            });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var ids = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .PaymentLines.Select(l => l.DestinationCardId).OrderBy(x => x).ToListAsync();
        Assert.Equal(new[] { "card-a", "card-b" }, ids);
    }

    [Theory]
    [InlineData("unknown", "bogus-no-row", InvalidCode, InvalidMessage)]
    [InlineData("inactive", "old-card", InvalidCode, InvalidMessage)]
    [InlineData("missing", null, RequiredCode, RequiredMessage)]
    public async Task bill_two_c2c_first_valid_second_bad_returns_400(
        string kind,
        string? secondDest,
        string code,
        string message)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        if (kind == "inactive")
        {
            await SeedInactiveCardAsync("old-card");
        }

        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-2BAD");
        var half = amount / 2;
        object second = secondDest is null
            ? new { method = "CardToCard", amountToman = amount - half }
            : new { method = "CardToCard", amountToman = amount - half, destinationCardId = secondDest };
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new object[]
                {
                    new { method = "CardToCard", amountToman = half, destinationCardId = "card-a" },
                    second,
                },
            });
        await AssertRejectionAsync(response, code, message, sessionId: sessionId);
    }

    [Fact]
    public async Task bill_mixed_cash_plus_bad_c2c_returns_400_atomic()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (sessionId, amount) = await OpenPcBillAsync("PC-C2C-MIX");
        var half = amount / 2;
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new object[]
                {
                    new { method = "Cash", amountToman = half },
                    new { method = "CardToCard", amountToman = amount - half },
                },
            });
        await AssertRejectionAsync(response, RequiredCode, RequiredMessage, sessionId: sessionId);
    }

    // --- ADJ-5 member allocation ---

    [Fact]
    public async Task member_bill_c2c_missing_returns_400_required()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        var customer = await manager.PostAsJsonAsync("/api/operator/customers", new { name = "عضو", mobile = "09120001111" });
        customer.EnsureSuccessStatusCode();
        var customerId = (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-MEM-MISS", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-MEM-MISS", 1);
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new object[] { new { method = "CardToCard", amountToman = collect } } });
        await AssertRejectionAsync(response, RequiredCode, RequiredMessage, sessionId: sessionId);
    }

    [Fact]
    public async Task member_bill_c2c_padded_active_stores_trimmed()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        var customer = await manager.PostAsJsonAsync("/api/operator/customers", new { name = "عضو", mobile = "09120002222" });
        customer.EnsureSuccessStatusCode();
        var customerId = (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-MEM-PAD", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-MEM-PAD", 1);
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        var collect = bill.GetProperty("collectibleToman").GetInt64();
        var response = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = collect, destinationCardId = " card-a " },
                },
            });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        Assert.Equal("card-a", (await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.SingleAsync()).DestinationCardId);
    }

    // --- ADJ-3 buffet symmetry ---

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task buffet_c2c_blank_returns_400_required(string dest)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = dest },
                },
            });
        await AssertRejectionAsync(
            response,
            RequiredCode,
            RequiredMessage,
            openSaleId: openSaleId,
            auditAction: "buffet_only.confirm");
    }

    [Fact]
    public async Task buffet_c2c_omit_returns_400_required()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments = new object[] { new { method = "CardToCard", amountToman = amount } } });
        await AssertRejectionAsync(
            response,
            RequiredCode,
            RequiredMessage,
            openSaleId: openSaleId,
            auditAction: "buffet_only.confirm");
    }

    [Fact]
    public async Task buffet_c2c_unknown_returns_400_invalid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = "bogus-no-row" },
                },
            });
        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        await AssertRejectionAsync(
            response,
            InvalidCode,
            InvalidMessage,
            openSaleId: openSaleId,
            auditAction: "buffet_only.confirm");
    }

    [Fact]
    public async Task buffet_c2c_inactive_returns_400_invalid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        await SeedInactiveCardAsync("old-card");
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = "old-card" },
                },
            });
        await AssertRejectionAsync(
            response,
            InvalidCode,
            InvalidMessage,
            openSaleId: openSaleId,
            auditAction: "buffet_only.confirm");
    }

    [Fact]
    public async Task buffet_c2c_padded_active_stores_trimmed()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new[]
                {
                    new { method = "CardToCard", amountToman = amount, destinationCardId = " card-a " },
                },
            });
        response.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        Assert.Equal("card-a", (await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.SingleAsync()).DestinationCardId);
    }

    [Fact]
    public async Task buffet_mixed_cash_plus_bad_c2c_returns_400_atomic()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var half = amount / 2;
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new object[]
                {
                    new { method = "Cash", amountToman = half },
                    new { method = "CardToCard", amountToman = amount - half, destinationCardId = "bogus-no-row" },
                },
            });
        await AssertRejectionAsync(
            response,
            InvalidCode,
            InvalidMessage,
            openSaleId: openSaleId,
            auditAction: "buffet_only.confirm");
    }

    [Fact]
    public async Task buffet_two_c2c_second_invalid_returns_400()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var manager = await ManagerAsync();
        await SeedActiveCardAsync(manager, "card-a");
        var (openSaleId, amount) = await OpenBuffetCheckoutAsync(op, 50_000);
        var half = amount / 2;
        var response = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new
            {
                payments = new object[]
                {
                    new { method = "CardToCard", amountToman = half, destinationCardId = "card-a" },
                    new { method = "CardToCard", amountToman = amount - half, destinationCardId = "bogus-no-row" },
                },
            });
        await AssertRejectionAsync(
            response,
            InvalidCode,
            InvalidMessage,
            openSaleId: openSaleId,
            auditAction: "buffet_only.confirm");
    }
}
