using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class ShiftClosePreviewPendingC2cTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private async Task<HttpClient> ManagerAsync() => await factory.CreateOperatorClientAsync("manager", "1234");

    private async Task<HttpClient> OpAsync() => await factory.CreateOperatorClientAsync();

    private static async Task BillConsole110kSplitC2cAsync(
        GameClubWebApplicationFactory factory,
        HttpClient api,
        HttpClient op,
        Guid sessionId,
        long cashToman,
        IReadOnlyList<(long amount, string cardId, bool confirm)> c2cLines)
    {
        factory.Clock.SetTehran(2026, 12, 3, 14, 30);
        await api.PostAsync($"/api/sessions/{sessionId}/pause", null);
        factory.Clock.SetTehran(2026, 12, 3, 14, 50);
        await api.PostAsync($"/api/sessions/{sessionId}/resume", null);
        factory.Clock.SetTehran(2026, 12, 3, 15, 20);
        await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        var payments = new List<object> { new { method = "Cash", amountToman = cashToman } };
        foreach (var (amount, cardId, _) in c2cLines)
        {
            payments.Add(new { method = "CardToCard", amountToman = amount, destinationCardId = cardId, reference = $"r{amount}" });
        }

        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new { payments })).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (amount, cardId, confirm) in c2cLines)
        {
            var line = await db.PaymentLines.SingleAsync(p => p.AmountToman == amount && p.DestinationCardId == cardId);
            if (confirm)
            {
                (await op.PostAsync($"/api/operator/payments/{line.Id}/confirm", null)).EnsureSuccessStatusCode();
                db.ChangeTracker.Clear();
            }
        }
    }

    private static async Task<(HttpClient Op, HttpClient Manager)> FixtureEAsync(
        GameClubWebApplicationFactory factory,
        HttpClient api,
        bool shiftsOn)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.EnableShiftsAsync(manager, shiftsOn);
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.RegisterConsole(api, op, "PS5-SHF11", 1);
        if (shiftsOn)
        {
            await S3TestHelpers.OpenShiftAsync(op, 0);
        }

        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "PS5-SHF11", 1);
        await BillConsole110kSplitC2cAsync(
            factory,
            api,
            op,
            sessionId,
            50_000,
            [(40_000, "card-1", true), (20_000, "card-1", false)]);
        return (op, manager);
    }

    private static long SumPendingRows(JsonElement preview)
    {
        long sum = 0;
        foreach (var row in preview.GetProperty("pendingCardToCard").EnumerateArray())
        {
            sum += row.GetProperty("amountToman").GetInt64();
        }

        return sum;
    }

    [Fact]
    public async Task shf11_fixture_e_pending_c2c_not_in_destination_card_total()
    {
        var (op, _) = await FixtureEAsync(factory, _api, shiftsOn: true);
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Equal(50_000, preview.GetProperty("expected").GetProperty("cashExpected").GetInt64());
        Assert.Equal(40_000, preview.GetProperty("expected").GetProperty("cardToCardConfirmedExpected").GetInt64());
        Assert.Equal(20_000, preview.GetProperty("expected").GetProperty("cardToCardPending").GetInt64());
        var cards = preview.GetProperty("destinationCards").EnumerateArray().ToList();
        Assert.Single(cards);
        Assert.Equal("card-1", cards[0].GetProperty("destinationCardId").GetString());
        Assert.Equal(40_000, cards[0].GetProperty("totalToman").GetInt64());
        Assert.Single(preview.GetProperty("pendingCardToCard").EnumerateArray());
    }

    [Fact]
    public async Task shf11_working_day_mode_preview_excludes_pending()
    {
        var (op, _) = await FixtureEAsync(factory, _api, shiftsOn: false);
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        var cards = preview.GetProperty("destinationCards").EnumerateArray().ToList();
        Assert.Single(cards);
        Assert.Equal(40_000, cards[0].GetProperty("totalToman").GetInt64());
        Assert.Equal(20_000, preview.GetProperty("expected").GetProperty("cardToCardPending").GetInt64());
    }

    [Fact]
    public async Task shf11_close_with_pending_c2c_succeeds_and_line_stays_pending()
    {
        var (op, _) = await FixtureEAsync(factory, _api, shiftsOn: true);
        var close = await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 9, day = 13 },
            actualCashToman = 50_000L,
            actualCardReaderToman = 0L,
        });
        close.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pending = await db.PaymentLines.Where(p => p.Method == PaymentMethod.CardToCard && p.AmountToman == 20_000).SingleAsync();
        Assert.Equal(PaymentConfirmationStatus.Pending, pending.ConfirmationStatus);
    }

    [Fact]
    public async Task shf11_confirmed_c2c_is_included_in_destination_card_total()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterPc(_api, "PC-C", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-C", 1);
        factory.Clock.SetTehran(2026, 12, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 12, 3, 15, 0));
        await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 80_000L, destinationCardId = "card-1", reference = "x" } },
        })).EnsureSuccessStatusCode();
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            lineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{lineId}/confirm", null)).EnsureSuccessStatusCode();
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        var card = preview.GetProperty("destinationCards").EnumerateArray().Single();
        Assert.Equal(80_000, card.GetProperty("totalToman").GetInt64());
        Assert.Empty(preview.GetProperty("pendingCardToCard").EnumerateArray());
    }

    [Fact]
    public async Task shf11_settled_c2c_line_is_included_in_destination_card_total()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterPc(_api, "PC-S", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-S", 1);
        factory.Clock.SetTehran(2026, 12, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 12, 3, 15, 0));
        await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 80_000L, destinationCardId = "card-1", reference = "s" } },
        })).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var line = await db.PaymentLines.SingleAsync();
            line.ConfirmationStatus = PaymentConfirmationStatus.Settled;
            await db.SaveChangesAsync();
        }

        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Equal(80_000, preview.GetProperty("destinationCards").EnumerateArray().Single().GetProperty("totalToman").GetInt64());
    }

    [Fact]
    public async Task shf11_rejected_c2c_is_excluded_from_total_and_pending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterPc(_api, "PC-R", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-R", 1);
        factory.Clock.SetTehran(2026, 12, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 12, 3, 15, 0));
        await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 80_000L, destinationCardId = "card-1", reference = "rej" } },
        })).EnsureSuccessStatusCode();
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            lineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{lineId}/reject", null)).EnsureSuccessStatusCode();
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
        Assert.Empty(preview.GetProperty("pendingCardToCard").EnumerateArray());
        Assert.Equal(0, preview.GetProperty("expected").GetProperty("cardToCardPending").GetInt64());
    }

    [Fact]
    public async Task shf11_mixed_confirmed_pending_rejected_two_cards()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-2", new { label = "2" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-M", 1);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-M", 1);
        await BillConsole110kSplitC2cAsync(
            factory,
            _api,
            op,
            sessionId,
            10_000,
            [
                (40_000, "card-1", true),
                (30_000, "card-1", false),
                (20_000, "card-2", false),
                (10_000, "card-2", false),
            ]);
        long rejectId;
        using (var scope = factory.Services.CreateScope())
        {
            rejectId = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .PaymentLines.Where(p => p.Method == PaymentMethod.CardToCard && p.AmountToman == 10_000 && p.DestinationCardId == "card-2")
                .Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{rejectId}/reject", null)).EnsureSuccessStatusCode();
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        var cards = preview.GetProperty("destinationCards").EnumerateArray().ToList();
        Assert.Single(cards);
        Assert.Equal("card-1", cards[0].GetProperty("destinationCardId").GetString());
        Assert.Equal(40_000, cards[0].GetProperty("totalToman").GetInt64());
        Assert.Equal(50_000, SumPendingRows(preview));
        Assert.DoesNotContain(cards, c => c.GetProperty("destinationCardId").GetString() == "card-2");
    }

    [Fact]
    public async Task shf11_confirming_pending_moves_amount_into_total()
    {
        var (op, _) = await FixtureEAsync(factory, _api, shiftsOn: true);
        long pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            pendingId = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .PaymentLines.Where(p => p.AmountToman == 20_000).Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{pendingId}/confirm", null)).EnsureSuccessStatusCode();
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Equal(60_000, preview.GetProperty("destinationCards").EnumerateArray().Single().GetProperty("totalToman").GetInt64());
        Assert.Empty(preview.GetProperty("pendingCardToCard").EnumerateArray());
        Assert.Equal(0, preview.GetProperty("expected").GetProperty("cardToCardPending").GetInt64());
        Assert.Equal(60_000, preview.GetProperty("expected").GetProperty("cardToCardConfirmedExpected").GetInt64());
    }

    [Fact]
    public async Task shf11_confirmed_c2c_wallet_topup_is_included_in_destination_card_total()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var customer = (await op.PostAsJsonAsync("/api/operator/customers", new { name = "w", mobile = "09121112233" })).EnsureSuccessStatusCode();
        var customerId = (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up", new
        {
            method = "CardToCard",
            amountToman = 100_000L,
            destinationCardId = "card-1",
            commandId = Guid.NewGuid(),
        });
        long pendingWalletId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            pendingWalletId = await db.PendingWalletTopUps.Select(p => p.Id).SingleAsync();
            Assert.Equal(PendingWalletTopUpStatus.Pending, await db.PendingWalletTopUps.Select(p => p.Status).SingleAsync());
        }

        (await op.PostAsync($"/api/operator/members/wallet/pending/{pendingWalletId}/confirm", null)).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.PendingWalletTopUps.AnyAsync(p => p.Status == PendingWalletTopUpStatus.Pending));
        }

        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Equal(100_000, preview.GetProperty("destinationCards").EnumerateArray().Single().GetProperty("totalToman").GetInt64());
    }

    [Fact]
    public async Task shf11_void_invoice_c2c_is_excluded_from_cards_and_pending()
    {
        var (op, manager) = await FixtureEAsync(factory, _api, shiftsOn: true);
        long invoiceNumber;
        using (var scope = factory.Services.CreateScope())
        {
            invoiceNumber = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.Select(i => i.Number).SingleAsync();
        }

        await manager.PostAsJsonAsync($"/api/operator/invoices/{invoiceNumber}/void", new { reason = "test" });
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
        Assert.Empty(preview.GetProperty("pendingCardToCard").EnumerateArray());
    }

    [Fact]
    public async Task shf11_shifts_off_destination_cards_exclude_stamped_close_record()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, false);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-ST", 1);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-ST", 1);
        factory.Clock.SetTehran(2026, 12, 3, 15, 0);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 110_000L, destinationCardId = "card-1", reference = "st" } },
        })).EnsureSuccessStatusCode();
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            lineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{lineId}/confirm", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 9, day = 13 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
            discrepancyExplanation = "c2c",
        })).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inv = await db.Invoices.Include(i => i.PaymentLines).SingleAsync();
            Assert.NotNull(inv.CloseRecordId);
            factory.Clock.SetTehran(2026, 12, 4, 10, 0);
            inv.IssuedAtUtc = factory.Clock.UtcNow.UtcDateTime;
            await db.SaveChangesAsync();
        }

        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
    }

    [Fact]
    public async Task shf11_destination_cards_omit_net_zero_card_total()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-zero", new { label = "zero" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        var customerId = (await (await op.PostAsJsonAsync("/api/operator/customers", new { name = "z", mobile = "09123330003" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up", new
        {
            method = "Cash",
            amountToman = 1_000L,
            commandId = Guid.NewGuid(),
        });
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var openShiftId = await db.Shifts.Where(s => s.Status == ShiftStatus.Open).Select(s => s.Id).SingleAsync();
            var at = factory.Clock.UtcNow.UtcDateTime;
            db.WalletLedger.Add(new WalletLedgerEntryEntity
            {
                CustomerId = customerId,
                Kind = WalletLedgerKind.TopUpReal,
                Method = PaymentMethod.CardToCard,
                DestinationCardId = "card-zero",
                RealDeltaToman = 50_000,
                AtUtc = at,
                ShiftId = openShiftId,
            });
            db.WalletLedger.Add(new WalletLedgerEntryEntity
            {
                CustomerId = customerId,
                Kind = WalletLedgerKind.Correction,
                Method = PaymentMethod.CardToCard,
                DestinationCardId = "card-zero",
                RealDeltaToman = -50_000,
                AtUtc = at,
                GiftDeltaToman = 0,
                ShiftId = openShiftId,
                IsPostCloseAdjustment = false,
            });
            await db.SaveChangesAsync();
        }

        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.DoesNotContain(
            preview.GetProperty("destinationCards").EnumerateArray(),
            c => c.GetProperty("destinationCardId").GetString() == "card-zero");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
    }

    [Fact]
    public async Task shf11_destination_cards_omit_card_with_only_pending_c2c()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-z", new { label = "z" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-Z", 1);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-Z", 1);
        await BillConsole110kSplitC2cAsync(factory, _api, op, sessionId, 90_000, [(20_000, "card-z", false)]);
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
        Assert.Equal(20_000, preview.GetProperty("expected").GetProperty("cardToCardPending").GetInt64());
    }

    [Fact]
    public async Task shf11_destination_cards_sorted_by_card_id_ordinal()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-b", new { label = "b" });
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-a", new { label = "a" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterPc(_api, "PC-ORD-B", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var s1 = await S3TestHelpers.StartSession(_api, "PC-ORD-B", 1);
        factory.Clock.SetTehran(2026, 12, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, s1, S3TestHelpers.T(2026, 12, 3, 15, 0));
        await _api.PostAsync($"/api/sessions/{s1}/stop", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{s1}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 80_000L, destinationCardId = "card-b", reference = "b" } },
        })).EnsureSuccessStatusCode();
        long lineB;
        using (var scope = factory.Services.CreateScope())
        {
            lineB = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .PaymentLines.Where(p => p.DestinationCardId == "card-b").Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{lineB}/confirm", null)).EnsureSuccessStatusCode();
        await S3TestHelpers.RegisterPc(_api, "PC-ORD-A", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 12, 3, 16, 0);
        var s2 = await S3TestHelpers.StartSession(_api, "PC-ORD-A", 1);
        factory.Clock.SetTehran(2026, 12, 3, 17, 0);
        await S3TestHelpers.CheckpointAsync(_api, s2, S3TestHelpers.T(2026, 12, 3, 17, 0));
        await _api.PostAsync($"/api/sessions/{s2}/stop", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{s2}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 80_000L, destinationCardId = "card-a", reference = "a" } },
        })).EnsureSuccessStatusCode();
        long lineA;
        using (var scope = factory.Services.CreateScope())
        {
            lineA = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .PaymentLines.Where(p => p.DestinationCardId == "card-a").Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{lineA}/confirm", null)).EnsureSuccessStatusCode();
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        var ids = preview.GetProperty("destinationCards").EnumerateArray().Select(c => c.GetProperty("destinationCardId").GetString()).ToList();
        Assert.Equal(["card-a", "card-b"], ids);
    }

    [Fact]
    public async Task shf11_x2c_wallet_c2c_from_prior_shift_not_in_destination_cards()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        var customerId = (await (await op.PostAsJsonAsync("/api/operator/customers", new { name = "w", mobile = "09123330001" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up", new
        {
            method = "CardToCard",
            amountToman = 50_000L,
            destinationCardId = "card-1",
            commandId = Guid.NewGuid(),
        });
        long pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            pendingId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PendingWalletTopUps.Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/members/wallet/pending/{pendingId}/confirm", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 9, day = 13 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        })).EnsureSuccessStatusCode();
        await S3TestHelpers.OpenShiftAsync(op, 0);
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
    }

    [Fact]
    public async Task shf11_x5_invoice_c2c_from_prior_shift_not_in_destination_cards()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.RegisterPc(_api, "PC-X5", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        factory.Clock.SetTehran(2026, 12, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-X5", 1);
        factory.Clock.SetTehran(2026, 12, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 12, 3, 15, 0));
        await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", new
        {
            payments = new[] { new { method = "CardToCard", amountToman = 80_000L, destinationCardId = "card-1", reference = "x5" } },
        })).EnsureSuccessStatusCode();
        long lineId;
        using (var scope = factory.Services.CreateScope())
        {
            lineId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.Select(p => p.Id).SingleAsync();
        }

        (await op.PostAsync($"/api/operator/payments/{lineId}/confirm", null)).EnsureSuccessStatusCode();
        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 9, day = 13 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        })).EnsureSuccessStatusCode();
        await S3TestHelpers.OpenShiftAsync(op, 0);
        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
    }

    [Fact]
    public async Task shf11_x3_post_close_wallet_ledger_c2c_excluded_from_destination_cards()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await ManagerAsync();
        var op = await OpAsync();
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-1", new { label = "1" });
        await S3TestHelpers.EnableShiftsAsync(manager, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        var customerId = (await (await op.PostAsJsonAsync("/api/operator/customers", new { name = "p", mobile = "09123330002" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up", new
        {
            method = "Cash",
            amountToman = 1_000L,
            commandId = Guid.NewGuid(),
        });
        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 9, day = 13 },
            actualCashToman = 1_000L,
            actualCardReaderToman = 0L,
        })).EnsureSuccessStatusCode();
        await S3TestHelpers.OpenShiftAsync(op, 0);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var openShiftId = await db.Shifts.Where(s => s.Status == ShiftStatus.Open).Select(s => s.Id).SingleAsync();
            db.WalletLedger.Add(new WalletLedgerEntryEntity
            {
                CustomerId = customerId,
                Kind = WalletLedgerKind.Correction,
                Method = PaymentMethod.CardToCard,
                DestinationCardId = "card-1",
                RealDeltaToman = 200_000,
                AtUtc = factory.Clock.UtcNow.UtcDateTime,
                IsPostCloseAdjustment = true,
                ShiftId = openShiftId,
            });
            await db.SaveChangesAsync();
        }

        var preview = await op.GetFromJsonAsync<JsonElement>("/api/operator/shift/close/preview");
        Assert.Empty(preview.GetProperty("destinationCards").EnumerateArray());
    }
}
