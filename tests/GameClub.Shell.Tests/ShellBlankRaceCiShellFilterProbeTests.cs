using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceCiShellFilterProbeTests
{
    private const string ProofTestNeedle = "shell_blank_race_ci_proof_primary_assert_with_archive_note";

    [Fact]
    public void ci_shell_integration_filter_metadata_probe()
    {
        var repoRoot = FindRepoRoot();
        var filter = ReadCiShellExecutionFilterFromScript(repoRoot);
        var dualCategoryTraits = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Category"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WindowsShell", "ShellBlankRaceCiProof" },
        };
        Assert.False(
            MatchesXunitCategoryFilter(dualCategoryTraits, filter),
            $"ci-shell filter must exclude ShellBlankRaceCiProof when WindowsShell is present; filter={filter}");

        var integrationDll = Path.Combine(
            repoRoot,
            "tests/GameClub.Shell.Windows.IntegrationTests/bin/Release/net48/GameClub.Shell.Windows.IntegrationTests.dll");
        Assert.True(File.Exists(integrationDll), $"missing built integration dll (build net48 first): {integrationDll}");

        var matched = DiscoverTestsMatchingFilter(integrationDll, filter);
        Assert.NotEmpty(matched);

        var proofHits = matched.Where(n => n.Contains(ProofTestNeedle, StringComparison.Ordinal)).ToList();
        Assert.Empty(proofHits);

        Console.WriteLine($"CI-SHELL-FILTER-PROBE PASS filter={filter} matched={matched.Count}");
    }

    internal static string ReadCiShellExecutionFilterFromScript(string repoRoot)
    {
        var path = Path.Combine(repoRoot, "scripts/windows/ci-shell-integration-filter.ps1");
        var startInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "pwsh",
            ArgumentList = { "-NoProfile", "-Command", $". '{path.Replace("'", "''")}'; Get-CiShellIntegrationTestFilterForExecution" },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var proc = System.Diagnostics.Process.Start(startInfo)
            ?? throw new InvalidOperationException("failed to start pwsh for execution filter");
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        Assert.True(proc.ExitCode == 0, $"Get-CiShellIntegrationTestFilterForExecution failed: {stderr}");
        var filter = stdout.Trim();
        Assert.False(string.IsNullOrWhiteSpace(filter), "execution filter was empty");
        return filter;
    }

    internal static List<string> DiscoverTestsMatchingFilter(string integrationDll, string filter)
    {
        var resolverPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            typeof(object).Assembly.Location,
            typeof(FactAttribute).Assembly.Location,
            integrationDll,
        };

        var ref48Dir = Path.Combine(AppContext.BaseDirectory, "ref", "net48");
        if (Directory.Exists(ref48Dir))
        {
            foreach (var path in Directory.EnumerateFiles(ref48Dir, "*.dll"))
            {
                resolverPaths.Add(path);
            }
        }
        else
        {
            var nugetRoot = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
            var ref48 = Path.Combine(nugetRoot, "microsoft.netframework.referenceassemblies.net48", "1.0.3", "build", ".NETFramework", "v4.8");
            if (Directory.Exists(ref48))
            {
                foreach (var path in Directory.EnumerateFiles(ref48, "*.dll"))
                {
                    resolverPaths.Add(path);
                }
            }
        }

        using var context = new MetadataLoadContext(new PathAssemblyResolver(resolverPaths), "mscorlib");
        var asm = context.LoadFromAssemblyPath(integrationDll);
        var matched = new List<string>();

        foreach (var type in asm.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface)
            {
                continue;
            }

            var classTraits = ReadTraits(type);
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (method.GetCustomAttributesData().All(a => a.AttributeType.Name is not ("FactAttribute" or "TheoryAttribute")))
                {
                    continue;
                }

                var methodTraits = ReadTraits(method);
                var merged = MergeTraits(classTraits, methodTraits);
                if (!MatchesXunitCategoryFilter(merged, filter))
                {
                    continue;
                }

                matched.Add($"{type.FullName}.{method.Name}");
            }
        }

        return matched;
    }

    private static Dictionary<string, HashSet<string>> ReadTraits(MemberInfo member)
    {
        var map = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var data in member.GetCustomAttributesData())
        {
            if (data.AttributeType.Name != "TraitAttribute" || data.ConstructorArguments.Count < 2)
            {
                continue;
            }

            var key = data.ConstructorArguments[0].Value as string;
            var val = data.ConstructorArguments[1].Value as string;
            if (string.IsNullOrWhiteSpace(key) || val is null)
            {
                continue;
            }

            if (!map.TryGetValue(key, out var set))
            {
                set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                map[key] = set;
            }

            set.Add(val);
        }

        return map;
    }

    private static Dictionary<string, HashSet<string>> MergeTraits(
        Dictionary<string, HashSet<string>> classTraits,
        Dictionary<string, HashSet<string>> methodTraits)
    {
        var merged = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in classTraits)
        {
            merged[key] = new HashSet<string>(values, StringComparer.OrdinalIgnoreCase);
        }

        foreach (var (key, values) in methodTraits)
        {
            if (!merged.TryGetValue(key, out var set))
            {
                set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                merged[key] = set;
            }

            foreach (var v in values)
            {
                set.Add(v);
            }
        }

        return merged;
    }

    private static bool MatchesXunitCategoryFilter(Dictionary<string, HashSet<string>> traits, string filter)
    {
        foreach (var clause in filter.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (clause.StartsWith("Category!=", StringComparison.Ordinal))
            {
                var excluded = clause["Category!=".Length..];
                if (traits.TryGetValue("Category", out var cats) && cats.Contains(excluded))
                {
                    return false;
                }

                continue;
            }

            var eq = clause.IndexOf('=', StringComparison.Ordinal);
            if (eq < 1)
            {
                throw new InvalidOperationException($"unsupported filter clause: {clause}");
            }

            var key = clause[..eq];
            var val = clause[(eq + 1)..];
            if (!traits.TryGetValue(key, out var values) || !values.Contains(val))
            {
                return false;
            }
        }

        return true;
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 12 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir, "GameClub.slnx")) || Directory.Exists(Path.Combine(dir, ".git")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException("repo root not found from test base directory");
    }
}
