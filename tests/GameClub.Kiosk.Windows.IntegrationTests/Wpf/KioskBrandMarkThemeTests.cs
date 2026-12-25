#if NET48
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameClub.Kiosk.Core.Setup;
using GameClub.Kiosk.Themes;
using GameClub.Kiosk.Views;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Wpf;

[Trait("Category", "WindowsWpf")]
[Collection("windows-wpf-sta")]
public sealed class KioskBrandMarkThemeTests
{
    private readonly WpfStaApplicationFixture _wpf;

    public KioskBrandMarkThemeTests(WpfStaApplicationFixture wpf) => _wpf = wpf;

    [Fact]
    public void lock_mark_is_visible_64px_dark_png_on_default_theme()
    {
        using var isolated = WpfKioskSetupTestIsolation.CreateWithCompleteSetup();
        using var themeRoot = ThemeRootScope.UseTempDark();
        RunSta(() =>
        {
            KioskThemeResources.ApplyInstallDefault();
            var window = ShowLockWindow();
            try
            {
                var mark = RequireLockMark(window);
                AssertVisible64(mark);
                AssertMarkPixelsMatch(mark, DarkMarkPath());
                AssertLockControlsPresent(window);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void lock_theme_toggle_swaps_lock_and_setup_marks_to_light_png()
    {
        using var isolated = WpfKioskSetupTestIsolation.CreateWithCompleteSetup();
        using var themeRoot = ThemeRootScope.UseTempDark();
        RunSta(() =>
        {
            KioskThemeResources.ApplyInstallDefault();
            var window = ShowLockWindow();
            try
            {
                ClickToggle(window, "ThemeToggle");
                window.UpdateLayout();
                Assert.Equal(KioskVisualTheme.Light, KioskThemeResources.Current);
                AssertMarkPixelsMatch(RequireLockMark(window), LightMarkPath());
                AssertMarkPixelsMatch(RequireSetupMark(window), LightMarkPath());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void setup_mark_is_visible_64px_and_setup_toggle_swaps_both_marks()
    {
        using var isolated = WpfKioskSetupTestIsolation.CreateWithoutSetup();
        using var themeRoot = ThemeRootScope.UseTempDark();
        RunSta(() =>
        {
            KioskThemeResources.ApplyInstallDefault();
            var window = new GameClub.Kiosk.MainWindow();
            try
            {
                window.Show();
                window.UpdateLayout();
                var setup = (FrameworkElement)GetField(window, "FirstRunSetup");
                Assert.Equal(Visibility.Visible, setup.Visibility);
                var mark = RequireSetupMark(window);
                AssertVisible64(mark);
                AssertMarkPixelsMatch(mark, DarkMarkPath());
                ClickSetupToggle(window);
                window.UpdateLayout();
                Assert.Equal(KioskVisualTheme.Light, KioskThemeResources.Current);
                AssertMarkPixelsMatch(RequireSetupMark(window), LightMarkPath());
                AssertMarkPixelsMatch(RequireLockMark(window), LightMarkPath());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void persisted_light_theme_shows_light_mark_after_relaunch()
    {
        using var isolated = WpfKioskSetupTestIsolation.CreateWithCompleteSetup();
        using var themeRoot = ThemeRootScope.UseTempDark();
        RunSta(() =>
        {
            new KioskThemePreferences().Save(KioskVisualTheme.Light);
            KioskThemeResources.ApplyInstallDefault();
            var window = ShowLockWindow();
            try
            {
                Assert.Equal(KioskVisualTheme.Light, KioskThemeResources.Current);
                AssertMarkPixelsMatch(RequireLockMark(window), LightMarkPath());
                AssertMarkPixelsMatch(RequireSetupMark(window), LightMarkPath());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void kiosk_exe_embedded_icon_frames_match_checkpoint_app_ico_pixels()
    {
        var root = FindRepoRoot();
        var exe = FindBuiltExe(root, Path.Combine("src", "GameClub.Kiosk", "bin"), "GameClub.Kiosk.exe");
        var official = Path.Combine(root, "src", "GameClub.Kiosk", "Assets", "checkpoint-app.ico");
        Assert.True(File.Exists(exe), exe);
        Assert.True(File.Exists(official), official);
        foreach (var size in new[] { 16, 32, 48, 256 })
        {
            var expected = LoadIcoFrame(official, size);
            var actual = ExtractExeFrame(exe, size);
            AssertBitmapsEqual(expected, actual, exe + " @" + size);
        }
    }

    private void RunSta(Action body)
    {
        Exception error = null;
        _wpf.RunAsync(() =>
        {
            try
            {
                body();
            }
            catch (Exception ex)
            {
                error = ex;
            }

            return Task.CompletedTask;
        }, TimeSpan.FromMinutes(1));

        if (error is not null)
        {
            Assert.Fail(error.ToString());
        }
    }

    private static GameClub.Kiosk.MainWindow ShowLockWindow()
    {
        var window = new GameClub.Kiosk.MainWindow();
        window.Show();
        window.UpdateLayout();
        Assert.Equal(Visibility.Visible, ((FrameworkElement)GetField(window, "LockPanel")).Visibility);
        return window;
    }

    private static Image RequireLockMark(GameClub.Kiosk.MainWindow window)
    {
        var mark = GetField(window, "LockBrandMark") as Image;
        Assert.NotNull(mark);
        return mark;
    }

    private static Image RequireSetupMark(GameClub.Kiosk.MainWindow window)
    {
        var setup = GetField(window, "FirstRunSetup");
        var mark = GetField(setup, "SetupBrandMark") as Image;
        Assert.NotNull(mark);
        return mark;
    }

    private static void AssertVisible64(Image mark)
    {
        Assert.Equal(Visibility.Visible, mark.Visibility);
        Assert.Equal(Stretch.Uniform, mark.Stretch);
        Assert.Equal(64, mark.Width);
        Assert.Equal(64, mark.Height);
        Assert.True(mark.ActualWidth >= 63 && mark.ActualWidth <= 65, "ActualWidth=" + mark.ActualWidth);
        Assert.True(mark.ActualHeight >= 63 && mark.ActualHeight <= 65, "ActualHeight=" + mark.ActualHeight);
        var source = mark.Source as BitmapSource;
        Assert.NotNull(source);
        Assert.True(source.PixelWidth > 0 && source.PixelHeight > 0);
    }

    private static void AssertMarkPixelsMatch(Image mark, string pngPath)
    {
        var source = Assert.IsAssignableFrom<BitmapSource>(mark.Source);
        AssertBitmapsEqual(LoadPng(pngPath), source, pngPath + " source");
        if (!mark.IsVisible)
        {
            return;
        }

        var window = Window.GetWindow(mark);
        Assert.NotNull(window);
        Assert.Equal(FlowDirection.LeftToRight, window!.FlowDirection);
        var root = Assert.IsAssignableFrom<FrameworkElement>(window.Content);
        var toRoot = mark.TransformToAncestor(root);
        var topLeft = toRoot.Transform(new Point(0, 0));
        var topRight = toRoot.Transform(new Point(mark.ActualWidth, 0));
        var bottomLeft = toRoot.Transform(new Point(0, mark.ActualHeight));
        Assert.True(topRight.X > topLeft.X, "brand mark must not be RTL-mirrored");
        Assert.True(bottomLeft.Y > topLeft.Y, "brand mark must not be inverted vertically");
        Assert.InRange(topRight.X - topLeft.X, 63, 65);
        Assert.InRange(bottomLeft.Y - topLeft.Y, 63, 65);

        var fullRtb = new RenderTargetBitmap(
            (int)Math.Ceiling(root.ActualWidth),
            (int)Math.Ceiling(root.ActualHeight),
            96,
            96,
            PixelFormats.Pbgra32);
        fullRtb.Render(root);

        var bounds = new Rect(topLeft, new Size(topRight.X - topLeft.X, bottomLeft.Y - topLeft.Y));
        var cropX = Math.Max(0, Math.Min(fullRtb.PixelWidth - 64, (int)Math.Floor(bounds.X)));
        var cropY = Math.Max(0, Math.Min(fullRtb.PixelHeight - 64, (int)Math.Floor(bounds.Y)));
        var actualCrop = new CroppedBitmap(fullRtb, new Int32Rect(cropX, cropY, 64, 64));

        var expectedUnmirrored = RenderExpectedMark(pngPath, bounds, cropX, cropY, mirrored: false);
        var expectedMirrored = RenderExpectedMark(pngPath, bounds, cropX, cropY, mirrored: true);
        var unmirroredDiffs = CountChannelDiffPixels(expectedUnmirrored, actualCrop, 4);
        var mirroredDiffs = CountChannelDiffPixels(expectedMirrored, actualCrop, 4);
        Assert.True(unmirroredDiffs <= 64, pngPath + " rendered unmirrored diffs=" + unmirroredDiffs);
        Assert.True(mirroredDiffs > 500, pngPath + " rendered mirrored diffs=" + mirroredDiffs + " (must prove non-mirrored orientation)");
    }

    private static BitmapSource LoadPng(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static BitmapSource RenderExpectedMark(string pngPath, Rect bounds, int cropX, int cropY, bool mirrored)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(
                (Brush)Application.Current.FindResource("Kiosk.BgBrush"),
                null,
                new Rect(0, 0, 64, 64));
            if (mirrored)
            {
                dc.PushTransform(new ScaleTransform(-1, 1, (bounds.X - cropX) + 32, (bounds.Y - cropY) + 32));
            }

            dc.DrawImage(LoadPng(pngPath), new Rect(bounds.X - cropX, bounds.Y - cropY, 64, 64));
            if (mirrored)
            {
                dc.Pop();
            }
        }

        var rtb = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        return rtb;
    }

    private static int CountChannelDiffPixels(BitmapSource a, BitmapSource b, int maxChannelTolerance = 4)
    {
        Assert.Equal(a.PixelWidth, b.PixelWidth);
        Assert.Equal(a.PixelHeight, b.PixelHeight);
        var aPixels = CopyPixels(a);
        var bPixels = CopyPixels(b);
        var diffs = 0;
        for (var i = 0; i < aPixels.Length; i += 4)
        {
            if (Math.Abs(aPixels[i] - bPixels[i]) > maxChannelTolerance
                || Math.Abs(aPixels[i + 1] - bPixels[i + 1]) > maxChannelTolerance
                || Math.Abs(aPixels[i + 2] - bPixels[i + 2]) > maxChannelTolerance
                || Math.Abs(aPixels[i + 3] - bPixels[i + 3]) > maxChannelTolerance)
            {
                diffs++;
            }
        }

        return diffs;
    }

    private static void AssertBitmapsEqual(BitmapSource expected, BitmapSource actual, string label)
    {
        Assert.Equal(expected.PixelWidth, actual.PixelWidth);
        Assert.Equal(expected.PixelHeight, actual.PixelHeight);
        var width = expected.PixelWidth;
        var height = expected.PixelHeight;
        var expectedPixels = CopyPixels(expected);
        var actualPixels = CopyPixels(actual);
        var mismatches = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = ((y * expected.PixelWidth) + x) * 4;
                var j = ((y * actual.PixelWidth) + x) * 4;
                if (expectedPixels[i] != actualPixels[j]
                    || expectedPixels[i + 1] != actualPixels[j + 1]
                    || expectedPixels[i + 2] != actualPixels[j + 2]
                    || expectedPixels[i + 3] != actualPixels[j + 3])
                {
                    mismatches++;
                }
            }
        }

        Assert.True(mismatches == 0, label + " pixel mismatches=" + mismatches);
    }

    private static byte[] CopyPixels(BitmapSource source)
    {
        var converted = source.Format == PixelFormats.Pbgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    private static void ClickToggle(GameClub.Kiosk.MainWindow window, string name)
    {
        var toggle = (ThemeToggleButton)GetField(window, name);
        var button = (Button)GetField(toggle, "Toggle");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void ClickSetupToggle(GameClub.Kiosk.MainWindow window)
    {
        var setup = (DependencyObject)GetField(window, "FirstRunSetup");
        var toggle = FindVisualChild<ThemeToggleButton>(setup);
        Assert.NotNull(toggle);
        var button = (Button)GetField(toggle, "Toggle");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void AssertLockControlsPresent(GameClub.Kiosk.MainWindow window)
    {
        Assert.NotNull(GetField(window, "PairingCodeBox"));
        Assert.NotNull(GetField(window, "LoginNameBox"));
        Assert.NotNull(GetField(window, "PasswordBox"));
        Assert.Equal(Visibility.Visible, ((FrameworkElement)GetField(window, "LockPanel")).Visibility);
    }

    private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is null)
        {
            return null;
        }

        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                return match;
            }

            var nested = FindVisualChild<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static object GetField(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(target)!;

    private static string DarkMarkPath()
        => Path.Combine(FindRepoRoot(), "src", "GameClub.Kiosk", "Assets", "checkpoint-mark-dark-128.png");

    private static string LightMarkPath()
        => Path.Combine(FindRepoRoot(), "src", "GameClub.Kiosk", "Assets", "checkpoint-mark-light-128.png");

    private static BitmapSource LoadIcoFrame(string icoPath, int size)
    {
        using var stream = File.OpenRead(icoPath);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        foreach (var frame in decoder.Frames)
        {
            if (frame.PixelWidth == size && frame.PixelHeight == size)
            {
                return frame;
            }
        }

        throw new InvalidOperationException(icoPath + " missing " + size + "px frame");
    }

    private static BitmapSource ExtractExeFrame(string exePath, int size)
    {
        var handles = new IntPtr[1];
        var ids = new uint[1];
        var extracted = PrivateExtractIcons(exePath, 0, size, size, handles, ids, 1, 0);
        Assert.True(extracted >= 1 && handles[0] != IntPtr.Zero, "PrivateExtractIcons failed for " + exePath);
        try
        {
            var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                handles[0],
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            DestroyIcon(handles[0]);
        }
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

    private sealed class ThemeRootScope : IDisposable
    {
        private readonly string _prior;
        private readonly string _temp;

        private ThemeRootScope(string temp)
        {
            _temp = temp;
            _prior = KioskSetupPaths.KioskDataRoot;
            KioskSetupPaths.KioskDataRoot = temp;
        }

        public static ThemeRootScope UseTempDark()
        {
            var temp = Path.Combine(Path.GetTempPath(), "gcm-brand-theme-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            return new ThemeRootScope(temp);
        }

        public void Dispose()
        {
            KioskSetupPaths.KioskDataRoot = _prior;
            try
            {
                Directory.Delete(_temp, recursive: true);
            }
            catch
            {
            }
        }
    }
}
#endif
