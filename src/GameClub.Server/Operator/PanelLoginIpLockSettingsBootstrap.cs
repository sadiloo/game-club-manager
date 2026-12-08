namespace GameClub.Server.Operator;

/// <summary>Loads persisted client-IP lock thresholds into the in-memory policy on startup.</summary>
public sealed class PanelLoginIpLockSettingsBootstrap(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        await scope.ServiceProvider
            .GetRequiredService<PanelLoginIpLockSettingsService>()
            .EnsureLoadedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
