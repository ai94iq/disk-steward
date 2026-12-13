#if DEBUG
using DiskSteward.App.Services;
using DiskSteward.Core.Analyze;
using DiskSteward.Core.Apps;
using DiskSteward.Core.Clean;
using DiskSteward.Core.Safety;

namespace DiskSteward.App.Hosting;

// Debug builds only: DISKSTEWARD_SANDBOX=<folder> points every page at fake data under that folder
// so actions can be tried and timed without touching the real machine.
//   <folder>\clean\<rule id>   fake caches for Clean; each folder stands in for that real rule
//   <folder>\drive             the one "drive" Analyze shows
//   <folder>\apps, \appdata    fake installs and their leftovers for Apps
//   <folder>\RecycleBin        where "recycled" items go, unless DISKSTEWARD_SANDBOX_BIN=windows
//                              sends them (sandbox files only) to the real Recycle Bin
// DISKSTEWARD_PAGE=Clean|Apps|Analyze|Monitor|Optimize|Purge|Installers|Settings picks the start page. The folder must already hold
// the fake data (tools/sandbox.ps1 makes it).
public static class Sandbox
{
    public static string? Root { get; } = Environment.GetEnvironmentVariable("DISKSTEWARD_SANDBOX") is { Length: > 0 } root
        && Directory.Exists(root) ? Path.GetFullPath(root) : null;

    // One of the pages by name; anything else is ignored rather than loaded as a type name.
    public static Type? StartPage => Environment.GetEnvironmentVariable("DISKSTEWARD_PAGE") switch
    {
        "Clean" => typeof(Features.Clean.CleanPage),
        "Apps" => typeof(Features.Apps.AppsPage),
        "Analyze" => typeof(Features.Analyze.AnalyzePage),
        "Monitor" => typeof(Features.Monitor.MonitorPage),
        "Optimize" => typeof(Features.Optimize.OptimizePage),
        "Purge" => typeof(Features.Purge.PurgePage),
        "Installers" => typeof(Features.Installers.InstallersPage),
        "Settings" => typeof(Features.Settings.SettingsPage),
        _ => null,
    };

    // DISKSTEWARD_OFFSCREEN=1 opens the window far off-screen and never activates it, so scripted
    // runs and PrintWindow captures do not take the user's focus.
    private static bool OffScreen => Environment.GetEnvironmentVariable("DISKSTEWARD_OFFSCREEN") == "1";

    public static void PlaceOffScreen(Window window)
    {
        if (!OffScreen) return;
        // PrintWindow returns blank frames for an off-screen WPF window, so with
        // DISKSTEWARD_SNAPSHOTS=<folder> the window renders itself to a PNG every 300 ms.
        if (Environment.GetEnvironmentVariable("DISKSTEWARD_SNAPSHOTS") is { Length: > 0 } folder)
        {
            var frame = 0;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += (_, _) => Snapshot(window, Path.Combine(folder, $"frame-{frame++:D3}.png"));
            window.Loaded += (_, _) => timer.Start();
        }
        window.ShowActivated = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -10000;
        window.Top = -10000;
    }

    private static void Snapshot(Window window, string file)
    {
        if (window.Content is not System.Windows.Media.Visual root || window.ActualWidth < 1) return;
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        var fill = new System.Windows.Media.DrawingVisual();
        using (var dc = fill.RenderOpen())
            dc.DrawRectangle(window.Background ?? System.Windows.Media.Brushes.Black, null, new Rect(0, 0, window.ActualWidth, window.ActualHeight));
        bitmap.Render(fill);
        bitmap.Render(root);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        png.Save(stream);
    }

