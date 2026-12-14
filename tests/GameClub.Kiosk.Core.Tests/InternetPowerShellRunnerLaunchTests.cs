using System;
using System.IO;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

public sealed class InternetPowerShellRunnerLaunchTests
{
    private const string ConsoleOutputEncodingStatement =
        "[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)";

    [Fact]
    public void launch_in_budget_uses_direct_encoded_command_without_stdin_or_temp_files()
    {
        var script = "Write-Output 'ok'";
        Assert.True(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        var plan = InternetPowerShellLaunch.Plan(script);
        Assert.Equal(InternetPowerShellLaunchKind.EncodedCommand, plan.Kind);
        Assert.Null(plan.StdinAsciiBase64Payload);
        Assert.StartsWith(
            InternetPowerShellEncodedCommandBudget.PowerShellPrefix,
            plan.Arguments,
            StringComparison.Ordinal);
        Assert.Equal(
            InternetPowerShellLaunch.BuildEncodedCommandArguments(script),
            plan.Arguments);
        Assert.DoesNotContain("-File", plan.Arguments, StringComparison.Ordinal);
        Assert.False(plan.RedirectStandardInput);
    }

    [Fact]
    public void launch_over_budget_uses_stdin_bootstrap_encoded_command_under_windows_limit()
    {
        var script = BuildOverBudgetScript();
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        var plan = InternetPowerShellLaunch.Plan(script);
        Assert.Equal(InternetPowerShellLaunchKind.StdinBootstrap, plan.Kind);
        Assert.False(string.IsNullOrEmpty(plan.StdinAsciiBase64Payload));
        Assert.True(plan.StdinAsciiBase64Payload!.All(c => c < 128), "stdin payload must be ASCII");
        Assert.Equal(
            InternetPowerShellEncodedCommandBudget.EncodeScript(script),
            plan.StdinAsciiBase64Payload);
        Assert.StartsWith(
            InternetPowerShellEncodedCommandBudget.PowerShellPrefix,
            plan.Arguments,
            StringComparison.Ordinal);
        Assert.Equal(
            InternetPowerShellLaunch.BuildEncodedCommandArguments(InternetPowerShellLaunch.StdinBootstrapScript),
            plan.Arguments);
        Assert.DoesNotContain("-File", plan.Arguments, StringComparison.Ordinal);
        Assert.True(plan.RedirectStandardInput);
        var cmdline = "\"powershell.exe\" " + plan.Arguments;
        Assert.True(
            cmdline.Length + InternetPowerShellEncodedCommandBudget.WindowsCommandLineSafetyMarginChars
                < InternetPowerShellEncodedCommandBudget.WindowsMaxCommandLineChars,
            "bootstrap EncodedCommand must fit CreateProcess: len=" + cmdline.Length);
    }

    [Fact]
    public void launch_plan_creates_zero_temp_ps1_files()
    {
        var before = SnapshotTempPs1();
        _ = InternetPowerShellLaunch.Plan("Write-Output 1");
        _ = InternetPowerShellLaunch.Plan(BuildOverBudgetScript());
        var after = SnapshotTempPs1();
        var created = after.Except(before)
            .Where(p => p.IndexOf("gcm-", StringComparison.OrdinalIgnoreCase) >= 0
                || p.IndexOf("GameClub.Kiosk.Guard", StringComparison.OrdinalIgnoreCase) >= 0)
            .ToArray();
        Assert.True(created.Length == 0, "plan must not create temp ps1: " + string.Join(",", created));
    }

    [Fact]
    public void wrap_script_sets_console_output_encoding_utf8_no_bom()
    {
        var wrapped = InternetPowerShellEncodedCommandBudget.WrapScriptForEncoding("Write-Output 1");
        Assert.Contains(
            ConsoleOutputEncodingStatement,
            wrapped,
            StringComparison.Ordinal);
    }

    [Fact]
    public void e1_wrap_script_contains_console_output_encoding_statement()
    {
        var wrapped = InternetPowerShellEncodedCommandBudget.WrapScriptForEncoding("Write-Output 1");
        Assert.Contains(ConsoleOutputEncodingStatement, wrapped, StringComparison.Ordinal);
    }

    [Fact]
    public void e2_wrap_script_output_encoding_is_utf8_without_bom()
    {
        var wrapped = InternetPowerShellEncodedCommandBudget.WrapScriptForEncoding("Write-Output 1");
        Assert.Contains("UTF8Encoding]::new($false)", wrapped, StringComparison.Ordinal);
        Assert.DoesNotContain("UTF8Encoding]::new($true)", wrapped, StringComparison.Ordinal);
    }

    [Fact]
    public void e3_wrap_script_output_encoding_is_utf8_not_ascii()
    {
        var wrapped = InternetPowerShellEncodedCommandBudget.WrapScriptForEncoding("Write-Output 1");
        Assert.Contains("UTF8Encoding", wrapped, StringComparison.Ordinal);
        Assert.DoesNotContain("ASCIIEncoding", wrapped, StringComparison.Ordinal);
    }

    [Fact]
    public void e4_wrap_script_output_encoding_is_first_statement()
    {
        var body = "Write-Output 1";
        var wrapped = InternetPowerShellEncodedCommandBudget.WrapScriptForEncoding(body);
        Assert.StartsWith(
            ConsoleOutputEncodingStatement + "\n",
            wrapped,
            StringComparison.Ordinal);
        Assert.True(
            wrapped.IndexOf(ConsoleOutputEncodingStatement, StringComparison.Ordinal)
            < wrapped.IndexOf(body, StringComparison.Ordinal),
            "E4 encoding statement must precede the script body");
    }

    [Fact]
    public void r3_read_to_end_utf8_decodes_persian_across_one_byte_reads()
    {
        // Kills R1 (ASCII), R2 (Latin-1), R3 (per-chunk GetString), R4 (original StreamReader),
        // R5 (truncated read): Persian multibyte must round-trip in full via BaseStream UTF-8.
        var marker = "سلام";
        var bytes = Encoding.UTF8.GetBytes(marker);
        Assert.True(bytes.Length > marker.Length, "Persian must be multibyte UTF-8");
        using var stream = new OneBytePerReadStream(bytes);
        using var decoy = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 1, leaveOpen: true);
        var decoded = InternetPowerShellLaunch.ReadToEndUtf8(decoy);
        Assert.Equal(marker, decoded);
        Assert.Equal(marker.Length, decoded.Length);
    }

