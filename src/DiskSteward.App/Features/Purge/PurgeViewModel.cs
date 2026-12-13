using System.Collections.ObjectModel;
using System.ComponentModel;
using DiskSteward.Core.Analyze;
using DiskSteward.Core.Purge;
using DiskSteward.Core.Safety;

namespace DiskSteward.App.Features.Purge;

// Scans one folder the user picks for project build output. Every row is unticked, and ticked
// rows go to the Recycle Bin through the same guard as every other removal.
public sealed partial class PurgeViewModel : PageViewModel
{
    private readonly PurgeScanner _scanner;
    private readonly SafeRemover _remover;
    private readonly IDialogService _dialogs;
    private readonly ILogger _log;

    public PurgeViewModel(PurgeScanner scanner, SafeRemover remover, IDialogService dialogs, PurgeOptions options,
        ILogger<PurgeViewModel> log) : base(log)
    {
        _scanner = scanner;
        _remover = remover;
        _dialogs = dialogs;
        _log = log;
        Folder = options.StartFolder;
    }

    [ObservableProperty] public partial string? Folder { get; set; }
    [ObservableProperty] public partial string? StatusText { get; set; }
    [ObservableProperty] public partial bool IsScanning { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecycleCommand))]
    public partial int SelectedCount { get; set; }

    [ObservableProperty] public partial string? SelectedText { get; set; }

    public ObservableCollection<PurgeRow> Artifacts { get; } = [];

    public ActivityLog Activity { get; } = [];

    [RelayCommand]
    private async Task BrowseAsync()
    {
        if (await _dialogs.PickFolderAsync(Tr.Get("Purge_Pick")) is not { } folder) return;
        Folder = folder;
        await ReloadCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private Task RescanAsync() => ReloadCommand.ExecuteAsync(null);

    protected override async Task<bool> LoadCoreAsync(CancellationToken ct)
    {
        Clear();
        if (Folder is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            StatusText = Tr.Get("Purge_Hint");
            return false;
        }
        IsScanning = true;
        StatusText = Tr.Get("Purge_Scanning");
        try
        {
            var progress = new ScanProgress();
            var found = await Task.Run(() => _scanner.Scan(folder, progress, ct), ct);
            foreach (var artifact in found)
            {
                var row = new PurgeRow(artifact);
                row.PropertyChanged += OnRowChanged;
                Artifacts.Add(row);
            }
            StatusText = Tr.Format("Purge_Found", found.Count, Localization.SizeText.Format(found.Sum(a => a.Size)));
            Activity.Add(StatusText);
            return found.Count > 0;
        }
        finally
        {
            IsScanning = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRecycle))]
    private async Task RecycleAsync()
    {
        var picked = Artifacts.Where(row => row.IsSelected).ToList();
        if (!await _dialogs.ConfirmAsync(Tr.Format("Analyze_Confirm", picked.Count, Localization.SizeText.Format(picked.Sum(r => r.Bytes))))) return;
        var results = await Task.Run(() => _remover.Recycle(picked.Select(row => row.Artifact.Path)));
        foreach (var result in results)
            _log.LogInformation("Purge recycle {Path}: {Outcome} {Error}", result.Path, result.Outcome, result.Error);
        Activity.AddRemovals(results);
        var gone = SafeRemover.GoneCheck(results);
        foreach (var row in picked.Where(row => gone(row.Artifact.Path)).ToList()) Remove(row);
        UpdateSelection();
        MarkQuietLoadCompleted(Artifacts.Count > 0);
    }

    private bool CanRecycle() => SelectedCount > 0;
    private void Remove(PurgeRow row)
    {
        row.PropertyChanged -= OnRowChanged;
        Artifacts.Remove(row);
    }

    private void Clear()
    {
        foreach (var row in Artifacts) row.PropertyChanged -= OnRowChanged;
        Artifacts.Clear();
        SelectedCount = 0;
        SelectedText = null;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PurgeRow.IsSelected)) UpdateSelection();
    }

    private void UpdateSelection()
    {
        var picked = Artifacts.Where(row => row.IsSelected).ToList();
        SelectedCount = picked.Count;
        SelectedText = Tr.Format("Purge_Selected", SelectedCount, Localization.SizeText.Format(picked.Sum(row => row.Bytes)));
    }
}
