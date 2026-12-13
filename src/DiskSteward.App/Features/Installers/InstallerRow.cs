using DiskSteward.Core.Leftovers;

namespace DiskSteward.App.Features.Installers;

public sealed partial class InstallerRow(InstallerFile file, DateTime now) : ObservableObject
{
    public InstallerFile File { get; } = file;
    public string Name { get; } = Path.GetFileName(file.Path);
    public string SizeText { get; } = Localization.SizeText.Format(file.Size);
    public string AgeText { get; } = now.Date == file.DownloadedAt.Date
        ? Tr.Get("Installers_Today")
        : Tr.Format("Installers_Age", (int)(now.Date - file.DownloadedAt.Date).TotalDays);
    public long Bytes => File.Size;

    [ObservableProperty] public partial bool IsSelected { get; set; }
}
