using DiskSteward.Core.Optimize;

namespace DiskSteward.App.Features.Optimize;

// The non-admin maintenance steps, each behind its own confirmation. This page never deletes
// anything: the DNS cache and the shell rebuild themselves.
public sealed partial class OptimizeViewModel(IMaintenanceSteps steps, IDialogService dialogs, ILogger<OptimizeViewModel> log)
    : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FlushDnsCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestartShellCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty] public partial string? StatusText { get; set; }

    public ActivityLog Activity { get; } = [];

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task FlushDnsAsync() => RunAsync(
        Tr.Get("Optimize_ConfirmDns"),
        Tr.Get("Optimize_DoneDns"),
        steps.FlushDnsAsync);

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RestartShellAsync() => RunAsync(
        Tr.Get("Optimize_ConfirmShell"),
        Tr.Get("Optimize_DoneShell"),
        steps.RestartShellAsync);

    private bool CanRun() => !IsBusy;

    private async Task RunAsync(string question, string done, Func<CancellationToken, Task<StepResult>> step)
    {
        if (!await dialogs.ConfirmAsync(question)) return;
        IsBusy = true;
        try
        {
            var result = await step(CancellationToken.None);
            StatusText = result.Ok ? done : Tr.Format("Optimize_Failed", result.Error);
            Activity.Add(StatusText, isProblem: !result.Ok);
            if (!result.Ok) log.LogWarning("Optimize step failed: {Error}", result.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
