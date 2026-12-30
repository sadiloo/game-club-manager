namespace GameClub.Server.Services;

/// <summary>
/// Scoped ambient non-operator actor for in-scope sweep / machine-key closes.
/// Companion audits in shared services inherit this without changing those writers.
/// </summary>
public sealed class AuditActorContext
{
    public string? NonOperatorKind { get; private set; }

    public IDisposable BeginScope(string nonOperatorKind)
    {
        var previous = NonOperatorKind;
        NonOperatorKind = nonOperatorKind;
        return new Scope(this, previous);
    }

    private sealed class Scope(AuditActorContext owner, string? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            owner.NonOperatorKind = previous;
        }
    }
}
