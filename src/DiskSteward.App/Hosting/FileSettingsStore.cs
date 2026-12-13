namespace DiskSteward.App.Hosting;

public sealed class FileSettingsStore : ISettingsStore
{
    public void Save(AppSettings settings) => SettingsStore.Save(settings);
}
