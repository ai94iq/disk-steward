using DiskSteward.Core.Safety;

namespace DiskSteward.Core.Leftovers;

// Installers sitting in the folders people download to. Top level only: a file already filed
// away in a subfolder is the user's own arrangement. Read-only.
public sealed class InstallerScanner
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".msu", ".iso",
    };

    public IReadOnlyList<InstallerFile> Scan(IReadOnlyList<string> folders)
    {
        var found = new List<InstallerFile>();
        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder) || !LocalPath.IsOnLocalDrive(folder) || LocalPath.CrossesLink(folder)) continue;
            try
            {
                found.AddRange(Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly)
                    .Where(file => Extensions.Contains(Path.GetExtension(file)))
                    .Select(file => new FileInfo(file))
                    .Select(file => new InstallerFile(file.FullName, file.Length, file.LastWriteTime))
                    .Where(file => file.Size > 0));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
        }
        return [.. found.OrderByDescending(file => file.DownloadedAt)];
    }
}
