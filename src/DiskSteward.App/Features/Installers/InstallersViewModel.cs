using System.Collections.ObjectModel;
using System.ComponentModel;
using DiskSteward.Core.Leftovers;
using DiskSteward.Core.Safety;

namespace DiskSteward.App.Features.Installers;

// Installer files sitting in Downloads and on the Desktop. Read-only until one is ticked and
// confirmed; nothing is ticked here.
public sealed partial class InstallersViewModel : PageViewModel
{
    private readonly InstallerScanner _scanner;
    private readonly SafeRemover _remover;
    private readonly IDialogService _dialogs;
    private readonly ILogger _log;

    public InstallersViewModel(InstallerScanner scanner, SafeRemover remover, IDialogService dialogs, InstallerFolders folders,
        ILogger<InstallersViewModel> log) : base(log)
    {
        _scanner = scanner;
        _remover = remover;
        _dialogs = dialogs;
        _log = log;
        Folders = folders.All;
    }

    public IReadOnlyList<string> Folders { get; init; }

    [ObservableProperty] public partial string? Summary { get; set; }
    [ObservableProperty] public partial string? StatusText { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecycleCommand))]
    public partial int SelectedCount { get; set; }

    [ObservableProperty] public partial string? SelectedText { get; set; }

    public ObservableCollection<InstallerRow> Files { get; } = [];

    public ActivityLog Activity { get; } = [];

    protected override async Task<bool> LoadCoreAsync(CancellationToken ct)
    {
        Clear();
        var now = DateTime.Now;
        var found = await Task.Run(() => _scanner.Scan(Folders), ct);
        foreach (var file in found)
        {
            var row = new InstallerRow(file, now);
            row.PropertyChanged += OnRowChanged;
            Files.Add(row);
        }
        Summary = Tr.Format("Installers_Count", found.Count, Localization.SizeText.Format(found.Sum(f => f.Size)));
        return found.Count > 0;
    }

    [RelayCommand(CanExecute = nameof(CanRecycle))]
    private async Task RecycleAsync()
    {
        var picked = Files.Where(row => row.IsSelected).ToList();
        if (!await _dialogs.ConfirmAsync(Tr.Format("Analyze_Confirm", picked.Count, Localization.SizeText.Format(picked.Sum(r => r.Bytes))))) return;
        var results = await Task.Run(() => _remover.Recycle(picked.Select(row => row.File.Path)));
        foreach (var result in results)
            _log.LogInformation("Installer recycle {Path}: {Outcome} {Error}", result.Path, result.Outcome, result.Error);
        Activity.AddRemovals(results);
        var gone = SafeRemover.GoneCheck(results);
        foreach (var row in picked.Where(row => gone(row.File.Path)).ToList()) Remove(row);
        Summary = Tr.Format("Installers_Count", Files.Count, Localization.SizeText.Format(Files.Sum(row => row.Bytes)));
        UpdateSelection();
        MarkQuietLoadCompleted(Files.Count > 0);
    }

    private bool CanRecycle() => SelectedCount > 0;

    private void Remove(InstallerRow row)
    {
        row.PropertyChanged -= OnRowChanged;
        Files.Remove(row);
    }

    private void Clear()
    {
        foreach (var row in Files) row.PropertyChanged -= OnRowChanged;
        Files.Clear();
        Summary = null;
        SelectedCount = 0;
        SelectedText = null;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InstallerRow.IsSelected)) UpdateSelection();
    }

    private void UpdateSelection()
    {
        var picked = Files.Where(row => row.IsSelected).ToList();
        SelectedCount = picked.Count;
        SelectedText = Tr.Format("Installers_Selected", SelectedCount, Localization.SizeText.Format(picked.Sum(row => row.Bytes)));
    }
}
