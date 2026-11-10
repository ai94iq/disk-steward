using DiskSteward.Core.Safety;

namespace DiskSteward.App.Common;

// One removal as the footer shows it: how many items have gone out of how many, the item
// Windows is on now, and a Stop that lands between batches. Shared by every page that removes.
public sealed partial class RecycleRun : ObservableObject
{
    private CancellationTokenSource? _stop;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsActive { get; set; }

    [ObservableProperty] public partial double Percent { get; set; }
    [ObservableProperty] public partial string? CountText { get; set; }
    [ObservableProperty] public partial string? CurrentPath { get; set; }

    public async Task<IReadOnlyList<RemovalResult>> RunAsync(SafeRemover remover, IReadOnlyList<string> paths, int batchSize)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        Percent = 0;
        CountText = Tr.Get("Common_RecycleChecking");
        CurrentPath = null;
        IsActive = true;
        try
        {
            var progress = new Progress<RecycleProgress>(Show);
            return await Task.Run(() => remover.Recycle(paths, progress, batchSize, stop.Token));
        }
        finally
        {
            _stop = null;
            IsActive = false;
            CurrentPath = null;
        }
    }

    [RelayCommand(CanExecute = nameof(IsActive))]
    private void Stop() => _stop?.Cancel();

    private void Show(RecycleProgress p)
    {
        if (!IsActive) return; // a late report after the run ended
        Percent = p.Total > 0 ? p.Done * 100.0 / p.Total : 0;
        CountText = Tr.Format("Common_RecycleCount", p.Done, p.Total);
        if (p.CurrentPath is { } path) CurrentPath = path;
    }
}
