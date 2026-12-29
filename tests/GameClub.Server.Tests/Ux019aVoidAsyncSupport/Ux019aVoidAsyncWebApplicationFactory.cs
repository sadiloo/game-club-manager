using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

[CollectionDefinition("ux019a-voidasync", DisableParallelization = true)]
public sealed class Ux019aVoidAsyncCollection : ICollectionFixture<Ux019aVoidAsyncWebApplicationFactory>;

public sealed class Ux019aVoidAsyncWebApplicationFactory : GameClubWebApplicationFactory
{
    public VoidInvoiceLockPauseGate VoidInvoiceLockPauseGate { get; } = new();

    public Ux019aSaveChangesFaultGate SaveChangesFaultGate { get; } = new();

    internal VoidInvoiceLockPauseInterceptor LockPauseInterceptor { get; } = null!;

    internal Ux019aSaveChangesFaultInterceptor SaveChangesFaultInterceptor { get; } = null!;

    public Ux019aVoidAsyncWebApplicationFactory()
    {
        LockPauseInterceptor = new VoidInvoiceLockPauseInterceptor(this);
        SaveChangesFaultInterceptor = new Ux019aSaveChangesFaultInterceptor(this);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(LockPauseInterceptor);
            services.AddSingleton(SaveChangesFaultInterceptor);
            services.TryAddEnumerable(
                ServiceDescriptor.Singleton<IDbContextOptionsConfiguration<AppDbContext>, Ux019aVoidAsyncDbContextOptions>());
        });
    }

    private sealed class Ux019aVoidAsyncDbContextOptions(
        VoidInvoiceLockPauseInterceptor lockPause,
        Ux019aSaveChangesFaultInterceptor saveFault) : IDbContextOptionsConfiguration<AppDbContext>
    {
        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.AddInterceptors(lockPause, saveFault);
    }
}
