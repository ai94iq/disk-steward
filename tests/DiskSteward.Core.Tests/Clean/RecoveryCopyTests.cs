using DiskSteward.Core.Clean;

namespace DiskSteward.Core.Tests.Clean;

public sealed class RecoveryCopyTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("disksteward-recovery-").FullName;
    private readonly string _backup = Path.Combine(Directory.CreateTempSubdirectory("disksteward-backup-").FullName, "recovery");

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        Directory.Delete(Path.GetDirectoryName(_backup)!, recursive: true);
    }

    private string Source(string name, int bytes)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, new byte[bytes]);
        return path;
    }

    [Fact]
    public void A_file_is_copied_with_its_bytes()
    {
        var source = Source("chat.jsonl", 128);
        var result = new RecoveryCopy(_backup).Copy([source], new DateTime(2026, 12, 13, 9, 30, 0));

        Assert.True(result.Complete);
        Assert.Equal(128, result.Bytes);
        Assert.Equal(128, new FileInfo(Directory.EnumerateFiles(result.Folder).Single()).Length);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void A_folder_is_copied_with_what_it_holds()
    {
        var folder = Path.Combine(_root, "workspace");
        Directory.CreateDirectory(Path.Combine(folder, "nested"));
        File.WriteAllBytes(Path.Combine(folder, "a.txt"), new byte[10]);
        File.WriteAllBytes(Path.Combine(folder, "nested", "b.txt"), new byte[5]);

        var result = new RecoveryCopy(_backup).Copy([folder], DateTime.Now);

        Assert.Equal(15, result.Bytes);
        Assert.True(File.Exists(Path.Combine(result.Folder, "000-workspace", "nested", "b.txt")));
    }

    [Fact]
    public void Past_the_cap_the_rest_is_skipped_and_reported()
    {
        var first = Source("first.jsonl", 8);
        var second = Source("second.jsonl", 8);

        var result = new RecoveryCopy(_backup, limitBytes: 10).Copy([first, second], DateTime.Now);

        Assert.False(result.Complete);
        Assert.Equal(second, Assert.Single(result.Skipped));
        Assert.Single(Directory.EnumerateFiles(result.Folder));
    }

    [Fact]
    public void A_missing_source_is_reported_for_its_item()
    {
        var result = new RecoveryCopy(_backup).Copy([Path.Combine(_root, "gone.jsonl")], DateTime.Now);

        Assert.False(result.Complete);
        Assert.Equal(0, result.Copied);
    }
}