    [Fact]
    public void create_start_info_requests_utf8_stdout_and_stderr()
    {
        // Kills S1/S2 (unset), S3 (BOM), S4 (ASCII).
        var psi = InternetPowerShellLaunch.CreateStartInfo("pwsh", "Write-Output 1");
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        Assert.NotNull(psi.StandardOutputEncoding);
        Assert.NotNull(psi.StandardErrorEncoding);
        Assert.Equal(utf8, psi.StandardOutputEncoding);
        Assert.Equal(utf8, psi.StandardErrorEncoding);
        Assert.Empty(psi.StandardOutputEncoding.GetPreamble());
        Assert.Empty(psi.StandardErrorEncoding.GetPreamble());
        Assert.NotEqual(Encoding.ASCII, psi.StandardOutputEncoding);
        Assert.NotEqual(Encoding.ASCII, psi.StandardErrorEncoding);
    }

    [Fact]
    public void stdin_bootstrap_round_trips_persian_and_exit_zero_via_pwsh()
    {
        var marker = "سلام-r16";
        var script = BuildOverBudgetScript() + "\nWrite-Output '" + marker + "'\n";
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var run = DriftCapturePesterHost.RunEncoded(ps, script);
        Assert.True(
            run.ExitCode == 0,
            "exit=" + run.ExitCode + " stdout=" + run.Stdout + " stderr=" + run.Stderr);
        var line = run.Stdout
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Last()
            .Trim();
        Assert.Equal(marker, line);
    }

    [Fact]
    public void stdin_bootstrap_persian_utf8_base64_stdout_still_round_trips()
    {
        var marker = "سلام-r16";
        var script = BuildOverBudgetScript()
            + "\nWrite-Output ([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes('" + marker + "')))\n";
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var run = DriftCapturePesterHost.RunEncoded(ps, script);
        Assert.Equal(0, run.ExitCode);
        var b64 = run.Stdout
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Last()
            .Trim();
        Assert.True(b64.All(c => c < 128), "stdout payload must stay ASCII Base64: " + b64);
        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
        Assert.Equal(marker, decoded);
    }

    [Fact]
    public void stdin_bootstrap_propagates_nonzero_exit_via_pwsh()
    {
        var script = BuildOverBudgetScript() + "\nWrite-Error 'r16fail' -ErrorAction Continue\nexit 7\n";
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var run = DriftCapturePesterHost.RunEncoded(ps, script);
        Assert.Equal(7, run.ExitCode);
        Assert.Contains("r16fail", run.Stderr, StringComparison.Ordinal);
    }

    private static string[] SnapshotTempPs1()
    {
        var root = Path.GetTempPath();
        if (!Directory.Exists(root))
        {
            return [];
        }

        try
        {
            return Directory.GetFiles(root, "*.ps1", SearchOption.AllDirectories);
        }
        catch
        {
            return Directory.GetFiles(root, "*.ps1");
        }
    }

    internal static string BuildOverBudgetScript()
    {
        var sb = new StringBuilder();
        sb.AppendLine("$x = @(");
        while (InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(sb.ToString() + "'z')\n"))
        {
            sb.Append('\'').Append(new string('A', 200)).AppendLine("',");
            if (sb.Length > 200_000)
            {
                break;
            }
        }

        sb.AppendLine("'z')");
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(sb.ToString()));
        return sb.ToString();
    }

    private sealed class OneBytePerReadStream : Stream
    {
        private readonly byte[] _bytes;
        private int _offset;

        public OneBytePerReadStream(byte[] bytes) => _bytes = bytes;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _bytes.Length;
        public override long Position
        {
            get => _offset;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_offset >= _bytes.Length || count <= 0)
            {
                return 0;
            }

            buffer[offset] = _bytes[_offset++];
            return 1;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
