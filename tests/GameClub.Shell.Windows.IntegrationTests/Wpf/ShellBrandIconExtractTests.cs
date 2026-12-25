#if NET48
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellBrandIconExtractTests
{
    [Fact]
    public void shell_exe_embedded_icon_frames_match_checkpoint_app_ico_pixels()
    {
        var root = FindRepoRoot();
        var exe = FindBuiltExe(root, Path.Combine("src", "GameClub.Shell", "bin"), "GameClub.Shell.exe");
        var official = Path.Combine(root, "src", "GameClub.Shell", "Assets", "shell-brand.ico");
        Assert.True(File.Exists(exe), exe);
        Assert.True(File.Exists(official), official);
        AssertIconFramesMatch(exe, official, new[] { 16, 32, 48, 256 });
    }

    internal static void AssertIconFramesMatch(string exePath, string icoPath, int[] sizes)
    {
        foreach (var size in sizes)
        {
            using var expected = LoadIcoFrame(icoPath, size);
            using var actual = ExtractExeFrame(exePath, size);
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            AssertBitmapsEqual(expected, actual, exePath + " @" + size);
        }
    }

    private static Bitmap LoadIcoFrame(string icoPath, int size)
    {
        using var icon = new Icon(icoPath, size, size);
        return icon.ToBitmap();
    }

    private static Bitmap ExtractExeFrame(string exePath, int size)
    {
        var handles = new IntPtr[1];
        var ids = new uint[1];
        var extracted = PrivateExtractIcons(exePath, 0, size, size, handles, ids, 1, 0);
        Assert.True(extracted >= 1 && handles[0] != IntPtr.Zero, "PrivateExtractIcons failed for " + exePath + " size " + size);
        try
        {
            using var icon = Icon.FromHandle(handles[0]);
            using var clone = (Icon)icon.Clone();
            return clone.ToBitmap();
        }
        finally
        {
            DestroyIcon(handles[0]);
        }
    }

    private static void AssertBitmapsEqual(Bitmap expected, Bitmap actual, string label)
    {
        var width = Math.Min(expected.Width, actual.Width);
        var height = Math.Min(expected.Height, actual.Height);
        Assert.True(width > 0 && height > 0, label);
        var mismatches = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (expected.GetPixel(x, y).ToArgb() != actual.GetPixel(x, y).ToArgb())
                {
                    mismatches++;
                }
            }
        }

        Assert.True(mismatches == 0, label + " pixel mismatches=" + mismatches);
    }

    private static string FindBuiltExe(string root, string binRelative, string exeName)
    {
        var bin = Path.Combine(root, binRelative);
        if (!Directory.Exists(bin))
        {
            throw new InvalidOperationException("missing build output " + bin);
        }

        var hits = Directory.GetFiles(bin, exeName, SearchOption.AllDirectories);
        if (hits.Length == 0)
        {
            throw new InvalidOperationException(exeName + " not found under " + bin);
        }

        Array.Sort(hits, StringComparer.OrdinalIgnoreCase);
        return hits[hits.Length - 1];
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GameClub.slnx not found above " + AppContext.BaseDirectory);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(
        string lpszFile,
        int nIconIndex,
        int cxIcon,
        int cyIcon,
        IntPtr[] phicon,
        uint[] piconid,
        uint nIcons,
        uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
#endif
