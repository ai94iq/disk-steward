using DiskSteward.App.Localization;
using DiskSteward.App.Features.Purge;
using DiskSteward.App.Hosting;
using DiskSteward.Core.Analyze;
using DiskSteward.Core.Purge;
using DiskSteward.Core.Safety;
using NSubstitute;
using DiskSteward.App.Services;

namespace DiskSteward.App.Tests.Purge;

public sealed class PurgeViewModelTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("disksteward-purgevm-").FullName;
    private readonly IRecycleBin _bin = TestBins.ThatRemoves();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string[] Binned() =>
        [.. _bin.ReceivedCalls().SelectMany(c => (IReadOnlyList<string>)c.GetArguments()[0]!)];

    private PurgeViewModel Create()
    {
        var rules = new ProtectedPaths(new ProtectedRoots(@"Z:Windows", [], @"Z:ProgramData", @"Z:Usersme", @"Z:own", []));
        return new PurgeViewModel(new PurgeScanner(new FolderScanner()), new SafeRemover(rules, _bin, _ => true), _dialogs,
            new PurgeOptions(null), NullLogger<PurgeViewModel>.Instance);
    }

    private string Project(string name, params string[] artifactFolders)
    {
        var project = Path.Combine(_root, name);
        Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(project, "package.json"), "{}");
        foreach (var folder in artifactFolders)
        {
            var dir = Path.Combine(project, folder);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "f.bin"), new byte[64]);
        }
        return project;
    }

    [Fact]
    public async Task With_no_folder_the_page_shows_the_hint()
    {
        var vm = Create();

        await vm.EnsureLoadedAsync();

        Assert.Equal(LoadState.Empty, vm.State);
        Assert.Equal(Tr.Get("Purge_Hint"), vm.StatusText);
    }

    [Fact]
    public async Task Choosing_a_folder_scans_it_and_lists_rows_unticked()
    {
        Project("app", "node_modules");
        var vm = Create();
        _dialogs.PickFolderAsync(Arg.Any<string>()).Returns(_root);

        await vm.BrowseCommand.ExecuteAsync(null);

        var row = Assert.Single(vm.Artifacts);
        Assert.False(row.IsSelected);
        Assert.Equal("node_modules", row.Kind);
        Assert.Equal(0, vm.SelectedCount);
    }

    [Fact]
    public async Task A_ticked_row_goes_to_the_recycle_bin_after_confirmation()
    {
        Project("app", "node_modules");
        var vm = Create();
        vm.Folder = _root;
        await vm.EnsureLoadedAsync();
        var path = Path.Combine(_root, "app", "node_modules");
        vm.Artifacts[0].IsSelected = true;
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(true);

        await vm.RecycleCommand.ExecuteAsync(null);

        Assert.Contains(path, Binned());
        Assert.Empty(vm.Artifacts);
    }

    [Fact]
    public async Task Declining_the_confirmation_keeps_the_row()
    {
        Project("app", "dist");
        var vm = Create();
        vm.Folder = _root;
        await vm.EnsureLoadedAsync();
        vm.Artifacts[0].IsSelected = true;
        _dialogs.ConfirmAsync(Arg.Any<string>()).Returns(false);

        await vm.RecycleCommand.ExecuteAsync(null);

        Assert.Single(vm.Artifacts);
        Assert.Empty(Binned());
    }
}
