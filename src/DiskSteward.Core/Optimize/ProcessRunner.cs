using System.Diagnostics;

namespace DiskSteward.Core.Optimize;

public sealed class ProcessRunner : IProcessRunner
{
    public Task<int> RunAsync(string file, string arguments, CancellationToken ct) => Task.Run(() =>
    {
        using var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false, CreateNoWindow = true })
            ?? throw new InvalidOperationException($"Could not start {file}");
        process.WaitForExit();
        return process.ExitCode;
    }, ct);

    public Task StartAsync(string file, string arguments)
    {
        Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true });
        return Task.CompletedTask;
    }

    public bool IsRunning(string name)
    {
        var processes = Process.GetProcessesByName(name);
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }
}
