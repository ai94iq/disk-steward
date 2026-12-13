namespace DiskSteward.Core.Optimize;

public interface IProcessRunner
{
    Task<int> RunAsync(string file, string arguments, CancellationToken ct);

    Task StartAsync(string file, string arguments);

    bool IsRunning(string name);
}
