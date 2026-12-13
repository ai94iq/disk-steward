using DiskSteward.Core.Leftovers;

namespace DiskSteward.Core.Tests.Leftovers;

public sealed class InstallerScannerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("disksteward-installers-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string File(string folder, string name, int bytes, DateTime? written = null)
    {
        var path = Path.Combine(_root, folder);
        Directory.CreateDirectory(path);
        var file = Path.Combine(path, name);
        System.IO.File.WriteAllBytes(file, new byte[bytes]);
        if (written is { } stamp) System.IO.File.SetLastWriteTime(file, stamp);
        return file;
    }

    private IReadOnlyList<InstallerFile> Scan(string folder) => new InstallerScanner().Scan([Path.Combine(_root, folder)]);

    [Fact]
    public void Installers_in_the_folder_are_reported_by_size()
    {
        File("Downloads", "setup.msi", 2048);
        File("Downloads", "tool.exe", 1024);

        var found = Scan("Downloads");

        Assert.Equal(3072, found.Sum(f => f.Size));
        Assert.Equal(2, found.Count);
    }

    [Fact]
    public void Non_installer_files_are_left_out()
    {
        File("Downloads", "notes.txt", 10);
        File("Downloads", "photo.png", 10);

        Assert.Empty(Scan("Downloads"));
    }

    [Fact]
    public void A_nested_installer_is_not_listed()
    {
        File(Path.Combine("Downloads", "old"), "setup.exe", 10);

        Assert.Empty(Scan("Downloads"));
    }

    [Fact]
    public void Newest_download_comes_first()
    {
        File("Downloads", "old.msi", 10, new DateTime(2024, 1, 1));
        File("Downloads", "new.msi", 10, new DateTime(2026, 6, 1));

        var found = Scan("Downloads");

        Assert.Equal(["new.msi", "old.msi"], found.Select(f => Path.GetFileName(f.Path)));
    }

    [Fact]
    public void A_missing_folder_is_skipped()
    {
        Assert.Empty(new InstallerScanner().Scan([Path.Combine(_root, "nowhere")]));
    }
}
