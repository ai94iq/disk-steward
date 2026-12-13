using DiskSteward.App.Localization;
using DiskSteward.App.Features.Optimize;
using DiskSteward.App.Services;
using DiskSteward.Core.Optimize;
using NSubstitute;

namespace DiskSteward.App.Tests.Optimize;

public sealed class OptimizeViewModelTests
{
    private readonly IMaintenanceSteps _steps = Substitute.For<IMaintenanceSteps>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    private OptimizeViewModel Create()
    {
        _steps.FlushDnsAsync(Arg.Any<CancellationToken>()).Returns(new StepResult(true, null));
        _steps.RestartShellAsync(Arg.Any<CancellationToken>()).Returns(new StepResult(true, null));
        return new OptimizeViewModel(_steps, _dialogs, NullLogger<OptimizeViewModel>.Instance);
    }

    [Fact]
    public async Task Declining_the_confirmation_runs_nothing()
    {
        var vm = Create();
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(false);

        await vm.FlushDnsCommand.ExecuteAsync(null);

        await _steps.DidNotReceiveWithAnyArgs().FlushDnsAsync(TestContext.Current.CancellationToken);
        Assert.Null(vm.StatusText);
    }

    [Fact]
    public async Task Flushing_reports_what_happened()
    {
        var vm = Create();
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(true);

        await vm.FlushDnsCommand.ExecuteAsync(null);

        await _steps.Received(1).FlushDnsAsync(Arg.Any<CancellationToken>());
        Assert.Equal(Tr.Get("Optimize_DoneDns"), vm.StatusText);
        Assert.Single(vm.Activity);
        Assert.False(vm.Activity[0].IsProblem);
    }

    [Fact]
    public async Task A_failed_step_names_the_reason()
    {
        var vm = Create();
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(true);
        _steps.RestartShellAsync(Arg.Any<CancellationToken>()).Returns(new StepResult(false, "explorer missing"));

        await vm.RestartShellCommand.ExecuteAsync(null);

        Assert.Contains("explorer missing", vm.StatusText!);
        Assert.True(vm.Activity[0].IsProblem);
    }

    [Fact]
    public async Task The_page_cannot_start_a_second_step_while_one_runs()
    {
        var vm = Create();
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(true);
        var gate = new TaskCompletionSource<StepResult>();
        _steps.FlushDnsAsync(Arg.Any<CancellationToken>()).Returns(gate.Task);

        var run = vm.FlushDnsCommand.ExecuteAsync(null);

        Assert.False(vm.FlushDnsCommand.CanExecute(null));
        gate.SetResult(new StepResult(true, null));
        await run;
        Assert.True(vm.FlushDnsCommand.CanExecute(null));
    }
}
