using System.Net.Http.Json;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using GameClub.Server.Tests.Ux019aVoidAsyncSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("catalog-upsert-concurrency")]
public sealed class S3bCatalogUpsertConcurrencyTests(CatalogUpsertConcurrencyWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    [Fact]
    public async Task catalog_concurrent_upserts_serialize_on_row_lock_without_lost_update()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var itemId = CatalogSeed.ChipsId;

        factory.CatalogUpsertPauseGate.Arm(itemId);

        try
        {
            var upsertA = manager.PutAsJsonAsync("/api/operator/catalog/items/" + itemId, new
            {
                categoryId = CatalogSeed.FoodCategoryId,
                name = "after-a",
                kind = "Stocked",
                unitPriceToman = 21_000,
                stockQuantity = 20,
                lowStockWarningThreshold = 2,
            });

            await factory.CatalogUpsertPauseGate.PauseEnteredTask.WaitAsync(TimeSpan.FromSeconds(15));

            var upsertB = manager.PutAsJsonAsync("/api/operator/catalog/items/" + itemId, new
            {
                categoryId = CatalogSeed.FoodCategoryId,
                name = "after-b",
                kind = "Stocked",
                unitPriceToman = 22_000,
                stockQuantity = 19,
                lowStockWarningThreshold = 2,
            });

            await Ux019aPgLockWait.WaitUntilUngrantedPeerLockWhileWorkPendingAsync(upsertB, factory.ConnectionString);
            Assert.False(upsertB.IsCompleted, "second upsert must not complete while first holds FOR UPDATE");
            Assert.True(
                await Ux019aPgLockWait.HasUngrantedPeerLockAsync(factory.ConnectionString),
                "pg_locks must show an ungranted peer lock while upsert B is pending");

            factory.CatalogUpsertPauseGate.Release();
            var responseA = await upsertA;
            var responseB = await upsertB;
            responseA.EnsureSuccessStatusCode();
            responseB.EnsureSuccessStatusCode();

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.CatalogItems.AsNoTracking().SingleAsync(i => i.Id == itemId);
            Assert.Equal("after-b", row.Name);
            Assert.Equal(22_000, row.UnitPriceToman);
            Assert.Equal(19, row.StockQuantity);
        }
        finally
        {
            factory.CatalogUpsertPauseGate.Release();
            factory.CatalogUpsertPauseGate.Disarm();
        }
    }

    [Fact]
    public async Task catalog_upsert_blocks_until_catalog_row_lock_released()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");

        await using var barrier = await CatalogItemRowLockBarrier.HoldAsync(factory.ConnectionString, CatalogSeed.ChipsId);
        var upsertTask = manager.PutAsJsonAsync("/api/operator/catalog/items/" + CatalogSeed.ChipsId, new
        {
            categoryId = CatalogSeed.FoodCategoryId,
            name = "چیپس",
            kind = "Stocked",
            unitPriceToman = 20_000,
            stockQuantity = 20,
            lowStockWarningThreshold = 2,
        });

        await Ux019aPgLockWait.WaitUntilLockWaiterAsync(factory.ConnectionString);
        Assert.False(upsertTask.IsCompleted, "upsert should wait on catalog row lock");

        await barrier.ReleaseAsync();
        var response = await upsertTask;
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task sale_line_add_preserves_stock_decrement_while_catalog_row_lock_held()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-CAT", 1);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-CAT", 1);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var chips = await db.CatalogItems.SingleAsync(i => i.Id == CatalogSeed.ChipsId);
            Assert.Equal(20, chips.StockQuantity);
        }

        await using var barrier = await CatalogItemRowLockBarrier.HoldAsync(factory.ConnectionString, CatalogSeed.ChipsId);
        var saleTask = op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/sale/lines", new { catalogItemId = CatalogSeed.ChipsId });

        await Ux019aPgLockWait.WaitUntilLockWaiterAsync(factory.ConnectionString);
        Assert.False(saleTask.IsCompleted, "sale should wait on catalog row lock");

        await barrier.ReleaseAsync();
        (await saleTask).EnsureSuccessStatusCode();

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stock = await verifyDb.CatalogItems.Where(i => i.Id == CatalogSeed.ChipsId).Select(i => i.StockQuantity).SingleAsync();
        Assert.Equal(19, stock);
    }
}
