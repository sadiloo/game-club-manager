using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

/// <summary>
/// Registered only on <see cref="CatalogUpsertConcurrencyWebApplicationFactory"/> (test host).
/// Production hosts do not register this interceptor.
/// </summary>
public sealed class CatalogUpsertPauseInterceptor(CatalogUpsertConcurrencyWebApplicationFactory hostFactory) : DbCommandInterceptor
{
    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        TryPauseAfterCatalogForUpdate(command);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override async ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await TryPauseAfterCatalogForUpdateAsync(command, cancellationToken);
        return await base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override DbDataReader ReaderExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result)
    {
        TryPauseAfterCatalogForUpdate(command);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        await TryPauseAfterCatalogForUpdateAsync(command, cancellationToken);
        return await base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void TryPauseAfterCatalogForUpdate(DbCommand command)
        => TryPauseAfterCatalogForUpdateAsync(command, default).GetAwaiter().GetResult();

    private async Task TryPauseAfterCatalogForUpdateAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var gate = hostFactory.CatalogUpsertPauseGate;
        if (gate is null || !gate.Armed || !gate.MatchesCatalogForUpdate(command))
        {
            return;
        }

        gate.NotifyPauseEntered();
        await gate.WaitForReleaseAsync().WaitAsync(cancellationToken);
    }

}
