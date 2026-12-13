using System.Diagnostics;

namespace DiskSteward.App.Services;

public sealed class SettingsLauncher : ISettingsLauncher
{
    public void OpenInstalledApps() =>
        Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true });
}
