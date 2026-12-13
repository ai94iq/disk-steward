using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using DiskSteward.Core.Analyze;
using DiskSteward.Core.Clean;
using DiskSteward.Core.Safety;

namespace DiskSteward.App.Features.Clean;

// Scans every clean rule when the page opens and shows what each holds, grouped by category.
// Nothing is ticked for the user; ticked targets go to the Recycle Bin after a confirmation.
public sealed partial class CleanViewModel : PageViewModel
{
    private const int Parallelism = 4;
    private readonly CleanScanner _scanner;
    private readonly IReadOnlyList<CleanTarget> _targets;
    private readonly SafeRemover _remover;
    private readonly IDialogService _dialogs;
    private readonly RecoveryCopy _recovery;
    private readonly ILogger _log;

    public CleanViewModel(CleanScanner scanner, IReadOnlyList<CleanTarget> targets, SafeRemover remover,
        IDialogService dialogs, RecoveryCopy recovery, ILogger<CleanViewModel> log) : base(log)
    {
        _scanner = scanner;
        _targets = targets;
        _remover = remover;
        _dialogs = dialogs;
        _recovery = recovery;
        _log = log;
        EmptyText = Tr.Get("Clean_Nothing");
    }

    public TimeSpan RefreshInterval { get; init; } = TimeSpan.FromMilliseconds(200);

    [ObservableProperty] public partial bool IsScanning { get; set; }
    [ObservableProperty] public partial string? ScanningText { get; set; }
    [ObservableProperty] public partial string? CurrentFolder { get; set; }
    [ObservableProperty] public partial string? ElapsedText { get; set; }
    [ObservableProperty] public partial string? CountersText { get; set; }
    [ObservableProperty] public partial long TotalBytes { get; set; }
    [ObservableProperty] public partial string? TotalText { get; set; }

