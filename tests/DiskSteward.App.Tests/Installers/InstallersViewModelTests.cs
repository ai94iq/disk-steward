using DiskSteward.App.Features.Installers;
using DiskSteward.App.Hosting;
using DiskSteward.App.Services;
using DiskSteward.Core.Leftovers;
using DiskSteward.Core.Safety;
using NSubstitute;

namespace DiskSteward.App.Tests.Installers;

public sealed class InstallersViewModelTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("disksteward-installvm-").FullName;
    private readonly IRecycleBin _bin = TestBins.ThatRemoves();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string[] Binned() =>
        [.. _bin.ReceivedCalls().SelectMany(c => (IReadOnlyList<string>)c.GetArguments()[0]!)];

    private InstallersViewModel Create()
    {
        var rules = new ProtectedPaths(new ProtectedRoots(@"Z:Windows", [], @"Z:ProgramData", @"Z:Usersme", @"Z:own", []));
        return new InstallersViewModel(new InstallerScanner(), new SafeRemover(rules, _bin, _ => true), _dialogs,
            new InstallerFolders([Path.Combine(_root, "Downloads")]), NullLogger<InstallersViewModel>.Instance);
    }

    private void Installer(string name, int bytes)
    {
        Directory.CreateDirectory(Path.Combine(_root, "Downloads"));
        File.WriteAllBytes(Path.Combine(_root, "Downloads", name), new byte[bytes]);
    }

    [Fact]
    public async Task Installers_in_the_folders_are_listed_unticked()
    {
        Installer("setup.msi", 100);
        var vm = Create();

        await vm.EnsureLoadedAsync();

        var row = Assert.Single(vm.Files);
        Assert.Equal("setup.msi", row.Name);
        Assert.False(row.IsSelected);
        Assert.NotNull(vm.Summary);
    }

    [Fact]
    public async Task A_ticked_file_goes_to_the_recycle_bin_after_confirmation()
    {
        Installer("setup.exe", 100);
        var vm = Create();
        await vm.EnsureLoadedAsync();
        vm.Files[0].IsSelected = true;
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(true);

        await vm.RecycleCommand.ExecuteAsync(null);

        Assert.Empty(vm.Files);
        Assert.Contains(Path.Combine(_root, "Downloads", "setup.exe"), Binned());
    }

    [Fact]
    public async Task Declining_keeps_the_file()
    {
        Installer("setup.msi", 100);
        var vm = Create();
        await vm.EnsureLoadedAsync();
        vm.Files[0].IsSelected = true;
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(false);

        await vm.RecycleCommand.ExecuteAsync(null);

        Assert.Single(vm.Files);
        Assert.Empty(Binned());
    }
}
