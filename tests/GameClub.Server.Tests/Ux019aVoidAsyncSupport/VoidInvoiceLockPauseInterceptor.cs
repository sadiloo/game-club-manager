using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

public sealed class VoidInvoiceLockPauseGate
{
    private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool PauseBeforeInvoiceForUpdate { get; set; }

    public void Arm()
    {
        PauseBeforeInvoiceForUpdate = true;
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Release() => _release.TrySetResult();

    public Task WaitForReleaseAsync() => _release.Task;
}

public sealed class VoidInvoiceLockPauseInterceptor(Ux019aVoidAsyncWebApplicationFactory hostFactory) : DbCommandInterceptor
{
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        TryPause(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await TryPauseAsync(command, cancellationToken);
        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void TryPause(DbCommand command)
        => TryPauseAsync(command, default).GetAwaiter().GetResult();

    private async Task TryPauseAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var gate = hostFactory.VoidInvoiceLockPauseGate;
        if (gate is null || !gate.PauseBeforeInvoiceForUpdate)
        {
            return;
        }

        if (!IsInvoiceForUpdate(command.CommandText))
        {
            return;
        }

        await gate.WaitForReleaseAsync().WaitAsync(cancellationToken);
    }

    private static bool IsInvoiceForUpdate(string commandText)
        => commandText.Contains("invoices", StringComparison.OrdinalIgnoreCase)
           && commandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
}
