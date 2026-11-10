using System.Diagnostics;
using DiskSteward.Core.Safety;
using NSubstitute;

namespace DiskSteward.Core.Tests.Safety;

public sealed class SafeRemoverTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("disksteward-test-").FullName;
    private readonly IRecycleBin _bin = Substitute.For<IRecycleBin>();
    private readonly HashSet<string> _refusedByWindows = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _leftByWindows = new(StringComparer.OrdinalIgnoreCase);
    private bool _windowsFails;
    private Action? _whileRecycling;

    public SafeRemoverTests() =>
        _bin.When(b => b.MoveToRecycleBin(Arg.Any<IReadOnlyList<string>>())).Do(c => FakeRecycle((IReadOnlyList<string>)c[0]!));

    // Stands in for Windows: removes what it is given, or fails the whole call as SHFileOperation
    // does when one item cannot go. _leftByWindows items are kept although the call succeeds.
    private void FakeRecycle(IReadOnlyList<string> paths)
    {
        _whileRecycling?.Invoke();
        if (_windowsFails || paths.Any(_refusedByWindows.Contains)) throw new IOException("in use");
        foreach (var path in paths.Where(p => !_leftByWindows.Contains(p)))
        {
            // A reparse point is moved as a link, not followed, so its target is left alone.
            if (Directory.Exists(path)) Directory.Delete(path, recursive: (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0);
            else if (File.Exists(path)) File.Delete(path);
        }
    }

    // Every path handed to the Recycle Bin, across batched calls.
    private string[] Binned() =>
        [.. _bin.ReceivedCalls().SelectMany(c => (IReadOnlyList<string>)c.GetArguments()[0]!)];

    public void Dispose() => TestJunctions.DeleteTree(_root);

    [Fact]
    public void A_leaf_that_is_a_link_is_recycled_as_a_link_without_being_followed()
    {
        // A ticked item that is swapped for a link (which could point off the drive) must be moved
        // as a link, not opened to resolve it.
        var target = Make("target");
        File.WriteAllText(Path.Combine(target, "keep.txt"), "x");
        var leaf = Path.Combine(_root, "leaf");
        if (!TestJunctions.TryCreate(leaf, target))
        {
            Assert.Skip("Could not create a directory junction on this machine.");
            return;
        }
        var resolved = false;
        var remover = Remover(p => { resolved = true; return p; }, []);

        var results = remover.Recycle([leaf], ct: TestContext.Current.CancellationToken);

        Assert.False(resolved);
        Assert.Contains(leaf, Binned());
        Assert.Equal(RemovalOutcome.Recycled, Assert.Single(results).Outcome);
        Assert.True(File.Exists(Path.Combine(target, "keep.txt")));
    }

    [Fact]
    public void A_path_is_gone_when_it_or_a_folder_above_it_went()
    {
        RemovalResult[] results =
        [
            new(@"C:\a", RemovalOutcome.Recycled),
            new(@"C:\b", RemovalOutcome.Failed, "busy"),
            new(@"C:\c", RemovalOutcome.Missing),
        ];

        var gone = SafeRemover.GoneCheck(results);

        Assert.True(gone(@"C:\a\x.tmp"));
        Assert.True(gone(@"C:\c"));
        Assert.False(gone(@"C:\b\x.tmp"));
        Assert.False(gone(@"C:\ab"));
    }

    // A path with no links resolves to itself, so these stay deterministic without the OS.
    private SafeRemover Remover(params string[] protectedRoots) => Remover(p => p, protectedRoots);

    private SafeRemover Remover(Func<string, string?> resolve, string[] protectedRoots) => new(
        new ProtectedPaths(new ProtectedRoots(@"Z:\Windows", [], @"Z:\ProgramData", @"Z:\Users\me", @"Z:\own", protectedRoots)),
        _bin,
        isRecyclableDrive: _ => true,
        resolveRealPath: resolve);

    [Fact]
    public void Recycles_in_batches_and_reports_each_one()
    {
        var paths = Enumerable.Range(0, 5).Select(i => Make($"item{i}")).ToList();
        var reports = new List<RecycleProgress>();
        var remover = Remover();

        var results = remover.Recycle(paths, new SyncProgress(reports.Add), batchSize: 2, ct: TestContext.Current.CancellationToken);

        Assert.Equal(3, _bin.ReceivedCalls().Count());
        Assert.All(results, r => Assert.Equal(RemovalOutcome.Recycled, r.Outcome));
        Assert.Equal([2, 4, 5], reports.Where(r => r.CurrentPath is null).Select(r => r.Done));
        Assert.All(reports, r => Assert.Equal(5, r.Total));
    }

    [Fact]
    public void A_stop_between_batches_leaves_the_rest_on_disk_as_skipped()
    {
        var paths = Enumerable.Range(0, 4).Select(i => Make($"item{i}")).ToList();
        using var stop = new CancellationTokenSource();
        var remover = Remover();
        _whileRecycling = stop.Cancel;

        var results = remover.Recycle(paths, batchSize: 2, ct: stop.Token);

        Assert.Equal(2, results.Count(r => r.Outcome == RemovalOutcome.Recycled));
        var skipped = results.Where(r => r.Outcome == RemovalOutcome.Skipped).ToList();
        Assert.Equal(2, skipped.Count);
        Assert.All(skipped, r => Assert.True(Directory.Exists(r.Path)));
    }

    // Progress<T> posts to a context; tests need each report at once, in order.
    private sealed class SyncProgress(Action<RecycleProgress> report) : IProgress<RecycleProgress>
    {
        public void Report(RecycleProgress value) => report(value);
    }

    private string Make(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    [Fact]
    public void Existing_paths_go_to_the_recycle_bin()
    {
        var cache = Make("cache");

        var results = Remover().Recycle([cache], ct: TestContext.Current.CancellationToken);

        Assert.Contains(cache, Binned());
        Assert.Equal(RemovalOutcome.Recycled, Assert.Single(results).Outcome);
    }

    [Fact]
    public void Protected_paths_are_refused_even_when_asked()
    {
        var keep = Make("keep");

        var results = Remover(keep).Recycle([keep], ct: TestContext.Current.CancellationToken);

        Assert.Empty(Binned());
        Assert.Equal(RemovalOutcome.Protected, Assert.Single(results).Outcome);
    }

    [Fact]
    public void Paths_on_drives_without_a_recycle_bin_are_refused()
    {
        var cache = Make("cache");
        var remover = new SafeRemover(new ProtectedPaths(new ProtectedRoots(@"Z:\W", [], @"Z:\P", @"Z:\U", @"Z:\O", [])), _bin, _ => false, resolveRealPath: p => p);

        var results = remover.Recycle([cache], ct: TestContext.Current.CancellationToken);

        Assert.Empty(Binned());
        Assert.Equal(RemovalOutcome.NotRecyclable, Assert.Single(results).Outcome);
    }

    [Fact]
    public void Children_of_a_selected_folder_are_not_removed_twice()
    {
        var parent = Make("parent");
        var child = Make(Path.Combine("parent", "child"));

        var results = Remover().Recycle([child, parent], ct: TestContext.Current.CancellationToken);

        Assert.Contains(parent, Binned());
        Assert.DoesNotContain(child, Binned());
        Assert.Single(results);
    }

    [Fact]
    public void Many_paths_go_to_the_recycle_bin_in_one_operation()
    {
        var paths = Enumerable.Range(0, 50).Select(i => Make($"cache{i}")).ToArray();

        var results = Remover().Recycle(paths, ct: TestContext.Current.CancellationToken);

        Assert.Single(_bin.ReceivedCalls());
        Assert.All(results, r => Assert.Equal(RemovalOutcome.Recycled, r.Outcome));
    }

    [Fact]
    public void Missing_paths_are_reported_not_failed()
    {
        var results = Remover().Recycle([Path.Combine(_root, "gone")], ct: TestContext.Current.CancellationToken);

        Assert.Equal(RemovalOutcome.Missing, Assert.Single(results).Outcome);
    }

    [Fact]
    public void A_recycle_failure_is_reported_and_the_rest_continue()
    {
        var bad = Make("bad");
        var good = Make("good");
        _refusedByWindows.Add(bad);

        var results = Remover().Recycle([bad, good], ct: TestContext.Current.CancellationToken);

        Assert.Equal(RemovalOutcome.Failed, results.Single(r => r.Path == bad).Outcome);
        Assert.Equal(RemovalOutcome.Recycled, results.Single(r => r.Path == good).Outcome);
    }

    [Fact]
    public void An_item_still_there_after_the_batch_is_reported_failed()
    {
        var gone = Make("gone");
        var stuck = Make("stuck");
        _leftByWindows.Add(stuck);

        var results = Remover().Recycle([gone, stuck], ct: TestContext.Current.CancellationToken);

        Assert.Equal(RemovalOutcome.Recycled, results.Single(r => r.Path == gone).Outcome);
        Assert.Equal(RemovalOutcome.Failed, results.Single(r => r.Path == stuck).Outcome);
    }

    [Fact]
    public void A_path_whose_real_target_is_protected_is_refused()
    {
        // A cache path that looks harmless but resolves (through a junction) into a protected
        // area. Z:\prot is a with-contents protected root (ProgramFiles slot).
        var cache = Make("cache");
        var remover = new SafeRemover(
            new ProtectedPaths(new ProtectedRoots(@"Z:\Windows", [@"Z:\prot"], @"Z:\P", @"Z:\U", @"Z:\own", [])),
            _bin, _ => true, resolveRealPath: _ => @"Z:\prot\inside");

        var results = remover.Recycle([cache], ct: TestContext.Current.CancellationToken);

        Assert.Equal(RemovalOutcome.Protected, Assert.Single(results).Outcome);
        Assert.Empty(Binned());
    }

    [Fact]
    public void A_path_that_changes_after_a_failed_batch_is_checked_again_before_its_own_attempt()
    {
        // Harmless when the batch is built, protected by the time it gets its own attempt.
        var cache = Make("cache");
        var checks = 0;
        var remover = new SafeRemover(
            new ProtectedPaths(new ProtectedRoots(@"Z:\Windows", [@"Z:\prot"], @"Z:\P", @"Z:\U", @"Z:\own", [])),
            _bin, _ => true, resolveRealPath: p => ++checks == 1 ? p : @"Z:\prot\inside");
        _windowsFails = true;

        var results = remover.Recycle([cache], ct: TestContext.Current.CancellationToken);

        Assert.Equal(RemovalOutcome.Protected, Assert.Single(results).Outcome);
        Assert.Single(_bin.ReceivedCalls());
    }

    [Fact]
    public void Folders_above_a_path_cannot_be_moved_while_it_is_checked_and_recycled()
    {
        // Another process tries to swap the folder above the item (for a junction, say) after
        // the check; Windows would follow the new folder when it recycles the item.
        var parent = Make("parent");
        var item = Make(Path.Combine("parent", "item"));
        Exception? moveError = null;
        var remover = Remover(p =>
        {
            try { Directory.Move(parent, parent + "-moved"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { moveError = ex; }
            return p;
        }, []);

        remover.Recycle([item], ct: TestContext.Current.CancellationToken);

        Assert.NotNull(moveError);
        Assert.True(Directory.Exists(parent));
    }

    [Fact]
    public void A_path_whose_real_target_cannot_be_resolved_is_refused()
    {
        var cache = Make("cache");
        var remover = Remover(_ => null, []);

        var results = remover.Recycle([cache], ct: TestContext.Current.CancellationToken);

        Assert.Equal(RemovalOutcome.Failed, Assert.Single(results).Outcome);
        Assert.Empty(Binned());
    }

    [Fact]
    public void Through_a_junction_neither_the_junction_nor_the_folders_it_leads_to_can_change_while_recycling()
    {
        // <root>\link is a junction to <root>\data\X. While Windows recycles link\f.txt, another process
        // tries to retarget the junction and to swap the folder above its target.
        Directory.CreateDirectory(Path.Combine(_root, "data", "X"));
        var item = Path.Combine(_root, "link", "f.txt");
        var link = Path.Combine(_root, "link");
        if (!TestJunctions.TryCreate(link, Path.Combine(_root, "data", "X")))
        {
            Assert.Skip("Could not create a directory junction on this machine.");
            return;
        }
        File.WriteAllText(item, "x");
        var allowed = new List<string>();
        _whileRecycling = () =>
        {
            try { Directory.Move(Path.Combine(_root, "data"), Path.Combine(_root, "data2")); allowed.Add("rename of the target's parent"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            using var fsutil = Process.Start(new ProcessStartInfo("fsutil.exe", $"reparsepoint delete \"{link}\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            fsutil.WaitForExit();
            if (fsutil.ExitCode == 0) allowed.Add("retarget of the junction");
        };
        try
        {
            var remover = new SafeRemover(
                new ProtectedPaths(new ProtectedRoots(@"Z:\W", [], @"Z:\P", @"Z:\U", @"Z:\O", [])), _bin, _ => true);

            remover.Recycle([item], ct: TestContext.Current.CancellationToken);

            Assert.Empty(allowed);
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
        }
    }

    [Fact]
    public void A_real_junction_into_a_protected_target_is_refused_end_to_end()
    {
        // The whole chain with a real junction and the real OS resolver (no injected fake).
        var protectedTarget = Make("protected-target");
        File.WriteAllText(Path.Combine(protectedTarget, "keep.txt"), "x");
        var cache = Path.Combine(_root, "cache"); // a junction that aims the cache at the protected dir
        if (!TestJunctions.TryCreate(cache, protectedTarget))
        {
            Assert.Skip("Could not create a directory junction on this machine.");
            return;
        }
        try
        {
            // protectedTarget is a with-contents protected root (ProgramFiles slot).
            var remover = new SafeRemover(
                new ProtectedPaths(new ProtectedRoots(@"Z:\W", [protectedTarget], @"Z:\P", @"Z:\U", @"Z:\O", [])),
                _bin, _ => true);

            var results = remover.Recycle([Path.Combine(cache, "keep.txt")], ct: TestContext.Current.CancellationToken);

            Assert.Equal(RemovalOutcome.Protected, Assert.Single(results).Outcome);
            Assert.Empty(Binned());
            Assert.True(File.Exists(Path.Combine(protectedTarget, "keep.txt")));
        }
        finally
        {
            // Remove the junction link itself (not its target) before the recursive teardown
            // so Dispose does not walk into the real folder.
            Directory.Delete(cache);
        }
    }
}
