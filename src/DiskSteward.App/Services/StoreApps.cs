using System.Runtime.Versioning;
using DiskSteward.Core.Apps;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace DiskSteward.App.Services;

// The Store packages Windows installed for this user, behind the same list the registry apps use.
// System packages and frameworks are left out: Settings shows them apart, and removing one is not
// a thing a cleanup tool should offer.
[SupportedOSPlatform("windows10.0.19041.0")]
public sealed class StoreApps(ILogger<StoreApps> log) : IInstalledApps
{
    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    public IReadOnlyList<InstalledApp> List()
    {
        try
        {
            return [.. new PackageManager().FindPackagesForUser(string.Empty)
                .Where(IsUserApp)
                .Select(ToApp)
                .OfType<InstalledApp>()];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.LogWarning(ex, "Store packages could not be listed");
            return [];
        }
    }

    public bool IsInstalled(InstalledApp app)
    {
        try
        {
            return new PackageManager().FindPackageForUser(string.Empty, app.Key) is not null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    // Every package the user can remove, not only Store-signed ones: SignatureKind says who
    // signed the package, so a sideloaded MSIX would otherwise be missing from the list.
    private static bool IsUserApp(Package package) =>
        !package.IsFramework
        && !package.IsResourcePackage
        && package.InstalledLocation is { } location
        && !location.Path.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase);

    private static InstalledApp? ToApp(Package package)
    {
        try
        {
            var version = package.Id.Version;
            var name = string.IsNullOrWhiteSpace(package.DisplayName) ? package.Id.Name : package.DisplayName;
            return StoreApp.Create(
                package.Id.FullName,
                name,
                package.PublisherDisplayName,
                $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}",
                package.InstalledLocation.Path,
                package.InstalledDate.DateTime,
                storeSigned: package.SignatureKind == PackageSignatureKind.Store);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
