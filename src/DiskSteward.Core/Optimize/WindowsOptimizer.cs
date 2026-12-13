namespace DiskSteward.Core.Optimize;

// The non-admin half of a maintenance tool: flush the DNS cache, and restart the Explorer shell
// so stale icons and locked shell files are let go. Nothing here needs elevation.
public sealed class WindowsOptimizer(IProcessRunner runner) : IMaintenanceSteps
{
    private static string Ipconfig => Path.Combine(Environment.SystemDirectory, "ipconfig.exe");

    private static string TaskKill => Path.Combine(Environment.SystemDirectory, "taskkill.exe");

    private static string Explorer => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    private static readonly TimeSpan ShellStartWait = TimeSpan.FromSeconds(2);

    public async Task<StepResult> FlushDnsAsync(CancellationToken ct)
    {
        var code = await runner.RunAsync(Ipconfig, "/flushdns", ct);
        return code == 0 ? new StepResult(true, null) : new StepResult(false, $"ipconfig exited {code}");
    }

    // taskkill reports 128 when Explorer was already gone; starting it again is still right.
    // The page only reports success once the shell is actually back.
    public async Task<StepResult> RestartShellAsync(CancellationToken ct)
    {
        await runner.RunAsync(TaskKill, "/f /im explorer.exe", ct);
        await runner.StartAsync(Explorer, "");
        await Task.Delay(ShellStartWait, ct);
        return runner.IsRunning("explorer") ? new StepResult(true, null) : new StepResult(false, "Explorer did not come back.");
    }
}
