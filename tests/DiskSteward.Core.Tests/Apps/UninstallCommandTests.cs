using DiskSteward.Core.Apps;

namespace DiskSteward.Core.Tests.Apps;

public sealed class UninstallCommandTests
{
    [Fact]
    public void Environment_variables_in_the_registered_command_are_expanded()
    {
        var command = UninstallCommand.Parse(@"%ProgramFiles%\Acme\uninst.exe /S");

        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Acme", "uninst.exe"), command.FileName);
        Assert.Equal("/S", command.Arguments);
    }

    [Fact]
    public void An_msi_entry_still_runs_the_system_msiexec()
    {
        var command = UninstallCommand.Parse(@"MsiExec.exe /I{11111111-2222-3333-4444-555555555555}");

        Assert.EndsWith("msiexec.exe", command.FileName);
        Assert.Equal("/x {11111111-2222-3333-4444-555555555555}", command.Arguments);
    }
}
