namespace DiskSteward.Core.Leftovers;

public sealed record InstallerFile(string Path, long Size, DateTime DownloadedAt);
