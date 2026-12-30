namespace GameClub.Server.Tests;

/// <summary>Dedicated Postgres DB for S51-K3 FU-2 grid fence HTTP tests (gameclub_test_ prefix).</summary>
internal sealed class OperatorGridFenceTestDatabase : GameClubPrefixedTestDatabase
{
    public OperatorGridFenceTestDatabase() : base("gameclub_test_gridfence_")
    {
    }
}

public sealed class OperatorGridFenceWebApplicationFactory : GameClubWebApplicationFactory
{
    private readonly OperatorGridFenceTestDatabase _database = new();

    public OperatorGridFenceWebApplicationFactory()
    {
        _database.EnsureInitialized();
    }

    protected override string? DedicatedConnectionString => _database.ConnectionString;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _database.Dispose();
        }

        base.Dispose(disposing);
    }
}

[CollectionDefinition("operator-grid-fence", DisableParallelization = true)]
public sealed class OperatorGridFenceCollection : ICollectionFixture<OperatorGridFenceWebApplicationFactory>;
