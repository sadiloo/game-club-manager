using System.Collections.Concurrent;

namespace GameClub.Server.Operator;

public sealed class OperatorSessionRevocationStore
{
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _revoked = new();

    public void Revoke(Guid jti, DateTimeOffset exp)
    {
        _revoked[jti] = exp;
    }

    public bool IsRevoked(Guid jti, DateTimeOffset now)
    {
        Prune(now);
        return _revoked.TryGetValue(jti, out var exp) && now < exp;
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var pair in _revoked)
        {
            if (pair.Value <= now)
            {
                _revoked.TryRemove(pair.Key, out _);
            }
        }
    }
}