    public static void Apply(IServiceCollection services)
    {
        if (Root is not { } root) return;

        IRecycleBin bin = Environment.GetEnvironmentVariable("DISKSTEWARD_SANDBOX_BIN") == "windows"
            ? new WindowsRecycleBin()
            : new FolderBin(Path.Combine(root, "RecycleBin"));
        services.AddSingleton(bin);
        // The real rules, each pointed at its sandbox folder when one exists, with no age or
        // name filter so every fake file counts.
        services.AddSingleton<IReadOnlyList<CleanTarget>>(
        [
            .. CleanRules.Defaults
                .Select(rule => rule with { Path = Path.Combine(root, "clean", rule.Id), Mode = CleanMode.Contents, Filter = "*", OlderThanDays = 0 })
                .Where(rule => Directory.Exists(rule.Path)),
        ]);
        services.AddSingleton<IFolderScanner>(new OneDriveScanner(Path.Combine(root, "drive")));
        var apps = new FakeApps(root);
        services.AddSingleton<IInstalledApps>(apps);
        services.AddSingleton<IUninstallerRunner>(apps);
        services.AddSingleton(new LeftoverRoots([Path.Combine(root, "appdata")], [Path.Combine(root, "shortcuts")]));
        services.AddSingleton(new InstallerFolders([Path.Combine(root, "installers")]));
        services.AddSingleton(new PurgeOptions(Path.Combine(root, "projects")));
        // A message box pops up centred and takes focus, so an off-screen run answers Yes itself.
        if (OffScreen) services.AddSingleton<IDialogService, YesDialogs>();
    }

    private sealed class YesDialogs : IDialogService
    {
        public Task ShowInfoAsync(string message) => Task.CompletedTask;
        public Task ShowErrorAsync(string message) => Task.CompletedTask;
        public Task<bool> ConfirmAsync(string message) => Task.FromResult(true);
        public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);
    }

    // "Recycles" by moving into a folder inside the sandbox.
    private sealed class FolderBin(string bin) : IRecycleBin
    {
        public void MoveToRecycleBin(IReadOnlyList<string> paths)
        {
            foreach (var path in paths)
            {
                var target = Path.Combine(bin, Guid.NewGuid().ToString("N"), Path.GetFileName(path));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (Directory.Exists(path)) Directory.Move(path, target);
                else File.Move(path, target);
            }
        }
    }

    // The real scanner, with the sandbox folder as the only drive (10 GB, as if).
    private sealed class OneDriveScanner(string drive) : IFolderScanner
    {
        private const long Capacity = 10L << 30;
        private readonly FolderScanner _real = new();

        public IReadOnlyList<FolderEntry> ListRoots() =>
            [new FolderEntry(drive, drive, true, _real.Measure(drive, new ScanProgress(), CancellationToken.None), Capacity)];

        public IReadOnlyList<FolderEntry> ListChildren(string folder) => _real.ListChildren(folder);

        public long Measure(string folder, ScanProgress progress, CancellationToken ct) => _real.Measure(folder, progress, ct);
    }

    // Apps installed under <root>\apps. "Uninstalling" waits UninstallDelay, as a vendor
    // uninstaller would, then the app is gone and its <root>\appdata folder stays behind.
    private sealed class FakeApps(string root) : IInstalledApps, IUninstallerRunner
    {
        private static readonly TimeSpan UninstallDelay = TimeSpan.FromSeconds(3);
        private readonly HashSet<string> _removed = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<InstalledApp> List() =>
        [
            .. Directory.EnumerateDirectories(Path.Combine(root, "apps"))
                .Where(dir => !_removed.Contains(Path.GetFileName(dir)))
                .Select(dir => new InstalledApp(Path.GetFileName(dir), Path.GetFileName(dir), "Sandbox", "1.0", 1L << 20,
                    new DateTime(2026, 1, 1), "sandbox", dir))
                .Append(new InstalledApp("sandbox-store", "Sandbox Store App", "Sandbox", "2.0", 0,
                    new DateTime(2026, 3, 4), "", null, null, AppSource.Store, StoreSigned: true))
                .Append(new InstalledApp("sandbox-side", "Sandbox Side App", "Sandbox", "1.4", 0,
                    new DateTime(2026, 5, 6), "", null, null, AppSource.Store, StoreSigned: false)),
        ];

        public bool IsInstalled(InstalledApp app) => !_removed.Contains(app.Key);

        public async Task RunAsync(InstalledApp app, CancellationToken ct)
        {
            await Task.Delay(UninstallDelay, ct);
            _removed.Add(app.Key);
        }
    }
}
#endif
