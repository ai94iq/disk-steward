using DiskSteward.Core.Safety;

namespace DiskSteward.Core.Clean;

public sealed record RecoveryResult(string Folder, int Copied, long Bytes, IReadOnlyList<string> Skipped)
{
    public bool Complete => Skipped.Count == 0;
}

// Copies what is about to leave into a dated folder first, so an AI chat log can be read again
// after it left the Recycle Bin. Links are never followed, and the copy stops at the byte cap;
// anything past it is reported back so the caller can leave that item in place.
public sealed class RecoveryCopy(string root, long limitBytes = 2L << 30)
{
    public RecoveryResult Copy(IReadOnlyList<string> paths, DateTime stamp)
    {
        var folder = Path.Combine(root, stamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        var skipped = new List<string>();
        var copied = 0;
        long bytes = 0;
        foreach (var path in paths)
        {
            var size = SizeOf(path);
            if (size < 0 || bytes + size > limitBytes)
            {
                skipped.Add(path);
                continue;
            }
            try
            {
                bytes += CopyOne(path, folder, copied);
                copied++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                skipped.Add(path);
            }
        }
        return new RecoveryResult(folder, copied, bytes, skipped);
    }

    private static long CopyOne(string path, string folder, int index)
    {
        Directory.CreateDirectory(folder);
        var name = $"{index:D3}-{Path.GetFileName(path)}";
        if (File.Exists(path))
        {
            File.Copy(path, Path.Combine(folder, name), overwrite: true);
            return new FileInfo(path).Length;
        }
        return CopyFolder(path, Path.Combine(folder, name));
    }

    private static long CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);
        long bytes = 0;
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
            bytes += new FileInfo(file).Length;
        }
        foreach (var folder in Directory.EnumerateDirectories(source))
        {
            if (!LocalPath.IsOnLocalDrive(folder) || LocalPath.CrossesLink(folder)) continue;
            bytes += CopyFolder(folder, Path.Combine(target, Path.GetFileName(folder)));
        }
        return bytes;
    }

    // -1 when the source is gone, so the caller can report the item instead of counting it.
    private static long SizeOf(string path)
    {
        if (File.Exists(path)) return new FileInfo(path).Length;
        if (!Directory.Exists(path)) return -1;
        return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Where(file => !LocalPath.CrossesLink(file))
            .Sum(file => new FileInfo(file).Length);
    }
}
