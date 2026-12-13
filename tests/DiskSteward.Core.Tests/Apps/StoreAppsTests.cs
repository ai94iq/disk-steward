using DiskSteward.Core.Apps;

namespace DiskSteward.Core.Tests.Apps;

public sealed class StoreAppsTests
{
    private static InstalledApp Store() =>
        StoreApp.Create("pkg", "Photos", "Microsoft", "1.0", @"C:Program FilesWindowsAppsPhotos", new DateTime(2025, 4, 2));

    [Fact]
    public void A_store_app_says_it_came_from_the_store()
    {
        var app = Store();

        Assert.Equal(AppSource.Store, app.Source);
        Assert.Equal("", app.UninstallString);
        Assert.Equal(new DateTime(2025, 4, 2), app.InstallDate);
    }

    [Fact]
    public void A_registry_app_is_the_default_source()
    {
        var app = new InstalledApp("k", "Tool", null, null, 1, null, "u", null);

        Assert.Equal(AppSource.Registry, app.Source);
    }

    [Fact]
    public void The_same_app_in_two_sources_shows_once()
    {
        IInstalledApps registry = new FixedSource([new InstalledApp("k", "Tool", null, "1.0", 1, null, "u", null)]);
        IInstalledApps store = new FixedSource([new InstalledApp("p", "Tool", null, "1.0", 0, null, "", null, null, AppSource.Store)]);

        var apps = new AllInstalledApps([registry, store]).List();

        Assert.Single(apps);
    }

    [Fact]
    public void An_entry_counts_as_installed_while_any_source_lists_it()
    {
        var app = Store();
        IInstalledApps registry = new FixedSource([]);
        IInstalledApps store = new FixedSource([app]);

        Assert.True(new AllInstalledApps([registry, store]).IsInstalled(app));
    }

    private sealed class FixedSource(IReadOnlyList<InstalledApp> apps) : IInstalledApps
    {
        public IReadOnlyList<InstalledApp> List() => apps;

        public bool IsInstalled(InstalledApp app) => apps.Contains(app);
    }
}
