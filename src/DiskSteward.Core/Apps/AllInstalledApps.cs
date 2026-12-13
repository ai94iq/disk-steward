namespace DiskSteward.Core.Apps;

// Registry apps and Store packages behind one list. An entry registered twice (per-user and
// machine) shows once, and IsInstalled asks every source, so a Store key never reads as gone.
public sealed class AllInstalledApps(IReadOnlyList<IInstalledApps> sources) : IInstalledApps
{
    public IReadOnlyList<InstalledApp> List() =>
        [.. sources.SelectMany(s => s.List())
            .GroupBy(a => (a.Name, a.Version))
            .Select(g => g.First())];

    public bool IsInstalled(InstalledApp app) => sources.Any(source => source.IsInstalled(app));
}
