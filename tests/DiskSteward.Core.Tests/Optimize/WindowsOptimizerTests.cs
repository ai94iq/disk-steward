using DiskSteward.Core.Optimize;

namespace DiskSteward.Core.Tests.Optimize;

public sealed class WindowsOptimizerTests
{
    private sealed class FakeRunner(int exitCode = 0) : IProcessRunner
    {
        public List<(string File, string Arguments)> Run { get; } = [];
        public List<(string File, string Arguments)> Started { get; } = [];
        public bool ShellIsRunning { get; set; } = true;

        public Task<int> RunAsync(string file, string arguments, CancellationToken ct)
        {
            Run.Add((file, arguments));
            return Task.FromResult(exitCode);
        }

        public Task StartAsync(string file, string arguments)
        {
            Started.Add((file, arguments));
            return Task.CompletedTask;
        }

        public bool IsRunning(string name) => ShellIsRunning;
    }

    [Fact]
    public async Task Flush_runs_ipconfig_with_the_flush_switch()
    {
        var runner = new FakeRunner();
        var result = await new WindowsOptimizer(runner).FlushDnsAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Ok);
        var call = Assert.Single(runner.Run);
        Assert.EndsWith("ipconfig.exe", call.File);
        Assert.Equal("/flushdns", call.Arguments);
    }

    [Fact]
    public async Task A_failed_flush_reports_the_exit_code()
    {
        var result = await new WindowsOptimizer(new FakeRunner(exitCode: 5)).FlushDnsAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Ok);
        Assert.Contains("5", result.Error);
    }

    [Fact]
    public async Task Restarting_the_shell_kills_explorer_then_starts_it()
    {
        var runner = new FakeRunner();
        var result = await new WindowsOptimizer(runner).RestartShellAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Ok);
        Assert.Equal("/f /im explorer.exe", Assert.Single(runner.Run).Arguments);
        Assert.EndsWith("explorer.exe", Assert.Single(runner.Started).File);
    }

    [Fact]
    public async Task A_shell_that_does_not_come_back_is_reported_as_failed()
    {
        var runner = new FakeRunner { ShellIsRunning = false };

        var result = await new WindowsOptimizer(runner).RestartShellAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Ok);
        Assert.Contains("Explorer", result.Error);
    }
}
