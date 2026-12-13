namespace DiskSteward.Core.Optimize;

public interface IMaintenanceSteps
{
    Task<StepResult> FlushDnsAsync(CancellationToken ct);

    Task<StepResult> RestartShellAsync(CancellationToken ct);
}
