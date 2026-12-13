using System.Windows.Media;
using DiskSteward.Core.Apps;

namespace DiskSteward.App.Features.Apps;

public sealed partial class AppRow(InstalledApp app, IDateFormatter dates) : ObservableObject
{
    public InstalledApp App { get; } = app;
    public string Name => App.Name;
    public bool IsStore => App.Source == AppSource.Store;

    public string Detail { get; } = string.Join(", ",
        new[] { app.Publisher, app.Version, Badge(app) }.Where(s => !string.IsNullOrEmpty(s)));

    // Many installers report neither; an empty cell would read as a failed load.
    public bool HasSize => App.SizeBytes > 0;
    public bool HasDate => App.InstallDate is not null;
    public string SizeText { get; } = app.SizeBytes > 0 ? Localization.SizeText.Format(app.SizeBytes) : Tr.Get("Apps_NotReported");
    public string DateText { get; } = DateTextOf(app, dates);

    // Filled in the background after the list shows; until then the row has the generic icon.
    [ObservableProperty] public partial ImageSource? Icon { get; set; }

    // SignatureKind says who signed the package, so a sideloaded MSIX shows as a package rather
    // than claiming to come from the Store.
    private static string Badge(InstalledApp app) => app.Source == AppSource.Store
        ? Tr.Get(app.StoreSigned ? "Apps_Store" : "Apps_Package")
        : "";

    // For a package the date is installed or last updated, and an update resets it.
    private static string DateTextOf(InstalledApp app, IDateFormatter dates)
    {
        if (app.InstallDate is not { } date) return Tr.Get("Apps_NotReported");
        var text = dates.Format(DateOnly.FromDateTime(date), DatePrecision.Day);
        return app.Source == AppSource.Store ? Tr.Format("Apps_UpdatedOn", text) : text;
    }
}