    // After a scan: the total, how it splits into safe and review-first, the scan summary.
    [ObservableProperty] public partial string? Headline { get; set; }
    [ObservableProperty] public partial string? SafeText { get; set; }
    [ObservableProperty] public partial string? ReviewText { get; set; }
    [ObservableProperty] public partial string? ScanSummary { get; set; }
    [ObservableProperty] public partial string EmptyText { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecycleSelectedCommand))]
    public partial int SelectedCount { get; set; }

    [ObservableProperty] public partial long SelectedBytes { get; set; }
    [ObservableProperty] public partial string? SelectedText { get; set; }

    // While ticked items move to the Recycle Bin: the footer says so and the button waits.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecycleSelectedCommand))]
    public partial bool IsRecycling { get; set; }

    public ObservableCollection<CleanCategoryRow> Categories { get; } = [];

    public ActivityLog Activity { get; } = [];

    public RecycleRun Recycling { get; } = new();

    protected override async Task<bool> LoadCoreAsync(CancellationToken ct)
    {
        Clear();
        var progress = new ScanProgress();
        var arrived = new ConcurrentQueue<CleanFinding>();
        var clock = Stopwatch.StartNew();
        var current = new ConcurrentDictionary<string, byte>();
        IsScanning = true;
        ScanSummary = null;
        Activity.Add(Tr.Get("Clean_LogStarted"));
        try
        {
            var work = Task.Run(() => Parallel.ForEach(_targets, new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = ct },
                target =>
                {
                    current[target.Id] = 0;
                    try { arrived.Enqueue(_scanner.Scan(target, progress, DateTime.Now, ct)); }
                    finally { current.TryRemove(target.Id, out _); }
                }), ct);
            while (true)
            {
                var finished = work.IsCompleted;
                Apply(arrived);
                ScanningText = current.Keys.FirstOrDefault() is { } id ? Tr.Format("Clean_Scanning", Label(id)) : null;
                CurrentFolder = progress.CurrentFolder;
                ElapsedText = Tr.Format("Analyze_Elapsed", clock.Elapsed);
                CountersText = Tr.Format("Analyze_Counters", progress.Files, progress.Folders, SizeText.Format(progress.Bytes));
                if (finished) break;
                await Task.Delay(RefreshInterval, ct);
            }
            await work;
            Activity.Add(Tr.Format("Clean_LogDone", clock.Elapsed, TotalText ?? SizeText.Format(0), Categories.Sum(c => c.Targets.Count)));
            ScanSummary = Tr.Format("Clean_Scanned", _targets.Count, clock.Elapsed);
        }
        finally
        {
            IsScanning = false;
            ScanningText = null;
            CurrentFolder = null;
        }
        return Categories.Count > 0;
    }

    [RelayCommand]
    private Task RescanAsync() => ReloadCommand.ExecuteAsync(null);

    [RelayCommand(CanExecute = nameof(CanRecycle))]
    private async Task RecycleSelectedAsync()
    {
        var picked = Categories.SelectMany(c => c.Targets).Where(t => t.IsSelected).ToList();
        var items = picked.SelectMany(t => t.Finding.Items).ToList();
        var confirmed = await _dialogs.ConfirmAsync(Tr.Format("Clean_Confirm", items.Count, SizeText.Format(items.Sum(i => i.Size))));
        if (!confirmed) return;

        IReadOnlyList<RemovalResult> results;
        IsRecycling = true;
        try
        {
            var keep = await CopyChatsAsync(picked, [.. items.Select(i => i.Path)]);
            results = await Recycling.RunAsync(_remover, keep, SafeRemover.ManyFilesBatch);
        }
        finally
        {
            IsRecycling = false;
        }
        foreach (var result in results)
            _log.LogInformation("Clean recycle {Path}: {Outcome} {Error}", result.Path, result.Outcome, result.Error);
        Activity.AddRemovals(results);
        RemoveRecycled(picked, results);
        UpdateTotals();
        UpdateSelection();
        MarkQuietLoadCompleted(Categories.Count > 0);
    }

    // A chat log is a record, not a cache, so it is copied to the recovery folder before the
    // Recycle Bin. An item the copy could not take stays where it is.
    private async Task<IReadOnlyList<string>> CopyChatsAsync(IReadOnlyList<CleanTargetRow> picked, IReadOnlyList<string> paths)
    {
        var chats = picked.Where(t => t.Finding.Target.Category == CleanCategory.AiTools)
            .SelectMany(t => t.Finding.Items).Select(i => i.Path).ToList();
        if (chats.Count == 0) return paths;
        var copy = await Task.Run(() => _recovery.Copy(chats, DateTime.Now));
        if (copy.Copied > 0)
            Activity.Add(Tr.Format("Clean_LogRecovered", copy.Copied, SizeText.Format(copy.Bytes), copy.Folder));
        if (copy.Skipped.Count == 0) return paths;
        Activity.Add(Tr.Format("Clean_LogRecoverySkipped", copy.Skipped.Count), isProblem: true);
        return [.. paths.Except(copy.Skipped)];
    }

    // What went leaves the list; a place that kept some items shows only those. No rescan.
    private void RemoveRecycled(IReadOnlyList<CleanTargetRow> picked, IReadOnlyList<RemovalResult> results)
    {
        var gone = SafeRemover.GoneCheck(results);
        foreach (var target in picked)
        {
            var category = Categories.First(c => c.Targets.Contains(target));
            target.PropertyChanged -= OnRowChanged;
            category.Remove(target);
            var left = target.Finding.Items.Where(i => !gone(i.Path)).ToList();
            if (left.Count > 0)
            {
                var row = new CleanTargetRow(target.Finding with { Items = left }, target.Label);
                row.PropertyChanged += OnRowChanged;
                category.Add(row);
            }
            else if (category.Targets.Count == 0)
            {
                Categories.Remove(category);
            }
        }
    }

    private bool CanRecycle() => SelectedCount > 0 && !IsRecycling;

    private void Apply(ConcurrentQueue<CleanFinding> arrived)
    {
        var any = false;
        while (arrived.TryDequeue(out var finding))
        {
            if (finding.Items.Count == 0) continue;

            var row = new CleanTargetRow(finding, Label(finding.Target.Id));
            row.PropertyChanged += OnRowChanged;
            CategoryFor(finding.Target.Category).Add(row);
            any = true;
        }
        if (any) UpdateTotals();
    }

    // The summary and each group's bars, from what the list holds now.
    private void UpdateTotals()
    {
        TotalBytes = Categories.Sum(c => c.Bytes);
        TotalText = SizeText.Format(TotalBytes);
        var review = Categories.Where(c => !c.IsSafe).Sum(c => c.Bytes);
        Headline = Tr.Format("Clean_Headline", TotalText, Categories.Sum(c => c.Targets.Count));
        SafeText = Tr.Format("Clean_SafeAmount", SizeText.Format(TotalBytes - review));
        ReviewText = review > 0 ? Tr.Format("Clean_ReviewAmount", SizeText.Format(review)) : null;
        // Bars compare places within their own group; one huge cache elsewhere would flatten them.
        foreach (var category in Categories.Where(c => c.Targets.Count > 0))
        {
            var largest = category.Targets.Max(t => t.Bytes);
            foreach (var target in category.Targets) target.Share = largest > 0 ? target.Bytes * 100.0 / largest : 0;
        }
    }

    // Categories keep the enum order (System first) whatever order the scan finishes in.
    private CleanCategoryRow CategoryFor(CleanCategory category)
    {
        var existing = Categories.FirstOrDefault(c => c.Category == category);
        if (existing is not null) return existing;
        var row = new CleanCategoryRow(category);
        var at = Categories.TakeWhile(c => c.Category < category).Count();
        Categories.Insert(at, row);
        return row;
    }

    private void Clear()
    {
        foreach (var target in Categories.SelectMany(c => c.Targets)) target.PropertyChanged -= OnRowChanged;
        Categories.Clear();
        TotalBytes = 0;
        TotalText = null;
        Headline = null;
        SafeText = null;
        ReviewText = null;
        UpdateSelection();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CleanTargetRow.IsSelected)) UpdateSelection();
    }

    private void UpdateSelection()
    {
        var picked = Categories.SelectMany(c => c.Targets).Where(t => t.IsSelected).ToList();
        SelectedCount = picked.Count;
        SelectedBytes = picked.Sum(t => t.Bytes);
        SelectedText = Tr.Format("Clean_Selected", SelectedCount, SizeText.Format(SelectedBytes));
    }

    private static string Label(string id) => Tr.Get($"Clean_Target_{id}");
}
