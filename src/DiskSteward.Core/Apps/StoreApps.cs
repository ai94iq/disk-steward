namespace DiskSteward.Core.Apps;

// A Store package as Windows reports it, mapped to the same shape the Apps page uses. Windows
// removes a Store app through Settings, not a vendor uninstaller, so UninstallString is empty.
public static class StoreApp
{
    public static InstalledApp Create(string key, string name, string? publisher, string? version, string? location, DateTime? installed,
        bool storeSigned = true) =>
        new(key, name, publisher, version, 0, installed, "", location, null, AppSource.Store, storeSigned);
}
