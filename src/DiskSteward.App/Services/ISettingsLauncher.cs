namespace DiskSteward.App.Services;

// Windows Settings is where a Store app is removed; the app opens that page rather than
// removing a package behind the user's back.
public interface ISettingsLauncher
{
    void OpenInstalledApps();
}
