using Xunit;

namespace GameClub.Shell.Tests;

/// <summary>Generates vstest-single-fail.trx when run with --filter (intentional failure).</summary>
public sealed class ShellBlankRaceTrxFixtureGeneratorTests
{
    [Fact(Skip = "fixture vstest-single-fail.trx is committed; run locally without Skip to regenerate")]
    public void shell_blank_race_trx_intentional_fail_fixture_source()
    {
        Assert.Fail("SHELL-BLANK-RACE-FIXTURE-FAIL");
    }
}

