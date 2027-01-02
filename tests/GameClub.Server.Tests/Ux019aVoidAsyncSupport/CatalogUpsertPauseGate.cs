using System.Data.Common;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

/// <summary>Test-only gate: pauses the server ORM after catalog row <c>FOR UPDATE</c> during upsert.</summary>
public sealed class CatalogUpsertPauseGate
{
    private readonly object _sync = new();
    private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _pauseEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool Armed { get; private set; }

    public string? CatalogItemId { get; private set; }

    public Task PauseEnteredTask
    {
        get
        {
            lock (_sync)
            {
                return _pauseEntered.Task;
            }
        }
    }

    public void Arm(string catalogItemId)
    {
        lock (_sync)
        {
            CatalogItemId = catalogItemId;
            Armed = true;
            _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pauseEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public void Disarm()
    {
        lock (_sync)
        {
            Armed = false;
            CatalogItemId = null;
        }
    }

    public void NotifyPauseEntered() => _pauseEntered.TrySetResult();

    public void Release() => _release.TrySetResult();

    public Task WaitForReleaseAsync() => _release.Task;

    public bool MatchesCatalogForUpdate(DbCommand command)
    {
        if (!Armed || CatalogItemId is null)
        {
            return false;
        }

        if (!command.CommandText.Contains("catalog_items", StringComparison.OrdinalIgnoreCase)
            || !command.CommandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (DbParameter p in command.Parameters)
        {
            if (p.Value is string s && string.Equals(s, CatalogItemId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return command.CommandText.Contains(CatalogItemId, StringComparison.Ordinal);
    }
}
