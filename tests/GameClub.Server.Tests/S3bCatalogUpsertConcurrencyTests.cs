using System.Net.Http.Json;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using GameClub.Server.Tests.Ux019aVoidAsyncSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S3bCatalogUpsertConcurrencyTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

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

        await Task.Delay(200);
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

        await Task.Delay(200);
        Assert.False(saleTask.IsCompleted, "sale should wait on catalog row lock");

        await barrier.ReleaseAsync();
        (await saleTask).EnsureSuccessStatusCode();

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stock = await verifyDb.CatalogItems.Where(i => i.Id == CatalogSeed.ChipsId).Select(i => i.StockQuantity).SingleAsync();
        Assert.Equal(19, stock);
    }
}