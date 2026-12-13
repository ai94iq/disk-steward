namespace DiskSteward.Core.Purge;

public sealed record PurgeArtifact(string Path, string Kind, string Project, long Size);
