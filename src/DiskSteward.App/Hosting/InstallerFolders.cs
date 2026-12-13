namespace DiskSteward.App.Hosting;

public sealed record InstallerFolders(IReadOnlyList<string> All)
{
    public static InstallerFolders ForCurrentUser() =>
        new([
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        ]);
}
