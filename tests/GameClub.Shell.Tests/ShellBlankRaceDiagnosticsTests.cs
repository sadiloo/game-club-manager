using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GameClub.Shell.Shell;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceDiagnosticsTests
{
    private readonly ITestOutputHelper _output;

    public ShellBlankRaceDiagnosticsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private void WriteMarker(string message)
    {
        Console.WriteLine(message);
        _output.WriteLine(message);
    }

    [Fact]
    public void shell_blank_race_diagnostics_static_members_match_allow_list()
    {
        // Allow-list: any extra static member fails without naming a removed hook.
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "Enabled",
            "CreateDefault",
            "LogNavigationStarting",
            "LogNavigationCompleted",
            "LogPresentOffline",
            "LogPanelNavTimeout",
        };

        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var names = typeof(ShellBlankRaceDiagnostics)
            .GetMembers(flags)
            .Where(m => m.MemberType is MemberTypes.Method or MemberTypes.Property)
            .Select(m => m.Name)
            .Where(n => !n.StartsWith("get_", StringComparison.Ordinal)
                && !n.StartsWith("set_", StringComparison.Ordinal)
                && !n.StartsWith("<", StringComparison.Ordinal)
                && n != ".cctor")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        foreach (var name in names)
        {
            Assert.True(allowed.Contains(name), $"unexpected static member: {name}");
        }

        foreach (var name in allowed)
        {
            Assert.Contains(name, names);
        }
    }

    [Fact]
    public void shell_blank_race_diagnostics_exposes_create_default_factory()
    {
        var method = typeof(ShellBlankRaceDiagnostics).GetMethod(
            "CreateDefault",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(method);
    }

    [Fact]
    public void shell_blank_race_diagnostics_default_is_built_through_create_default()
    {
        // Enforce production Default field initializer calls CreateDefault (kills G-M6b).
        // No test-only production member: assert on source of the production type.
        var relative = Path.Combine("src", "GameClub.Shell", "Shell", "ShellBlankRaceDiagnostics.cs");
        string? path = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                path = candidate;
                break;
            }
        }

        Assert.True(path is not null, $"missing production source {relative}");
        var text = File.ReadAllText(path!);
        Assert.Contains(
            "private static readonly ShellBlankRaceTrace Default = CreateDefault();",
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "private static readonly ShellBlankRaceTrace Default = new(",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void shell_blank_race_diagnostics_default_structure_only_through_create_default()
    {
        // Structural / IL check: Default is built only via CreateDefault (insensitive to comments/formatting).
        var diagnosticsType = typeof(ShellBlankRaceDiagnostics);
        var traceType = typeof(ShellBlankRaceTrace);
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var defaultField = diagnosticsType.GetField("Default", flags);
        Assert.True(
            defaultField is not null,
            "Default field must exist");
        // Compile-time guaranteed (CS0708): a static class cannot declare instance fields,
        // so Default.IsStatic cannot be false in any compilable mutant of this type.
        Assert.True(
            defaultField!.IsStatic,
            "Default must be a static field");
        Assert.True(
            defaultField.IsInitOnly,
            "Default must be a static readonly field");
        Assert.True(
            defaultField.FieldType == traceType,
            "Default field type must be ShellBlankRaceTrace");
        // Compile-time guaranteed (CS0102): a field and a property cannot share the name Default,
        // so GetProperty("Default") cannot succeed while GetField("Default") also succeeds.
        Assert.True(
            diagnosticsType.GetProperty("Default", flags) is null,
            "Default must not be a property");

        var createDefault = diagnosticsType.GetMethod("CreateDefault", flags);
        Assert.True(
            createDefault is not null,
            "CreateDefault factory must exist");

        var typeInitializer = diagnosticsType.TypeInitializer;
        Assert.True(
            typeInitializer is not null,
            "type initializer must initialize Default");

        var module = diagnosticsType.Module;
        var cctorStores = CountFieldOps(typeInitializer!, module, defaultField, OpCodes.Stsfld).ToArray();
        Assert.True(
            cctorStores.Length == 1,
            "Default must have exactly one initializing store in the type initializer");
        Assert.True(
            !CountFieldOps(typeInitializer!, module, defaultField, OpCodes.Ldsflda).Any(),
            "Default field-address must not be loaded in the type initializer");
        Assert.True(
            CountMethodCalls(typeInitializer!, module, createDefault!).Any(),
            "type initializer must call CreateDefault");
        Assert.True(
            !CountTraceConstructions(typeInitializer!, module, traceType).Any(),
            $"ShellBlankRaceTrace constructed outside CreateDefault in {typeInitializer!.Name}");

        Assert.True(
            CountTraceConstructions(createDefault!, module, traceType).Any(),
            "CreateDefault must construct ShellBlankRaceTrace");

        foreach (var method in EnumerateMethodsWithIl(diagnosticsType))
        {
            if (ReferenceEquals(method, typeInitializer))
            {
                continue;
            }

            var outsideStores = CountFieldOps(method, module, defaultField, OpCodes.Stsfld)
                .Concat(CountFieldOps(method, module, defaultField, OpCodes.Ldsflda))
                .ToArray();
            Assert.True(
                outsideStores.Length == 0,
                $"Default stored outside the type initializer in {DescribeMember(method)}");

            if (ReferenceEquals(method, createDefault))
            {
                continue;
            }

            var outsideNew = CountTraceConstructions(method, module, traceType).ToArray();
            Assert.True(
                outsideNew.Length == 0,
                $"ShellBlankRaceTrace constructed outside CreateDefault in {DescribeMember(method)}");
        }
    }

    [Fact]
    public void shell_blank_race_diagnostics_default_structure_exact_il_sequence()
    {
        WriteMarker("SB_R5_IL_BODY_START");

        var diagnosticsType = typeof(ShellBlankRaceDiagnostics);
        var assembly = diagnosticsType.Assembly;
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var defaultField = diagnosticsType.GetField("Default", flags);
        Assert.True(
            defaultField is not null,
            "exact-IL: Default field must exist");
        var createDefault = diagnosticsType.GetMethod("CreateDefault", flags);
        Assert.True(
            createDefault is not null,
            "exact-IL: CreateDefault factory must exist");

        var typeInitializer = diagnosticsType.TypeInitializer;
        Assert.True(
            typeInitializer is not null,
            "exact-IL: type initializer must exist");

        var module = diagnosticsType.Module;
        var cctorInsns = ReadIlInstructions(typeInitializer!).ToArray();
        var cctorStores = new List<(int Index, IlInsn Insn)>();
        for (var i = 0; i < cctorInsns.Length; i++)
        {
            var insn = cctorInsns[i];
            if (insn.Op != OpCodes.Stsfld || insn.InlineToken is null)
            {
                continue;
            }

            FieldInfo? resolved;
            try
            {
                resolved = module.ResolveField(insn.InlineToken.Value);
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (resolved is not null && resolved.MetadataToken == defaultField!.MetadataToken)
            {
                cctorStores.Add((i, insn));
            }
        }

        Assert.True(
            cctorStores.Count == 1,
            "exact-IL: Default must have exactly one stsfld in the type initializer");
        var (storeIndex, storeInsn) = cctorStores[0];
        Assert.True(
            storeIndex > 0,
            "exact-IL: Default store must have a preceding instruction");
        var prev = cctorInsns[storeIndex - 1];
        var prevOperandName = DescribeCallOperand(module, prev);
        WriteMarker(
            $"SB_R5_IL_FOUND_STORE offset={storeInsn.Offset} prev={prev.Op.Name ?? prev.Op.ToString()} operand={prevOperandName}");

        Assert.True(
            prev.Op == OpCodes.Call,
            "Default store must be immediately preceded by call CreateDefault");
        Assert.True(
            prev.InlineToken is not null,
            "exact-IL: preceding call must carry a method token");
        MethodBase? prevResolved;
        try
        {
            prevResolved = module.ResolveMethod(prev.InlineToken!.Value);
        }
        catch (ArgumentException ex)
        {
            Assert.Fail($"exact-IL: failed to resolve preceding call token: {ex.Message}");
            return;
        }

        Assert.True(
            prevResolved is not null
                && prevResolved.MetadataToken == createDefault!.MetadataToken,
            "Default store must be immediately preceded by call CreateDefault");

        foreach (var insn in cctorInsns)
        {
            if (insn.Op == OpCodes.Ldsflda || insn.Op == OpCodes.Ldflda)
            {
                if (insn.InlineToken is null)
                {
                    continue;
                }

                FieldInfo? resolved;
                try
                {
                    resolved = module.ResolveField(insn.InlineToken.Value);
                }
                catch (ArgumentException)
                {
                    continue;
                }

                Assert.True(
                    resolved is null || resolved.MetadataToken != defaultField!.MetadataToken,
                    "Default field-address must not be loaded in the type initializer");
            }
        }

        foreach (var target in EnumerateBranchTargets(cctorInsns))
        {
            Assert.True(
                target != storeInsn.Offset,
                "Default store is a branch target in the type initializer");
        }

        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            var loader = string.Join("; ", ex.LoaderExceptions.Select(e => e?.Message ?? "null"));
            Assert.Fail($"exact-IL: Assembly.GetTypes failed with ReflectionTypeLoadException: {loader}");
            return;
        }

        var scannedMethods = 0;
        var foreignStores = new List<string>();
        foreach (var type in types)
        {
            foreach (var method in EnumerateMethodsWithIl(type))
            {
                scannedMethods++;
                var isAllowedStore =
                    ReferenceEquals(method, typeInitializer)
                    || (method.DeclaringType == diagnosticsType && method.Name == ".cctor");
                foreach (var insn in ReadIlInstructions(method))
                {
                    if (insn.Op != OpCodes.Stsfld || insn.InlineToken is null)
                    {
                        continue;
                    }

                    FieldInfo? resolved;
                    try
                    {
                        resolved = module.ResolveField(insn.InlineToken.Value);
                    }
                    catch (ArgumentException)
                    {
                        continue;
                    }

                    if (resolved is null || resolved.MetadataToken != defaultField!.MetadataToken)
                    {
                        continue;
                    }

                    if (isAllowedStore && insn.Offset == storeInsn.Offset && ReferenceEquals(method, typeInitializer))
                    {
                        continue;
                    }

                    foreignStores.Add($"{DescribeMember(method)}@{insn.Offset}");
                }
            }
        }

        WriteMarker($"SB_R5_IL_SCANNED methods={scannedMethods} types={types.Length}");
        Assert.True(
            scannedMethods > 0,
            "exact-IL: assembly method scan must visit a non-zero number of methods");
        Assert.True(
            types.Length > 0,
            "exact-IL: assembly type scan must visit a non-zero number of types");
        Assert.True(
            foreignStores.Count == 0,
            foreignStores.Count == 0
                ? "exact-IL: no foreign Default stores"
                : $"Default stored outside the type initializer in {foreignStores[0]}");

        WriteMarker("SB_R5_IL_BEFORE_ASSERTS");
        Assert.True(
            cctorStores.Count == 1
                && prev.Op == OpCodes.Call
                && prevResolved is not null
                && prevResolved.MetadataToken == createDefault!.MetadataToken
                && scannedMethods > 0,
            "exact-IL: non-vacuous — found Default field, single store, CreateDefault call, preceding insn, and scanned methods");
    }

    private static string DescribeCallOperand(Module module, IlInsn insn)
    {
        if (insn.InlineToken is null)
        {
            return insn.Op.Name ?? insn.Op.ToString() ?? "unknown";
        }

        try
        {
            var resolved = module.ResolveMethod(insn.InlineToken.Value);
            return resolved?.Name ?? $"token:{insn.InlineToken.Value}";
        }
        catch (ArgumentException)
        {
            return $"token:{insn.InlineToken.Value}";
        }
    }

    private static IEnumerable<int> EnumerateBranchTargets(IReadOnlyList<IlInsn> insns)
    {
        foreach (var insn in insns)
        {
            if (insn.BranchTarget is int single)
            {
                yield return single;
            }

            if (insn.SwitchTargets is null)
            {
                continue;
            }

            foreach (var t in insn.SwitchTargets)
            {
                yield return t;
            }
        }
    }

    private sealed class IlInsn
    {
        public int Offset { get; init; }
        public OpCode Op { get; init; }
        public int? InlineToken { get; init; }
        public int? BranchTarget { get; init; }
        public int[]? SwitchTargets { get; init; }
    }

    private static IEnumerable<IlInsn> ReadIlInstructions(MethodBase method)
    {
        var body = method.GetMethodBody();
        if (body is null)
        {
            yield break;
        }

        var il = body.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        for (var i = 0; i < il.Length;)
        {
            var offset = i;
            var op = ReadOpCode(il, ref i);
            int? token = null;
            int? branch = null;
            int[]? switches = null;
            switch (op.OperandType)
            {
                case OperandType.InlineMethod:
                case OperandType.InlineField:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.InlineSig:
                    token = BitConverter.ToInt32(il, i);
                    i += 4;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    i += 8;
                    break;
                case OperandType.InlineSwitch:
                {
                    var count = BitConverter.ToInt32(il, i);
                    i += 4;
                    var baseOffset = i + (4 * count);
                    switches = new int[count];
                    for (var s = 0; s < count; s++)
                    {
                        var delta = BitConverter.ToInt32(il, i);
                        i += 4;
                        switches[s] = baseOffset + delta;
                    }

                    break;
                }
                case OperandType.InlineBrTarget:
                {
                    var delta = BitConverter.ToInt32(il, i);
                    i += 4;
                    branch = i + delta;
                    break;
                }
                case OperandType.ShortInlineBrTarget:
                {
                    var delta = (sbyte)il[i];
                    i += 1;
                    branch = i + delta;
                    break;
                }
                case OperandType.InlineI:
                case OperandType.InlineString:
                case OperandType.ShortInlineR:
                    i += 4;
                    break;
                case OperandType.InlineVar:
                    i += 2;
                    break;
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    i += 1;
                    break;
                case OperandType.InlineNone:
                    break;
                default:
                    throw new InvalidOperationException($"unhandled operand type {op.OperandType} for {op}");
            }

            // leave / leave.s also use InlineBrTarget / ShortInlineBrTarget and are covered via BranchTarget.
            yield return new IlInsn
            {
                Offset = offset,
                Op = op,
                InlineToken = token,
                BranchTarget = branch,
                SwitchTargets = switches,
            };
        }
    }

    private static string DescribeMember(MethodBase method)
        => method.DeclaringType is null
            ? method.Name
            : $"{method.DeclaringType.Name}.{method.Name}";

    private static IEnumerable<MethodBase> EnumerateMethodsWithIl(Type type)
    {
        const BindingFlags all =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(all).Cast<MethodBase>()
                     .Concat(type.GetConstructors(all))
                     .Append(type.TypeInitializer)
                     .Where(m => m is not null)!)
        {
            if (method!.GetMethodBody() is not null)
            {
                yield return method;
            }
        }

        foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            foreach (var method in EnumerateMethodsWithIl(nested))
            {
                yield return method;
            }
        }
    }

    private static IEnumerable<int> CountFieldOps(MethodBase method, Module module, FieldInfo field, OpCode wanted)
    {
        foreach (var (op, token) in ReadInlineTokens(method))
        {
            if (op != wanted)
            {
                continue;
            }

            FieldInfo? resolved;
            try
            {
                resolved = module.ResolveField(token);
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (resolved is not null && resolved.MetadataToken == field.MetadataToken)
            {
                yield return token;
            }
        }
    }

    private static IEnumerable<int> CountMethodCalls(MethodBase method, Module module, MethodInfo target)
    {
        foreach (var (op, token) in ReadInlineTokens(method))
        {
            if (op != OpCodes.Call && op != OpCodes.Callvirt)
            {
                continue;
            }

            MethodBase? resolved;
            try
            {
                resolved = module.ResolveMethod(token);
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (resolved is not null && resolved.MetadataToken == target.MetadataToken)
            {
                yield return token;
            }
        }
    }

    private static IEnumerable<int> CountTraceConstructions(MethodBase method, Module module, Type traceType)
    {
        foreach (var (op, token) in ReadInlineTokens(method))
        {
            if (op != OpCodes.Newobj)
            {
                continue;
            }

            MethodBase? resolved;
            try
            {
                resolved = module.ResolveMethod(token);
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (resolved is ConstructorInfo ctor && ctor.DeclaringType == traceType)
            {
                yield return token;
            }
        }
    }

    private static IEnumerable<(OpCode Op, int Token)> ReadInlineTokens(MethodBase method)
    {
        var body = method.GetMethodBody();
        if (body is null)
        {
            yield break;
        }

        var il = body.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        for (var i = 0; i < il.Length;)
        {
            var op = ReadOpCode(il, ref i);
            switch (op.OperandType)
            {
                case OperandType.InlineMethod:
                case OperandType.InlineField:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.InlineSig:
                {
                    var token = BitConverter.ToInt32(il, i);
                    i += 4;
                    yield return (op, token);
                    break;
                }
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    i += 8;
                    break;
                case OperandType.InlineSwitch:
                {
                    var count = BitConverter.ToInt32(il, i);
                    i += 4 + (4 * count);
                    break;
                }
                case OperandType.InlineI:
                case OperandType.InlineBrTarget:
                case OperandType.InlineString:
                case OperandType.ShortInlineR:
                    i += 4;
                    break;
                case OperandType.InlineVar:
                    i += 2;
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    i += 1;
                    break;
                case OperandType.InlineNone:
                    break;
                default:
                    throw new InvalidOperationException($"unhandled operand type {op.OperandType} for {op}");
            }
        }
    }

    private static readonly OpCode[] OneByteOpCodes = CreateOneByteOpCodes();
    private static readonly OpCode[] TwoByteOpCodes = CreateTwoByteOpCodes();

    private static OpCode[] CreateOneByteOpCodes()
    {
        var map = new OpCode[0x100];
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var op = (OpCode)field.GetValue(null)!;
            if (op.Size == 1)
            {
                map[(byte)op.Value] = op;
            }
        }

        return map;
    }

    private static OpCode[] CreateTwoByteOpCodes()
    {
        var map = new OpCode[0x100];
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var op = (OpCode)field.GetValue(null)!;
            if (op.Size == 2)
            {
                map[(byte)(op.Value & 0xff)] = op;
            }
        }

        return map;
    }

    private static OpCode ReadOpCode(byte[] il, ref int i)
    {
        var b = il[i++];
        if (b == 0xfe)
        {
            return TwoByteOpCodes[il[i++]];
        }

        return OneByteOpCodes[b];
    }

    [Fact]
    public void shell_blank_race_diagnostics_provides_single_path_trace_type()
    {
        var traceType = typeof(ShellBlankRaceDiagnostics).Assembly.GetType(
            "GameClub.Shell.Shell.ShellBlankRaceTrace");
        Assert.NotNull(traceType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("1 ")]
    public void shell_blank_race_diagnostics_rejects_non_one_env_values(string? raw)
    {
        // Base 82cc31e IsEnabledCore (file:line 64-65) accepts only exact ordinal "1".
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => raw, lines.Add);
        Assert.False(trace.Enabled);
    }

    [Fact]
    public void shell_blank_race_diagnostics_caches_enabled_state_at_construction()
    {
        var bag = new Dictionary<string, string?>(StringComparer.Ordinal);
        bag["GCM_SHELL_BLANK_RACE"] = null;
        var off = new ShellBlankRaceTrace(k => bag.TryGetValue(k, out var v) ? v : null, _ => { });
        Assert.False(off.Enabled);
        bag["GCM_SHELL_BLANK_RACE"] = "1";
        Assert.False(off.Enabled);

        bag["GCM_SHELL_BLANK_RACE"] = "1";
        var on = new ShellBlankRaceTrace(k => bag.TryGetValue(k, out var v) ? v : null, _ => { });
        Assert.True(on.Enabled);
        bag["GCM_SHELL_BLANK_RACE"] = null;
        Assert.True(on.Enabled);
    }

    [Fact]
    public void shell_blank_race_diagnostics_log_methods_are_noop_when_disabled()
    {
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => null, lines.Add);
        Assert.False(trace.Enabled);

        trace.LogNavigationStarting(1, "https://example.test/x?q=1", false);
        trace.LogNavigationCompleted(1, true, "", 200, "https://example.test/a", "https://example.test/b", false, null);
        trace.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
        trace.LogPanelNavTimeout(1, 1.5, false, false, "https://example.test/c");

        Assert.Empty(lines);
    }

    [Fact]
    public void shell_blank_race_diagnostics_logs_trace_when_env_is_one()
    {
        var lines = new List<string>();
        var trace = new ShellBlankRaceTrace(_ => "1", lines.Add);
        Assert.True(trace.Enabled);

        trace.LogNavigationStarting(9, "https://cafe.example/panel?token=secret", true);
        trace.LogNavigationCompleted(
            9,
            false,
            "abort",
            0,
            "https://cafe.example/start?x=1",
            "data:text/html,offline",
            true,
            "panel-unavailable");
        trace.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
        trace.LogPanelNavTimeout(9, 2.0, true, true, "https://cafe.example/timeout?y=2");

        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Contains("SHELL-BLANK-RACE", line, StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=nav-starting", StringComparison.Ordinal)
            && l.Contains("uri=https://cafe.example/panel", StringComparison.Ordinal)
            && !l.Contains("token=secret", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=nav-completed", StringComparison.Ordinal)
            && l.Contains("startUri=https://cafe.example/start", StringComparison.Ordinal)
            && l.Contains("currentUri=scheme=data", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=present-offline-enter", StringComparison.Ordinal)
            && l.Contains("currentUri=about:blank", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("phase=panel-nav-timeout", StringComparison.Ordinal)
            && l.Contains("currentUri=https://cafe.example/timeout", StringComparison.Ordinal)
            && !l.Contains("y=2", StringComparison.Ordinal));
    }
}

[CollectionDefinition("shell_blank_race_env", DisableParallelization = true)]
public sealed class ShellBlankRaceEnvCollection;

/// <summary>
/// Only allowed process-env mutation for shell-blank diagnostics (Q1 B / R-A6).
/// </summary>
[Collection("shell_blank_race_env")]
public sealed class ShellBlankRaceDiagnosticsEnvTests
{
    [Fact]
    public void shell_blank_race_diagnostics_default_is_off_when_env_unset()
    {
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", null);
            // Production construction path after clear (not the process-static Default cache).
            var trace = ShellBlankRaceDiagnostics.CreateDefault();
            Assert.False(trace.Enabled);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", priorRace);
        }
    }

    [Fact]
    public void shell_blank_race_diagnostics_create_default_writes_through_shell_file_log()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-blank-default-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        var priorRoot = Environment.GetEnvironmentVariable("CHECKPOINT_SHELL_DATA");
        var priorRace = Environment.GetEnvironmentVariable("GCM_SHELL_BLANK_RACE");
        try
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", "1");
            var trace = ShellBlankRaceDiagnostics.CreateDefault();
            Assert.True(trace.Enabled);
            trace.LogPresentOffline("present-offline-enter", "panel-unavailable", "about:blank", false);
            var logPath = Path.Combine(root, "logs", $"shell-{DateTime.Now:yyyyMMdd}.log");
            Assert.True(File.Exists(logPath));
            var text = File.ReadAllText(logPath);
            Assert.Contains("SHELL-BLANK-RACE", text, StringComparison.Ordinal);
            Assert.Contains("phase=present-offline-enter", text, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", priorRoot);
            Environment.SetEnvironmentVariable("GCM_SHELL_BLANK_RACE", priorRace);
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch
            {
            }
        }
    }
}
