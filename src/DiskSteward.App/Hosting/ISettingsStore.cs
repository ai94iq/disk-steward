namespace DiskSteward.App.Hosting;

public interface ISettingsStore
{
    void Save(AppSettings settings);
}
