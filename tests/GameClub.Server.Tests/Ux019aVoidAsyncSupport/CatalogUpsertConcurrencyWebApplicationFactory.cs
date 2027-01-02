using GameClub.Server.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

[CollectionDefinition("catalog-upsert-concurrency", DisableParallelization = true)]
public sealed class CatalogUpsertConcurrencyCollection : ICollectionFixture<CatalogUpsertConcurrencyWebApplicationFactory>;

public sealed class CatalogUpsertConcurrencyWebApplicationFactory : GameClubWebApplicationFactory
{
    public CatalogUpsertPauseGate CatalogUpsertPauseGate { get; } = new();

    internal CatalogUpsertPauseInterceptor CatalogUpsertPauseInterceptor { get; } = null!;

    public CatalogUpsertConcurrencyWebApplicationFactory()
    {
        CatalogUpsertPauseInterceptor = new CatalogUpsertPauseInterceptor(this);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(CatalogUpsertPauseInterceptor);
            services.TryAddEnumerable(
                ServiceDescriptor.Singleton<IDbContextOptionsConfiguration<AppDbContext>, CatalogUpsertDbContextOptions>());
        });
    }

    private sealed class CatalogUpsertDbContextOptions(CatalogUpsertPauseInterceptor pause) : IDbContextOptionsConfiguration<AppDbContext>
    {
        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.AddInterceptors(pause);
    }
}
