using DiskSteward.Core.Purge;

namespace DiskSteward.App.Features.Purge;

public sealed partial class PurgeRow(PurgeArtifact artifact) : ObservableObject
{
    public PurgeArtifact Artifact { get; } = artifact;
    public string Kind { get; } = artifact.Kind;
    public string SizeText { get; } = Localization.SizeText.Format(artifact.Size);
    public string Project { get; } = artifact.Project;
    public long Bytes => Artifact.Size;

    [ObservableProperty] public partial bool IsSelected { get; set; }
}
