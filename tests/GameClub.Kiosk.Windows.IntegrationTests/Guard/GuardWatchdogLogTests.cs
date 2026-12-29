#if NET48
#nullable disable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Kiosk.Guard;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// Behavioural durability tests for <see cref="GuardWatchdogLog"/> (spec 030 / ADJ-1..ADJ-5).
/// Runs on real Windows net48 under Category=PcInternetFirewall.
/// </summary>
[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class GuardWatchdogLogTests
{
    private static readonly Regex LineFormat = new(
        @"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{7}Z (?<msg>.*)\r\n\z",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static string NewTempLogPath(string tag)
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-guard-watchdog-log-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return Path.Combine(root, tag + ".log");
    }

    private static void ResetSeam()
    {
        GuardWatchdogLog.OnWriteAttempt = null;
        GuardWatchdogLog.OnWriteAttemptFailed = null;
    }

    private static string ReadAllTextShared(string path)
    {
        using (var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
        {
            return reader.ReadToEnd();
        }
    }

    [Fact]
    public void append_to_path_concurrent_barrier_stress_keeps_all_unique_lines()
    {
        const int threadCount = 16;
        const int linesPerThread = 200;
        const int iterations = 5;

        for (var iter = 0; iter < iterations; iter++)
        {
            var path = NewTempLogPath($"ac1-i{iter}");
            try
            {
                var barrier = new Barrier(threadCount);
                var expected = new ConcurrentDictionary<string, byte>();
                var threads = new Thread[threadCount];

                for (var t = 0; t < threadCount; t++)
                {
                    var threadId = t;
                    threads[t] = new Thread(() =>
                    {
                        barrier.SignalAndWait();
                        for (var n = 0; n < linesPerThread; n++)
                        {
                            var id = $"t{threadId}-i{iter}-n{n}-{Guid.NewGuid():N}";
                            expected[id] = 0;
                            GuardWatchdogLog.AppendToPath(path, id);
                        }
                    })
                    {
                        IsBackground = true,
                    };
                }

                foreach (var thread in threads)
                {
                    thread.Start();
                }

                foreach (var thread in threads)
                {
                    Assert.True(thread.Join(TimeSpan.FromMinutes(2)), "AC-1 worker did not finish in time");
                }

                Assert.True(File.Exists(path), "AC-1 log file missing");
                var text = File.ReadAllText(path, new UTF8Encoding(false));
                var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                Assert.Equal(threadCount * linesPerThread, lines.Length);

                var found = new HashSet<string>(StringComparer.Ordinal);
                foreach (var line in lines)
                {
                    var space = line.IndexOf(' ');
                    Assert.True(space > 0, "AC-1 line missing timestamp separator: " + line);
                    var msg = line.Substring(space + 1);
                    Assert.True(found.Add(msg), "AC-1 duplicate or torn message: " + msg);
                }

                Assert.Equal(expected.Count, found.Count);
                Assert.True(
                    expected.Keys.All(found.Contains),
                    "AC-1 unique-id set inequality; lost=" +
                    string.Join(",", expected.Keys.Where(k => !found.Contains(k)).Take(8)));
            }
            finally
            {
                TryDeleteTree(Path.GetDirectoryName(path));
            }
        }
    }

    [Fact]
    public void append_to_path_retries_after_transient_exclusive_lock_handshake()
    {
        var path = NewTempLogPath("ac2-retry");
        FileStream hold = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, string.Empty, new UTF8Encoding(false));
            hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            var attempt1 = new ManualResetEventSlim(false);
            var attempts = 0;
            GuardWatchdogLog.OnWriteAttempt = attempt => Interlocked.Exchange(ref attempts, attempt);
            GuardWatchdogLog.OnWriteAttemptFailed = attempt =>
            {
                if (attempt == 1)
                {
                    attempt1.Set();
                }
            };

            var appendTask = Task.Run(() => GuardWatchdogLog.AppendToPath(path, "ac2-handshake"));
            Assert.True(attempt1.Wait(TimeSpan.FromSeconds(5)), "AC-2 did not observe attempt-1 IOException");
            hold.Dispose();
            hold = null;
            Assert.True(appendTask.Wait(TimeSpan.FromSeconds(5)), "AC-2 AppendToPath did not complete");

            Assert.True(Volatile.Read(ref attempts) >= 2, "AC-2 expected attempts >= 2, got " + attempts);
            var text = File.ReadAllText(path, new UTF8Encoding(false));
            Assert.Contains("ac2-handshake", text, StringComparison.Ordinal);
        }
        finally
        {
            ResetSeam();
            hold?.Dispose();
            TryDeleteTree(Path.GetDirectoryName(path));
        }
    }

    [Fact]
    public void append_to_path_succeeds_while_concurrent_write_share_handle_held()
    {
        var path = NewTempLogPath("ac3-write-share");
        FileStream peer = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, string.Empty, new UTF8Encoding(false));
            peer = new FileStream(
                path,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.ReadWrite | FileShare.Delete);

            GuardWatchdogLog.AppendToPath(path, "ac3-write-peer");
            peer.Position = 0;
            using (var reader = new StreamReader(peer, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true))
            {
                var text = reader.ReadToEnd();
                Assert.Contains("ac3-write-peer", text, StringComparison.Ordinal);
            }
        }
        finally
        {
            peer?.Dispose();
            TryDeleteTree(Path.GetDirectoryName(path));
        }
    }

    [Fact]
    public void append_to_path_succeeds_while_delete_rights_handle_held()
    {
        var path = NewTempLogPath("ac3-delete-rights");
        FileStream peer = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, string.Empty, new UTF8Encoding(false));
            peer = new FileStream(
                path,
                FileMode.Open,
                FileSystemRights.Delete | FileSystemRights.ReadData,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 4096,
                FileOptions.None);

            GuardWatchdogLog.AppendToPath(path, "ac3-delete-peer");
            Assert.Contains(
                "ac3-delete-peer",
                ReadAllTextShared(path),
                StringComparison.Ordinal);
        }
        finally
        {
            peer?.Dispose();
            TryDeleteTree(Path.GetDirectoryName(path));
        }
    }

    [Fact]
    public void append_to_path_permanent_exclusive_lock_returns_bounded_and_releases_sync()
    {
        var lockedPath = NewTempLogPath("ac4-locked");
        var otherPath = NewTempLogPath("ac4-other");
        FileStream hold = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lockedPath));
            File.WriteAllText(lockedPath, string.Empty, new UTF8Encoding(false));
            hold = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            Exception appendEx = null;
            var sw = Stopwatch.StartNew();
            var appendTask = Task.Run(() =>
            {
                try
                {
                    GuardWatchdogLog.AppendToPath(lockedPath, "should-drop");
                }
                catch (Exception ex)
                {
                    appendEx = ex;
                }
            });
            var finished = appendTask.Wait(TimeSpan.FromMilliseconds(2000));
            sw.Stop();
            Assert.True(finished, "AC-4 must return within 2000 ms (kills unbounded retry M-06); elapsed=" + sw.ElapsedMilliseconds);
            Assert.Null(appendEx);
            Assert.True(sw.ElapsedMilliseconds >= 50, "AC-4 expected to exercise retry backoff, elapsed=" + sw.ElapsedMilliseconds);

            var otherDone = new ManualResetEventSlim(false);
            Exception otherEx = null;
            var otherThread = new Thread(() =>
            {
                try
                {
                    GuardWatchdogLog.AppendToPath(otherPath, "ac4-other-ok");
                }
                catch (Exception ex)
                {
                    otherEx = ex;
                }
                finally
                {
                    otherDone.Set();
                }
            })
            {
                IsBackground = true,
            };
            otherThread.Start();
            Assert.True(otherDone.Wait(TimeSpan.FromSeconds(2)), "AC-4 follow-up append blocked (lock leak?)");
            Assert.Null(otherEx);
            Assert.Contains(
                "ac4-other-ok",
                File.ReadAllText(otherPath, new UTF8Encoding(false)),
                StringComparison.Ordinal);
        }
        finally
        {
            hold?.Dispose();
            TryDeleteTree(Path.GetDirectoryName(lockedPath));
            TryDeleteTree(Path.GetDirectoryName(otherPath));
        }
    }

    [Fact]
    public void append_to_path_invalid_path_returns_without_throwing()
    {
        var invalid = Path.GetTempPath() + "gcm-guard-watchdog-log-tests" + Path.DirectorySeparatorChar + "bad|path<>.log";
        var threw = false;
        try
        {
            GuardWatchdogLog.AppendToPath(invalid, "nope");
        }
        catch
        {
            threw = true;
        }

        Assert.False(threw, "AC-4 invalid path must not throw");

        var asDirectory = NewTempLogPath("ac4-dir-as-file");
        Directory.CreateDirectory(asDirectory);
        threw = false;
        try
        {
            GuardWatchdogLog.AppendToPath(asDirectory, "nope-dir");
        }
        catch
        {
            threw = true;
        }
        finally
        {
            TryDeleteTree(Path.GetDirectoryName(asDirectory));
        }

        Assert.False(threw, "AC-4 directory-as-file path must not throw");
    }

    [Fact]
    public void append_to_path_writes_utf8_no_bom_roundtrip_format_and_creates_nested_dirs()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-guard-watchdog-log-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(root, "level-a", "level-b", "watchdog.log");
        const string persian = "پیام نگهبان-۰۳۰";
        try
        {
            Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
            GuardWatchdogLog.AppendToPath(path, persian);
            Assert.True(File.Exists(path), "AC-5 nested directory create failed");

            var bytes = File.ReadAllBytes(path);
            Assert.False(
                bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                "AC-5 must not write UTF-8 BOM");

            var text = Encoding.UTF8.GetString(bytes);
            Assert.EndsWith("\r\n", text, StringComparison.Ordinal);
            var match = LineFormat.Match(text);
            Assert.True(match.Success, "AC-5 line format mismatch: " + text.Replace("\r", "\\r").Replace("\n", "\\n"));
            Assert.Equal(persian, match.Groups["msg"].Value);

            var stamp = text.Substring(0, text.IndexOf(' '));
            var parsed = DateTime.Parse(
                stamp,
                null,
                System.Globalization.DateTimeStyles.RoundtripKind);
            Assert.Equal(DateTimeKind.Utc, parsed.Kind);
        }
        finally
        {
            TryDeleteTree(root);
        }
    }

    private static void TryDeleteTree(string dir)
    {
        if (string.IsNullOrEmpty(dir))
        {
            return;
        }

        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch
        {
            /* best-effort temp cleanup */
        }
    }
}
#endif
