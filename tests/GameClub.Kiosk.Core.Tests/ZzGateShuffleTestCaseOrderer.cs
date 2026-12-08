using System;
using System.Collections.Generic;
using System.Linq;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCaseOrderer(
    "GameClub.Kiosk.Core.Tests.ZzGateShuffleTestCaseOrderer",
    "GameClub.Kiosk.Core.Tests")]

namespace GameClub.Kiosk.Core.Tests;

/// <summary>When GATE_SHUFFLE_SEED is set, shuffles test case order deterministically (gate B7).</summary>
public sealed class ZzGateShuffleTestCaseOrderer : ITestCaseOrderer
{
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases)
        where TTestCase : ITestCase
    {
        var seedText = Environment.GetEnvironmentVariable("GATE_SHUFFLE_SEED");
        if (string.IsNullOrWhiteSpace(seedText) || !int.TryParse(seedText, out var seed))
        {
            return testCases;
        }

        var rng = new Random(seed);
        return testCases.OrderBy(_ => rng.Next()).ToList();
    }
}
